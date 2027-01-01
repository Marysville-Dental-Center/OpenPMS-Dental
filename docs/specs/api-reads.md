# Reading through the OpenPMS API: no database access from the program (API-READS)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: **in version 1.0**, which reads everything through the API; what each part does now is in the port notes. This is the design, with the owner's answers (section 12) and the plan for building (section 15). Built first, by 2026-12-28: pieces G1, G3 to G9, G11, G12 and L2 to L4 of the groundwork (section 15), the first three screens, S1, Select Patient ([port note](../port-notes/READS-S1.md#e-built)), S2, the day of the schedule ([port note](../port-notes/READS-S2.md#f-built)), and S3, Family ([port note](../port-notes/READS-S3.md#e-built)), the Audit Trail with the audit buttons ([3.5](#35-the-audit-trail)), and the first group of RD-5, the Images module ([port note](../port-notes/READS-IMAGES.md#15-built)). The owner, 2026-12-26: "Design reading as well. We want no db access from the program" and "You should have performance in mind. Load fast
and also update after write." ([owner-questions.md](../decisions/owner-questions.md#reading-through-the-api-no-database-access-from-the-program-2026-12-26)). It is section 7 of the [migration plan](api-migration.md).

**The plan in short**

- **The end:** a workstation holds a certificate and no database account. The OpenPMS API is the only program that reads or writes the practice database.
- **The way:** one call for one screen. A module or a large window asks one typed operation for everything it shows, figures included. Plain rows and lists go through one adapter over the operations that exist,
  and the 120 lists kept in memory come in one call. No operation takes SQL, or a table or column by name.
- **The windows stay.** Each read moves behind the method the window calls today; a window changes only where it must stop waiting on its own thread.
- **Fast:** every screen as fast as today or faster, on a cable and on Wi-Fi, by a budget that a test checks (1.1).
- **Up to date:** the answer to a save brings the new state of the screen. Other computers show it within two seconds; today it takes up to ten and more (1.2).
- **One source for each figure:** balances, aging, estimates and treatment plan totals are worked out by the API and come with the rows they belong to.
- **Order:** the groundwork, the lists in memory and the day's schedule, then whole areas, reports, and signing in last. Every package lands switched off and is compared in the trial.
- **One release** (owner, 2026-12-27): what is saved and what is read through the API come to practices together. Then the account goes (section 11).
- **User Query and report files end** (owner, 2026-12-27; 9.1). **Everybody signs in with a Windows account, and Open PMS keeps no password** (owner, 2026-12-27; section 8).
- **One long report must not stop the office.** The tables lock whole while they are read, so reports get connections of their own, a time limit, and portions (5.4).
- **The size:** 2,903 methods read the database today, in 573 files. 1,357 of them answer a window and need a new way. The rest is maintenance, schema, part of a save, or called by nothing.
- **For the owner:** all questions are answered (section 12).
- **What the screens get** is in the specification for most of them now, and compared in a paper for each area (section 13, item 5).

## Contents

1. [The two requirements](#1-the-two-requirements)
2. [What reads today](#2-what-reads-today)
3. [The way](#3-the-way)
4. [Up to date after a save](#4-up-to-date-after-a-save)
5. [Fast](#5-fast)
6. [When the API is away](#6-when-the-api-is-away)
7. [Permission](#7-permission)
8. [Signing in](#8-signing-in)
9. [What else needs the database](#9-what-else-needs-the-database)
10. [Proof](#10-proof)
11. [Order and packages](#11-order-and-packages)
12. [The owner's answers](#12-the-owners-answers)
13. [What the specification and the service add](#13-what-the-specification-and-the-service-add)
14. [What other designs left for this one](#14-what-other-designs-left-for-this-one)
15. [The plan for building](#15-the-plan-for-building)

## 1. The two requirements

Each has numbers, and a test fails when one is not met. An area that misses one is not switched on.

### 1.1 Load fast

**Never slower than the direct read,** measured in the same run, on the same data and with the same delay added. Beside that rule each screen has a budget: the time from the click until staff can read what they came for.

"Today" is measured by the `PerfTests` of package [SPEED](../port-notes/SPEED.md#how-long-the-window-stands-still), after its three steps: from the click until the window answers again, with 0.3 ms added to each network trip (a cable) and 3 ms (Wi-Fi). A synthetic practice of 5,000 patients with 80 appointments that day; the program and the
database on one quiet computer, Debug build. Two figures are two rounds. Rows with * are older: 2026-12-26, a busy computer, before steps 2 and 3. "Trips" are questions to the database with their answers.

The budgets are goals set from these figures, lower than the first ones wherever SPEED made today faster. With one call Wi-Fi adds only a few milliseconds, so the two budgets lie close together. **Nothing is measured against the service yet;** its first measurement confirms or corrects them.

| Screen | Trips today | Today, cable / Wi-Fi (ms) | Calls then | Budget, cable / Wi-Fi (ms) |
|---|---|---|---|---|
| Start, until the first module can be used | 118 (788 KB) | 6,598 in all, 571 of it the database (nothing added) * | 3: session, lists in memory, first module | the calls 300 / 400 together; all of it no longer than today |
| Select Patient opens | 1 | 220 / 370 * | 1 | 220 / 260 |
| Select Patient, a letter typed | 1 | not measured by itself | 1, the one before is given up | 60 / 80 |
| Select Patient, Get All | 1 | not measured by itself | 3 for 2,500 patients: one for each 1,000 | no longer than today |
| Appointments, click an appointment (another patient) | 5 | 25-27 / 29-36 | 1 | 25 / 30 |
| A day of the schedule | 17 | 122-136 / 150-178 | 1 | 120 / 150 |
| A week of the schedule | 15 | 970 (nothing added) * | 1 | no longer than today; a figure after the first measurement |
| Edit Appointment opens | 26 the first time, then 21 | 144 / 188-207 | 1 | 140 / 160 |
| Edit Appointment, closed without saving | 1 | 110 / 110 | 0 | no longer than today |
| Edit Appointment, OK, until the schedule is right | 19 after the save * | 224 / 559 * | 0 after the save | 100 / 100 after the save's answer |
| Family, change of patient | 28-32 | 61 / 117 | 1 | 50 / 100 |
| Account, change of patient | 46 * | 92-120 / 151 | 1 | 90 / 130 |
| Treatment Plan, change of patient | 36-46 | 48-79 / 144 | 1 | 60 / 100 |
| Chart, change of patient | 48 | 116-132 / 232 | 1 | 115 / 160 |
| Edit Procedure opens | not measured | not measured | 1 | measured first, both ways; until then as Edit Appointment |
| Group Note opens | not measured | not measured | 1 | measured first, both ways; until then as Edit Appointment |
| Perio Chart opens | not measured | not measured | 1 | measured first, both ways; until then as Edit Appointment |
| Images, change of patient | 12 | 32 / 66 | 1, then the small pictures | 30 / 60 for the list |
| One X-ray (up to 2.4 MB) | 3 * | the window: 45 / 53-60. Until it is seen: not measured since step 3 | 1, then the picture, a file like every picture | the window as today; seen no later than today |
| A mount of 18 X-rays (4.5 MB) | 6 | the window: 28-39 / 30-59. Until all are seen: not measured since step 3 | 1, then the pictures, four at a time | frame and texts 30 / 50; all pictures no later than today |
| Patient Forms opens | not measured | not measured | 1 | measured first, both ways; until then as Edit Appointment |
| A sheet opens | not measured | not measured | 1, and one for each picture on it | measured first, both ways; until then as Edit Appointment |
| Edit Claim opens | not measured | not measured | 1 | measured first, both ways; until then as Edit Appointment |
| Tasks, a tab or a list | not measured | not measured | 1 | 140 / 160 |
| Edit Task opens | not measured | not measured | 1 | 140 / 160 |
| Search tasks | not measured | not measured | 1 | no longer than today; a figure after the first measurement |
| A mailbox | not measured | not measured | 1 | 140 / 160 |
| A message | not measured | not measured | 1, and one beside it for a message with attachments | 140 / 160 |

With one call the network matters little: most of what is left on a cable is the program's own work, which this design does not touch (SPEED's finding).

**What today's operations would make of it.** The service's session counted this on made-up data (15,000 patients, five years) at its code of 2026-12-26; times follow, with a release build on an idle computer:

| | With the operations of today | The program today | So |
|---|---|---|---|
| Select Patient | not possible yet: `listPatients` finds a whole last name only; `searchPatients` (a read by POST) is specified for it | 1 question | a read of its own from the start |
| One day of the schedule with all it shows | 1,128 requests; the operatories of a schedule (`scheduleops`) are not served at all | 17 questions | one read for the day is a must, and comes early (section 11) |
| Every list in memory | 116 lists, 4.0 MB; 0.35 MB compressed (gzip) | 28 lists in 41 questions at the start (before SPEED), the others when first used | one call, compressed, and only what changed (3.3) |

And for every screen:

- **One call.** The test counts them. A count does not depend on how busy the computer is, so this check runs always.
- **The first useful content before the rest:** the patient, the list and the figures first; pictures after the text; older history when it is scrolled to.
- **The service's own part** of a screen's answer is at most 60 ms in 95 of 100 calls on this data. It says so in a header (`Server-Timing`), so a slow screen shows whether the service, the network or the window is slow.
- **The window's thread does not wait** for the API in the end (5.3). The test's limit is 50 ms without an answer to the mouse.

### 1.2 Up to date after a save

| | Today | Then | The test |
|---|---|---|---|
| **The computer that saved** | saves, then asks again: 19 questions after OK in Edit Appointment (one after closing it without a change) | no second question: the save's answer has the screen's new state, drawn at most 100 ms after it arrives | calls after a save that brings its screen (4.2): 0. After any other: at most one, in the background |
| | the old state can be drawn when an older answer arrives late | **never the old state again,** whatever a list in memory, an ETag, an answer or an event on its way says | an old answer is held back and arrives after the save: 0 old states drawn |
| **Other computers** | ask for signals every 10 seconds (`ProcessSigsIntervalInSecs`, `10` in `new-database.sql`): 5 seconds on average, up to 10, and then the reload | show it at most 1 second later in 50 of 100 cases, 2 seconds in 95, on a cable; only what changed is asked again | two programs, 200 saves, from the save's answer to the other's drawing |
| **A writer that is not the program** (the service's jobs, the website, a bridge) | a signal, where that writer sends one | the same event, the same 2 seconds | the same test with a job and with another client as the writer |
| **A computer that missed something** | asks for the signals since its last look | notices within 15 seconds that it hears nothing, and is right again at most 2 seconds after the connection is back | the connection cut for 1 minute; a stream older than the events kept |
| **Two people, one record** | the second save is refused where the window compares | as with the writes: 412, the row read again, the words of today | the trial's `Between` actions |

Section 4 says how.

## 2. What reads today

[api-reads.tsv](api-reads.tsv) has every place: one row for each method that reads, with its kind, area, tables, the windows it is reached from, and the operation that could answer it. `tools/read_inventory.py` makes it
from the source; its first lines say how to run it again. It reads the source as text and knows no types, so the figures are for planning. The proof is the connection that refuses every question (section 10).

**[The list](api-reads.tsv) was made again** at `cfa7f9c33` (2026-12-27), against the specification `f416ca6`: 2,909 methods with 4,367 reads in 572 files, 1,362 of them with a need of their own. The figures below are those of the first count, and hardly differ.

Counted at `aec905b68`, against the specification `07fadf5` and the operations found in the service's code at `1315ab14`: 2,903 methods with 4,362 reading statements, all but 8 in programs the setup package installs.

| Kind | Methods | What becomes of it |
|---|---|---|
| Lists kept in memory (`Cache*Abs`) | 120 | one call, then events (3.3) |
| Plain lists | 1,152 | the row adapter (3.2), or part of a screen |
| One row by its key | 152 | the row adapter, or part of a screen |
| One value (a count, a yes or no) | 202 | mostly part of a screen or of a save |
| Several tables joined | 418 | part of a screen's operation (3.1) |
| A module's or large window's data | 19 | a screen's operation |
| Reports | 86 | one operation for all of them (3.4) |
| SQL a user or a report file wrote | 19 | ends (9.1); letter merge and the raw reports get operations |
| Interfaces (HL7, claim formats, bridges) | 25 | with their area, or the service's |
| Database Maintenance | 246 | the service's checks (section 9) |
| Schema and conversion | 403 | the service at deploy (section 9) |
| The connection itself, tools, the updater | 61 | sections 8 and 9 |

**Who asks:** 2,067 methods are reached from a window without passing a save. 308 are part of a save and move with the writes. 445 are called by nothing: most were made for Open Dental's own API server or for features
that were removed. They need no operation; that one is truly unused is checked when its area moves. For 83 the windows cannot be told from the text (called through an object, or by a job).

**What needs a new way:** of the 2,067, all but maintenance, schema and tools: **1,357 methods**, asked for by some 830 windows, controls and their helper classes. 242 of these ask for joined data; 100 use ten reading
methods or more (the Account 119, the Chart 90, the Treatment Plan 83, Edit Appointment 67, Edit Claim 65); 480 use three or fewer.

**What the specification has for the 1,357** (compared by table and by the columns of the condition; an estimate by the script):

| | Methods | The operation fits as it is | Fits, but a filter is missing | Answers a part | None |
|---|---|---|---|---|---|
| Lists in memory | 120 | 113 (106 served) | 1 | | 6 |
| Plain lists | 683 | 338 (306 served) | 245 | 5 | 95 |
| One row by key | 68 | 59 (55 served) | | | 9 |
| One value | 118 | 67 (64 served) | 36 | | 15 |
| Joined, modules and windows | 261 | | | 10 | 251 |
| Reports | 72 | | | 3 | 69 |
| Interfaces, users' SQL | 35 | | | | 35 |

**Plain tables are nearly there** (263 filters on 117 tables were missing; the specification has added 118 filters on 71 lists since). **Screens were not:** when this was counted, 251 methods with joined data and 69 of reports had no operation at all. Most screens have theirs since (section 13, item 5); the reports do not.

**Compared with the service's own list.** Its session counts 920 of 1,034 GETs with a route (its code at `3f93582f`; this inventory found 916 at `1315ab14`). 43 of the operations without a route are needed by a read of a window here: `listWikiPages` by ten methods, `listEtrans` by eight,
`listClaims`, `listPayPlans` and `listPayPlanCharges` by five each, `listInsVerifyWorklist` and `listProviderClinics` by four. Two of its list, planned appointments and ASAP messages, no window here asks for as a plain list. Its guess that the larger gap is what no operation covers is right: 320 methods against 43 operations.

**By area** (the 1,357, by the first table a method reads; the areas are those of [the migration plan](api-migration.md#5-the-areas)):

| Area | Methods | In memory | Joined or a module | Reports | Fits as it is | Filter missing |
|---|---|---|---|---|---|---|
| Chart and clinical | 199 | 15 | 17 | 4 | 132 | 42 |
| Setup lists | 142 | 50 | 7 | 3 | 101 | 17 |
| Patients and family | 131 | 2 | 26 | 14 | 58 | 24 |
| Ledger | 112 | 0 | 37 | 8 | 19 | 29 |
| Insurance setup and fees | 104 | 11 | 22 | 4 | 46 | 27 |
| Security and practice | 91 | 12 | 20 | 2 | 37 | 13 |
| Procedures | 86 | 4 | 28 | 13 | 26 | 16 |
| Claims | 79 | 0 | 27 | 6 | 14 | 26 |
| Accounting, time clock and supplies | 72 | 5 | 13 | 0 | 33 | 24 |
| Appointments and schedule | 70 | 5 | 16 | 2 | 23 | 24 |
| Tasks, commlog and alerts | 68 | 2 | 23 | 0 | 28 | 16 |
| Images, sheets and forms | 53 | 5 | 10 | 0 | 31 | 9 |
| Treatment plans | 17 | 0 | 2 | 0 | 6 | 8 |
| E-mail, statements, recalls, maintenance | 44 | 6 | 11 | 0 | 23 | 7 |
| Removed features, and tables not told from the text | 89 | 3 | 2 | 16 | 0 | 0 |

## 3. The way

Four ways were compared.

| | (a) One typed operation for each screen | (b) One adapter for rows and lists | (c) The program's methods, called remotely | (d) A general query operation |
|---|---|---|---|---|
| What it is | one GET answers all that the Account shows | a table's own list and row, with declared filters, mapped as [API-ROWS](api-rows.md) maps saves | as the Middle Tier: each S method a remote call | the client names tables, columns and conditions |
| Operations to add (estimates) | 70 to 100 screens, one for the reports | none; 263 filters on 117 tables | about 1,357, one for each method | 1 |
| Program code | one mapping class for each screen; the S methods fill from it | one adapter, one line in each method | one line in each method: it is there already (`Meth.Get…`) | the SQL written again in another language |
| Trips | 1 for a screen | 1 for each question: fine for a small window, 48 for the Chart | as (b) | as (b), or a language as large as SQL |
| Where figures are worked out | the service | the program | the program's code, on a server | the program |
| Security | the service knows what is asked, field by field | the same, by table | each of 1,357 methods needs its own check | cannot be judged: some question reaches any row |
| Against it | the most work in the service | cannot make a screen fast | a .NET program beside the service, or 1,357 methods written again in Rust; the Middle Tier is neither extended nor exposed, and .NET is never run on Linux (owner) | the rule that nobody sends SQL; the service's session refuses it too |

**Recommended: (a) for what staff wait for, (b) for everything plain, and the place of (c), not its transport.** The Middle Tier left something of value: no window sends SQL any more. Every read is already behind an S method whose first line asks
"am I the client of a Middle Tier?". The new line goes in the same place, as `ApiRouting.IsRouted` does in every writer:

```csharp
if(ApiRouting.IsReadRouted(ApiArea.Ledger)) {
	return AccountReads.GetScreen(patNum,isFamily).ToLoadData();
}
```

(a) alone would need a typed operation for 584 small windows that ask a few plain questions, most of which the service can already answer. (b) alone would be slower than today: a call costs about 1 ms more than a question to the
database, before the service has done anything.

### 3.1 A screen's operation

- **One GET answers one screen:** the rows it shows, the figures, the few rows its buttons need, and its version (section 4). It has a name of its own and typed fields; its parameters are what staff can choose (patient, whole family, dates, automated entries).
- **Facts from the service, words from the program.** The answer has rows, amounts, dates and kinds. How a row is worded, coloured and laid out stays in the program: `AccountModules`, `ChartModules` and `TreatmentPlanModules` keep the
  code that makes the grid's rows, and get their raw tables from the answer in place of 46 questions. That keeps the program's logic (the parity rule) and leaves the least to write twice.
- **Figures have one source, the service.** The program's own calculation (`Ledgers`, `ClaimProcs`, `TreatmentPlanModules`) stays until the area is switched on, as the other side of the comparison. After that it is used only for what is typed and not saved yet, and only where no preview operation exists.

  | Figure | Source |
  |---|---|
  | Aging, insurance estimates | the service has one already |
  | The account's rows with the running balance | the service has two today: `getAccountLedger`'s own query, and its port of `AccountModules.GetAccount` for statements. **The port**, as its session proposes: it is the program's own rule, so parity can be shown, and the Account then equals the statement. `getAccountLedger` then answers from it too |
  | Benefits left | two: the claim history of the estimates, and the insurance summary's own sum. **The history**, as proposed, on one condition: on the trial's data it gives what `InsPlans.GetInsUsedDisplay` and `GetPendingDisplay` show today. Where not, the program's figure wins |
  | Treatment plan totals, a payment plan's amount due | the area's design names the one function |

- **Reading does not write.** Opening the Treatment Plan brings the plans in step with the procedures, and opening the Account may work out the aging. Where that is due the program calls the save that does it and names the screen (4.2): still one call.
- **Large parts can be left out:** `Parts=` with fixed names (the Chart's pictures, the Account's commlog), so a screen asks for what is visible, still in one call.
- **Long lists are paged by the service:** the newest 1,000 rows with the figures for all of them, the rest as staff scroll. Where a list shows all today, the further pages follow by themselves in the background, and the comparison is over the whole. The figures must not be worked out again for each page.

**Four rules for whoever builds on an answer:**

- **A list that is not told of new rows** (`NewRows` in its `x-changed-by`) always asks when it is opened and at Refresh. A kept answer of it is never shown alone.
- **"All" clinics** is the clinics that the user may use, and rows without a clinic (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)).
- **Nothing published in `v1` is taken away,** so a member can be there and say nothing. One that is marked `deprecated` is never built on.
- **Each part of a screen that a setting hides is asked for by name,** so the program sends `Parts` as its settings are, and a new part changes nothing by itself.

**Which screens:** the modules; Select Patient; the schedule's day and week; the 100 windows with ten reading methods or more, less those that are parts of a module. Each is designed with its area. That is the 70 to 100 of the table, an estimate.

### 3.2 Rows and lists: `ApiRows` reads too

`ApiRows` gets `Get<T>(key)`, `GetMany<T>(keys)` and `List<T>(filters)`. They use the generated description (`ApiRowTables.g.cs`), its list and row operations and only the filters those declare; one that is not declared does not compile.
Fields are mapped as for a save, the other way round; `ApiLeftOut` says which columns the service leaves out. A list longer than a page is read page by page behind the method; 200 keys go in one call, not 200.

How it is built (`Rows/ApiRowReads.cs`):

- **A class of filters for each table** (`PatientFilter`, in the generated `ApiRowFilters.g.cs`): `ApiRows.List(new AppointmentFilter { PatNum=patNum })`. A filter that the specification gets is there with the next run of the generator, with its type and its limits.
  The specification says of each filter what it compares (`x-filter`: the column, the comparison and the key that serves it), and the class says it with the filter: 400 of them. A filter that the specification describes in words only (`Special`, 15)
  and one that no index serves (149) are named in their classes as not made; a line of `tools/api-client/rows.txt` with its reason makes one. A value outside the limits
  is refused before the call, with the filter's name and not its value; an empty list of values gives no rows without a call.
- **No filter by something personal.** A name, a phone number, an e-mail address, a birth date, a subscriber's ID or words of a note would stand in the address of the call, and servers write addresses into their logs. The specification marks such parameters (`x-personal`); the generator leaves them out, names them
  in the class and in its output, and no line of `rows.txt` brings one back. Such a search is a read by POST with its text in the body (`x-reads-only`; `searchPatients` for Select Patient): `ApiOperation.IsReadsOnly` is true for it, it has no `Idempotency-Key`, and it may be sent again.
- **What is read is what the database holds.** A text and a number come as they are stored; a save cleans and rounds them, a read does not. NULL and empty dates, keys and texts come as the program's own reader (`Crud.TableToList`) gives them, which a test compares in every column of every table.
  What the contract itself changes stays changed: money is in cents, a date before 1880 is none, seconds are whole, an enum's number that the specification has no name for is its first member, and a record's `ClinicNum` below 0 is none.
- **`Get`** gives null for a key without a row, as `Crud.SelectOne`; **`GetMany`** gives each row once in the order of the keys, 500 keys a call. A table whose list has no filter by many of its own keys is refused before the call; 15 tables have one.
- **A filter with many values** (`PatNums`) is one value with commas, up to 500 of them a call (`ApiTransport.ValuesPerCall`; the service allows 1,000, but its server takes 16 KB for the address and all headers together, and a key has up to 19 digits). More are asked in portions, and a row that fits two portions comes once. 0 among `ClinicNums` means the rows without a clinic.
- **A list that leaves rows out by itself** does so here too (deleted procedures, discontinued medications, popups that are off). Asking for them waits for the specification (section 13, item 7).
- **Pages.** A page is asked for by its place, and the places move when a row is added or deleted meanwhile. So each page starts with the last row of the one before; when it does not, the reading goes back until it meets a row that it has. A row met twice is taken once, as it was read last.
  With that no row that is there the whole time is lost or doubled, as long as the service keeps the order of a list whole and fixed (section 13, item 7).

What a method sorts or filters beyond the declared filters it does itself, on the rows it got, as the caches do. **The vaccine lists are such a case:** `listVaccinePats` and `listVaccineObses` come by their own numbers. When `VaccinePats.Refresh` and `VaccineObses.GetForVaccine` are routed, the program sorts them itself,
by `DateTimeStart` and by `VaccineObsNumGroup`, each with the row's number as the second key, so that vaccines without a date keep their places ([READS-G10](../port-notes/READS-G10.md#rows-that-are-sorted-alike)). Where that would bring thousands of rows for a few, the filter is added to the specification.

**A filter is added only for a column with an index, or for a table that stays small** (a setup list). On a large table without an index the database reads every row and locks the table meanwhile (5.4). There the area's design finds another way: the patient or the date asked with it,
or the rows as part of a screen. It does not add an index to a table of Open Dental: keys are part of the schema that must match.

### 3.3 The lists in memory

**How many:** 120 classes read 119 tables. The service's session counts 69 kinds of refresh that fill 116 tables, "so at least 116 requests at the start". The number is right for refreshing everything (`Cache.GetCacheDs`), but the start does not do that: `FormOpenDental` asks for the
lists it needs first, the others load when they are first used. Measured before SPEED, the start filled 28 different lists in 41 of its 112 questions (group permissions six times). The conclusion stays the same: one call for each list would be too many.

**Twelve lists cannot be read through the API yet:** `ApiSubscriptions`, `ClinicErxs`, `EFormImportRules`, `ForkSettings`, `LimitedBetaFeatures`, `ProcMultiVisits`, `ProviderClinicLinks`, `ProviderIdents`, `UserClinics`, `UserGroupAttaches`, `WikiListHeaderWidths`, `WikiPages`.
`ForkSettings` and `UserGroupAttaches` are among the 28 of the start. `LimitedBetaFeatures` is needed by nobody: the start does not read it, and nothing in the program asks it anything (`IsAllowed` has no caller); only refreshing everything fills it (`Cache.cs:236`). It gets no operation and leaves the refresh. Eleven remain to be added.

- **One operation, `getReferenceData`:** the names of the lists wanted (a fixed set of names in the specification), each with the version the computer holds. The answer has only those that changed, each with its version, and the number of the last event, so loading and events meet without a hole (4.1).
  The start asks for all of them in that one call; what is not needed for the first module may follow in a second.
- **Kept on the computer.** Definitions, codes, fee schedules, layouts and preferences: no patient data, no secret, and nobody by name. The eleven lists that name staff or patients, or that depend on the user, are loaded at each start. The last copy is kept in the program's data folder, protected by Windows for that computer, and used only after the service
  has said which versions still hold. A normal start then brings a few kilobytes in place of 788.
- **Only what every signed-in user may have.** A list in memory holds no field that needs a right, and no secret. What needs such a field asks for it by itself (section 7).
- **What a list leaves out is not known, never empty.** Reading such a column in memory stops with its name, so no window shows or saves an empty value in its place. Who reads one today, and where each gets it then, is in [READS-L1](../port-notes/READS-L1.md#who-reads-a-left-out-column-today).
- **The program's side stays:** `CacheAbs` and its classes keep their methods. Only where a list is filled changes, in two places: `CacheAbs.GetTableFromCache` for one list, `Cache.GetCacheDs` for a refresh of several. The answer is kept as it came; a list is turned into rows when somebody first uses it.
- **When the API cannot be used, a refresh fails** and leaves the list as it was. A list that was never loaded is an error, never an empty list, and the database is not asked instead.
- **What depends on the user is forgotten** when another signs in, also an answer to the former user that is still on its way.
- **Kept current by events:** `definition.updated` asks `getReferenceData` for that one list. Several events in a row ask once, and never more than once a second. Which list an event concerns is said by the specification, not by the program.
- Large code lists (Snomed, ICD-10) are not in it; the service searches them.

### 3.4 Reports

One operation, `runReport`, answers every built-in report with the figures of today, and a catalogue says what each takes and has ([compared](../port-notes/READS-REPORTS.md)); an operation for each, about 50, was planned first. It answers rows and totals; the program lays out, prints and exports as now. Where the API's analytics part has the figure already, the operation uses the same code.
A report that runs long is a run that can be watched and cancelled. It has a connection of its own, a limit on its time, and comes in portions where it is large, for the reason in 5.4. Whether reports read the main server or a copy is the service's setting, no longer the workstation's (`ReportsComplex.RunFuncOnReportServer`, `RunFuncOnReadOnlyServer`).

### 3.5 The audit trail

**What there is today.** The Audit Trail window (`FormAudit`, right AuditTrail) asks `SecurityLogs.Refresh` for the lines of its filters. Seven buttons ask for the lines of one record: Edit Appointment, Edit Rx, Chart Letter Properties, Image Info, Edit Procedure Code and EHR Measure Events through
`FrmAuditOneType`, the Ortho Chart through `FormAuditOrtho`. They use two operations: `getAuditTrail` for the window, `getRecordAuditTrail` for the buttons. Both are read through the API when the area Security is (`ApiRouting.IsReadRouted`).

- **One class reads for both ways** (`AuditTrails`): the windows get lines that hold what they show, as text: the user's name, the permission's and the source's name, the patient. From the database they are filled as today. So a permission or a source that the service knows and this program does not is shown by its own name.
- **Which record** is said by its kind (`AuditRecordKind`), not by a list of permissions in seven windows. The kind gives the permissions for the database's way and the name and keys for the API's: a key that a kind does not have is left out, never sent as 0.
- **The order stays:** the service answers newest first, the windows show oldest first and scroll to the end.
- **Pages.** The window asks for as many lines as its box Rows says, at most 1,000 a call, and goes on with `Next` until it has them; with an empty box, and for one record, to the last line. A filter that is changed asks anew.
- **Filters.** "All" leaves a filter out. The user "None" is `UserNum=0`, the source "None" is `LogSource=None`. "Last Edit" to is sent only when the box is filled; today an empty box means today, which leaves nothing out but a line whose time lies in the future.
- **Which server** the lines are read from (`AuditTrailUseReportingServer`) is the service's matter (3.4).
- **Birth dates and Social Security numbers in the text** are masked for whoever may not see them, by the service and by the program (`AuditTrailText`), in the same way; a number that is masked already stays as it is.
- **Nothing is kept.** The lines are in the window and nowhere else: no file, no kept answer, no log.
- **The line "Audit Trail"** in the log is written by the service, before it answers. The program writes none then; it does as today when it reads the database. When the service cannot write it, it does not answer, and the window says so and shows no line.
- **Rights.** The service asks for each kind what the window's own way in asks. The buttons stay as they are; a refusal shows the service's sentence.
- **The Ortho Chart** gets both kinds of its lines in one answer. The day of an entry comes from the service, which reads it from the text as `OrthoCharts.GetOrthoDateFromLog` does; an entry without one stands under the day 0001-01-01, as today.

The Audit Trail stays a list that somebody asks for: it is not refreshed by events, as each reading of it is recorded.

## 4. Up to date after a save

### 4.1 One number for "how new"

Every change the service makes has an event with a number that only grows (`EventNum`; kept 7 days). Every answer carries **`AsOf`**, in a header:

- **An answer to a read, and a screen that a save's answer brings,** say what is in them: the highest event number whose change, and all before it, is certainly there. The service takes the number before it begins to read, so an answer may be newer than it says, never older.
- **A save's own `AsOf` says what its screens must have from now on:** at least its own last event. It does not say that all before it is done: a colleague's save may have drawn 99 and not be finished when this one gets 100. So a screen comes with the save's answer only when its own number has reached the save's. The service waits a moment for the
  earlier number, else it leaves the screen out, and the program asks for it.
- **A save whose event could not be written has no `AsOf`.** Then no number can say whether an answer has the save, only that it was asked for after the save was answered.

- **An answer without it is a failed read** where the specification promises it (every operation with `x-changed-by`). That holds for three operations of the ledger's windows as well, which are older than the promise: with Ledger on, `listDueRecurringCharges`,
  `listCardTransactions` and `getDepositWhole` must come from a service that says how new they are (the one of the release's pin does).
- **`AsOf` is a series and a number.** The service's database gets a new series when it is made or restored, because its numbers then begin again or repeat. Numbers of two series are never compared: another series in an answer, an event or a sign of life is a `reset` (4.4).
- **A number that was drawn and never written** (the service stopped in between) must not hold up all that come after it. The service declares it dead after a short time, says "this may have changed" for it (4.3), and goes on counting.

The program keeps **two numbers** for each open screen and each list in memory:

| | **Shows** | **Must have** |
|---|---|---|
| What it says | what is certainly on the screen | what has to be on it |
| Raised by | only an answer that brings the screen or list itself, by the number of that screen: its own GET, or a save's answer with the screen in it | the same; every save that changes the screen; an event that concerns it |
| Decides | which events are ignored | whether to ask again; for an own save also which answers are too old to draw |

**A save without a screen raises only "must have", never "shows".** An example: the account shows 97. A colleague posts a payment, event 99, which is still on its way. This computer posts an adjustment, and the answer, without a screen, says 100. The account must have 100 now and still shows 97.
Then 99 arrives: it is above 97, so it counts. Had the save raised "shows" to 100, the program would take 99 for something it already has, and the colleague's payment would be missing from the screen, with nothing on its way to repair it.

Four rules follow, in one class (`ApiFreshness`, [built](../port-notes/READS-G3.md)), tested without a window: the example, and every order in which saves, answers and events can follow each other.

1. **An event up to "shows" is ignored.** That covers an event that arrives twice or late, and one's own save when its answer brought the screen.
2. **An answer that lacks what is shown, or a save of this computer, is thrown away;** it is asked again when something is missing then. An answer still on its way from before the save is never drawn, nor is one to a question from before a save without a number. The same holds for a list in memory. Three cases more:
   - **An answer that lacks only a colleague's event is drawn, and asked again.** It is no step back. If it were thrown away, a busy hour, with an event during every read, would keep the schedule old for as long as it lasts.
   - **Two answers with the same number:** the one that was asked for first is not drawn over the other, which may show a change that has no number yet.
   - **"Unchanged" (304) holds only for what was asked about.** If something else was drawn since, it says nothing of the screen.
3. **While something is missing, the screen is out of date and is asked for again,** one call at a time: however many events come while it runs, one more follows. When it begins:
   - for an own save, and for Refresh, at once;
   - for events, the first at once and then at most one each second, so a hundred changes in a second are two calls and not one after each;
   - **while a save that names the screen is on its way, not before its answer, for 2 seconds at most.** The save's own event often comes before the answer, which has the screen; without this rule every save would cost a second call;
   - after an answer that still lacked something it was asked for: after 0.1 seconds, then twice as long each time, up to 5. Without it the program would ask without a pause while an earlier number is open;
   - after no answer: after 1, 2, 5, 10, 30 seconds, and at once when the event stream is open again.
4. **What is being typed is never overwritten.** An open window with changes shows that the record was changed elsewhere, but not while its own save is on its way, whose event it may be; the save is refused with 412 as now.

**Another series** switches the screen only by an answer that was asked for after the present series was learned. A late event of the former database costs one call; a late answer of it cannot bring the former state back.

**Judging and drawing are one step,** on the thread that draws. If an answer were judged on its own thread and handed to the window, a newer one could be drawn between the two, and the older one over it.

The service's session wants everything in an answer to be "from one moment". The practice's tables are MyISAM and know no such moment: a screen read while somebody's save is half done can show half of it, as today. The number repairs it: the save's event comes after its last row, is higher, and the screen is asked again at once.

### 4.2 The save's answer brings the screen

A save today answers the row it wrote. The Account needs more: the new balance, aging, estimates, the other rows the save changed. **A save may name the screen it returns to,** one of the operations of 3.1: the service saves, reads that screen with the same code
and the same permission check as its GET, and answers both.

**The screen is named in a header** (`Openpms-Screen`), with the operation's name and the keys and parameters its GET has, and nothing else. For a record that the save makes, `$Saved` stands for its key. A screen whose header would be longer than the service takes is not named. A header is read in one place of the service for all saves, leaves their bodies as they are, and works for a delete, which has no body.
The specification lists for each save the screens it may be asked for; any other is refused before anything is saved. The answer says what became of the screen: **there**, **left out for time**, **not allowed**, or **failed**.

The service's session first proposed that each save's answer gets fields for what else it changed, and agrees with this way instead. Fields stay for a few keys and warnings. For the screen they would put the same figures together in some fifty answers and once more in the program, which would have to fit each part into what it shows.
Naming the screen has one source, one test, and a save that is new later needs nothing.

- The save is finished before the screen is read, the family's aging included where the save works it out.
- Without the screen the save's answer is complete in itself, and "shows" stays where it was (4.1). Left out for time or failed: the program asks for the screen. Not allowed: it does not. A save is never reported as failed for its screen.
- A repeated save (the same `Idempotency-Key`) answers the stored result of the save, an `AsOf` that is not below that save's own last event, and the screen as it is now. The screen is never stored with the key: it holds patient data and would be old.
- Deletes answer 204 without a body today; with a screen named they answer 200, also when the screen was left out.
- Where one OK still is several saves, only the last names the screen. A save in a window over another window names the one below.
- The size counts: a large account in each answer is measured, compressed, on Wi-Fi (1.1, 5.2).

**Which saves need it.** Read in the specification `07fadf5` ("answers today" is the success answer's schema); the service's session names the same six areas from its code at `3f93582f`, where only `updateAccountAging` answers a family's new balance.

| Area | Saves | Answers today | Missing for the screen |
|---|---|---|---|
| Ledger | `savePayment`, `createPayment`, `refundPayment`, `createIncomeTransfer` | the payment with its splits; `Guarantors` whose aging was worked out, without the figures | balances, aging, unearned, the account's rows |
| | `createAdjustment`, `createAdjustments`, `updateAdjustment`, `saveRepeatCharge`, `addRepeatChargeNow` | the row | the same |
| | `saveStaticPayPlan`, `saveDynamicPayPlan`, `createPayPlanCharge`, `deletePayPlanCharges` | the plan, `AdjNums`, `TransferPayNums` | the same, and the amount due now |
| | `deletePayment`, `deleteAdjustment`, `deletePayPlan`, `deleteRepeatCharge` | nothing | the same |
| Claims | `createClaim`, `createClaimsFromProcedures`, `saveClaimEdit`, `receiveClaimPayment`, `splitClaim` | the claim's row, or keys | its claimprocs, the procedures' estimates, the patient's other claims, balances and aging |
| | `saveClaimProc`, `recomputeClaimEstimates`, `createInsuranceAdjustment`, `transferClaimsPayAsTotal`, `transferInsuranceOverpayments` | the claimprocs | the claim's totals, balances |
| | `createClaimPaymentBatch`, `attachClaimsToClaimPayment`, `detachClaimsFromClaimPayment`, `finalizeClaimPaymentDates`, `receiveEraClaim`, `finalizeEraPayment`, `undoClaimSends`, `deleteClaim`, `deleteClaimWithProcedures`, `deleteClaimPayment` | the payment, or nothing | the payment's window or list; from the Account, the Account |
| Procedures | `createProcedure`, `createProcedures`, `saveProcedure`, `completeProcedure`, `saveProcedureNote`, `createProcedureGroupNote`, `attachProcedureLab`, `detachProcedureLab`, `deleteProcedure`, `deleteProcedures` | the procedures, or nothing | estimates, the Chart's rows and tooth marks, the plan's totals; balances when completed |
| Appointments | `saveAppointmentEdit`, `createAppointment`, `moveAppointment`, `breakAppointment`, `completeAppointment`, `setAppointmentType` | the appointment, keys of its procedures, warnings | the day as the schedule draws it, its production, the pinboard |
| | `deleteAppointment`, `deleteAppointments`, `setAppointmentsPriority`, `setAppointmentField` | nothing | the day |
| | `saveScheduleDay`, `moveBlockout` | the hours of the day; the block | the day |
| Treatment plans | `createTreatPlan`, `saveTreatPlan`, `saveTreatPlanEdit`, `setTreatPlanPriorities`, `createTreatPlanAttach`, `deleteTreatPlan` | the plan's row, or nothing | its procedures with fees, estimates, discounts and totals |
| Coverage and fees | `saveInsPlanEdit`, `createPatPlan`, `deletePatPlan`, `saveDiscountPlanSub`, `createBenefit`, `deleteBenefit`, `moveInsPlanSubscribers` | the plan, `PatNumsRecomputed` as keys; the row; nothing | the Family module's insurance, estimates, benefits left |
| | `saveFees` | keys and counts | nothing but `AsOf` for the list in memory |

Enough as they are, with `AsOf` added: patients, forms, perio, images, preferences, setup rows and tasks (the session's list, looked through for this design). The window draws the row it got.

### 4.3 Other computers

- **An event names what changed:** its type, key, patient and clinic, never the record (as now). Each screen's operation says in the specification (`x-changed-by`) which event types make it out of date, and whether by patient, day or clinic; the answer says which patients it covers. The program reads that table, generated with the client; nobody keeps it by hand. It also says when a type counts only for some questions (`When`: a parameter was sent, a preference is on; where the server decides which parts an answer has, the answer names one of them in `Parts`), when the event's key is enough to ask for (`With`), and which lists are not told of a row that newly belongs in them (`NewRows`): opening such a list and Refresh always ask the service. What the program does not know of that table makes every event count, and fails a test. **An event without the member to compare concerns the screen.** An event that the user may not see, and that changes a screen they may read, comes as `system.screens_changed`: with the patient, or without one for every such screen, and nothing else. It is one more entry in the same table; the program keeps no list of types.
  A test of the service makes every save, compares every screen before and after, and fails when a screen's answer changed and none of the events named for it was sent. That is every save times every screen, so it runs on the trial's sweep with little data, and only in the final runs.
- **A screen asked again because of an event, or by itself, carries `Openpms-Background: true`** (as `ApiCall.IsBackground` does today). So it neither keeps the session of an unattended computer open nor writes "patient opened" into the audit trail once more.
- **What changes a screen without any event** belongs into the version the service compares for a 304 (5.2), or a screen would be called unchanged when it is not: the date, since at midnight aging, amounts due and "today" move on; the preferences the screen depends on; the user's own rights and clinics.
  The program asks for its open screens again when the date changes, when one of these preferences changes, and when the user's rights do.
- **"Up to number N":** the stream says so every 5 seconds, also when nothing happened that this user may see. So a quiet stream and a broken one are told apart.
- **What the events still need** (from the service's session, its code at `3f93582f`): an event when balances are worked out anew; `reset` in every case in which events are missing; no wait behind a gap in the numbers; events for the few lists that have none (among them
  `ApiSubscriptions`, `ClinicErxs`, `Sops`) and for the second table of those that read two. Added here: a change is never without its event, also when the service stops between the two. Each process of the service notes when it begins and that it ended properly; one that did not, and a number declared dead (4.1), send "this may have changed",
  with the types it may be, or for everything.
- **After each answer, every event above its number is judged once more, whenever it came.** A day's answer says which patients it covers, and a patient who has just been moved into the day was not yet among them. It is not enough to look at the events that came during the read: an answer's number stops before one that is still open,
  so it can be below an event that was heard before the question. The program keeps the events above the lowest number that an open screen shows, 1,000 at most; a screen whose number is below what was dropped asks again.
- **One stream for everything, without a list of types:** opening a screen never opens the stream anew, and no event of a type that was not asked for falls between the screen's number and the stream's. The program sorts the events itself. One that concerns no screen costs a comparison on the stream's thread and nothing on the window's.
- **The stream goes on from the last "up to N",** not from the highest event: a lower one may still have been on its way when the connection broke. What comes twice is recognized by its number.
- **When a user's permissions or clinics change,** events from before are not sent afterwards. So such a change makes every screen ask that depends on them. The lists in memory that depend on the user (L4) are where the program learns of it.
- **A job, the website or a bridge** writes through the same service functions, so it sends the same events, and they wake the streams at once in every process.
- **What goes round without a changed row** (shut down now, print here, a kiosk's messages, who is signed in where) gets events of its own.
- **A writer beside the service** (somebody with a database tool) sends nothing, as today. **Refresh asks without `If-None-Match`,** so the service reads anew and never answers "unchanged" from what it remembers.

**The rule that makes it safe:** an area's reads move only when no table its screens show has a direct writer left (`DirectWriters.tsv` says so, and a test compares the two lists). Otherwise a computer that still writes directly would send no event, and a screen would stay old.

In the one release (section 11) this holds for every area at once. So the job that turns the program's signals into events, which the service's session had offered for the time between, is not needed: there is no time in which some computers write directly and others wait for events.

### 4.4 A computer that missed something

| What happens | How it is noticed | What the program does |
|---|---|---|
| An event twice, late, or out of order | its number is not above what the screen shows | nothing |
| The connection is cut | three signs of life missed: 15 seconds | after 5 seconds more Alerts (n?) and the line across the main window say so ([built](../port-notes/READS-G.md#l5-the-start-first-half); not shown before an area is read through the API). The stream is opened again with the last number: at once, then each second for two minutes, every 5 seconds up to ten, and then every 30; the missed events follow. With longer waits from the start, a screen could be old for 30 seconds after a cut of a minute |
| The computer slept | Windows says it woke | the same, at once |
| Away longer than events are kept | the stream begins with `reset` | every open screen and all lists in memory are asked for again, with their versions, in the background |
| The service's database was restored or made anew | another series in the stream or in any answer | the same, but without versions: those of the old series say nothing. Both numbers of each screen begin again (4.1) |
| The stream lives but is behind | "up to N" stays below a number the program knows of: an event's, a save's, or what a screen must have. That it does not move says nothing, as at night nothing happens | after 15 seconds as a cut connection |
| Nobody uses the computer | the stream is closed, as now | no screen asks by itself, as the session may have ended; at the first key the open screens are asked for, then the stream |
| Midnight passes | the server's clock, which each "up to N" brings, in the practice's time zone | open screens that show aging, amounts due or a day are asked for again, in the background |

## 5. Fast

### 5.1 What a call costs

| | | Source |
|---|---|---|
| The network and the client | one trip on an open connection: 1.1 ms with a cable's delay, 3.7 ms with Wi-Fi's. A new connection with the session: 22 to 29 ms | measured 2026-12-26 against the tests' stand-in, without the service's own work |
| The service, before the operation begins | 8 statements (certificate, client, session, last use; user, preferences, groups, grants), each two trips to its database | the service's session, from its code at `3f93582f`; **not measured** |
| The operation | one statement for a patient, 3 for a list of procedures, 4 to 5 for a page of the account's ledger, 9 for aging, 2 and 8 for each coverage for the insurance summary | the same; not measured |

A question to the database costs the program one trip since step 1 of package [SPEED](speed.md) (two before). On Wi-Fi the Chart's 48 questions still wait 144 ms for the network alone, one call 3.
**Half of the service's own trips are a ping:** its connection pool asks the database "are you there?" before every statement. Reading one patient is 9 statements and 18 trips.
The service sits beside its database and can ask several questions at once. That is the gain, and why **one call for a screen is the rule**. The 8 statements before each call are the reason to call seldom, and to keep them in memory.

### 5.2 The means

| | Now | Then |
|---|---|---|
| Connections | kept for an hour without use since [G2](../port-notes/READS-G.md#g2-what-an-answer-says-of-itself) (`ApiTls.CreateHandler`; before: 2 minutes), if the service keeps them as long | kept while the program is in use: the first click after a pause pays no handshake |
| The service's connections to the database | a ping before each statement; 10 connections for everything | a ping only before a save, which must not find out halfway that its connection is dead. A read does without and is asked again when the connection is dead: that halves its trips. The size of the pool is measured with 30 workstations at once (each holds up to 5 connections of its own today). Reports have connections of their own (5.4) |
| HTTP | 1.1, the only one the synchronous `HttpClient.Send` can do | stays 1.1: with one call for a screen and four for pictures HTTP/2 has little to add. Looked at again with figures |
| Compression | the program asks for it and unpacks it since [G2](../port-notes/READS-G.md#g2-what-an-answer-says-of-itself); the service's half is item 9 of section 13 | JSON over 1 KB is compressed. Estimate: 100 KB from the database are two to three times that as JSON, and less than 50 KB compressed. Counted: all lists in memory are 4.0 MB, and 0.35 MB with gzip. The limit of 16 MB counts what is unpacked. Pictures are not compressed again. **An answer that carries a token is never compressed,** as its length could then tell something of the token |
| "Has it changed?" | an ETag on single objects; 304 only for a document's files | every screen, list and row answers 304 to `If-None-Match`. First that saves the transfer only; once the service keeps the last event number of each patient and list in memory, an unchanged one needs no database either. The version also holds what changes without an event (4.3) |
| Sign-in and permission checks | read from the database for each request | kept in the service's memory, emptied at once by a change, and never older than a few seconds (its session's proposal; agreed) |
| Pictures | from the shared folder, four at a time in the background (`PictureLoader`, package [SPEED](speed.md#4-step-3-x-rays-in-the-background)) | the same loader, with the service as its source: streamed, small ones first, given up when the patient changes |
| Typing a name | a question for each pause | the call before is given up; at most one runs |
| The next patient | nothing | nothing is fetched ahead: a patient's data is read when somebody opens the patient, so the audit trail stays true |

### 5.3 From waiting to not waiting

Most reads are synchronous, on the window's thread. They get away from there in three steps, none of which rewrites all windows:

1. **The place stays, the wait gets shorter.** The S method stays synchronous and makes one call where it made many. No window changes.
2. **The screens staff wait for most load in the background:** the modules, the schedule, Select Patient, Edit Appointment, Edit Claim, Edit Payment. (The pictures do so already.) The window opens at once with its frame, asks with `await`, and fills when the answer is there. Until then Save is grey, and a second change of
   patient gives up the first. Their loading is in one method each already (`AccountModules.GetAll`, `FamilyModules.GetLoadData`, `TreatmentPlanModules.GetModuleData`, `ChartModules.GetProgNotes`), so the change is there and in one method of the window.
3. **The rest,** window by window with its area. `UiThreadReads.tsv` lists every window that still waits; a test lets the list only get shorter, as with `DirectWriters.tsv`. The database account can go before the list is empty.

What covers a window until its answer is there has to go with it. `ApiScreen` draws first and tells its state afterwards, and `Leave` tells none: a window that decides by a condition whether the cover is told the state is
named, with the reason, in `ReadsCoverTests`.

Nothing uses `.Result` or `.Wait()`, and no synchronous method wraps an asynchronous one: the transport has both ways, `Send` and `SendAsync`, over one piece of code ([built](../port-notes/READS-G.md#g1-sendasync-beside-send)).

### 5.4 One long read must not stop the office

**The danger.** All tables of the practice are MyISAM, in a new database too (`new-database.sql` makes each with `ENGINE=MyISAM`), and [installing.md](../admin/installing.md) sets it as the server's default. MyISAM locks a whole table, not a row. While a long report reads `procedurelog`,
a change to any procedure waits. And because a waiting change goes before new readers, every later read of that table waits behind it: the Chart, the Account, the schedule, on every computer, until the report is done. (A new row can often be added beside a reader; a change or a delete cannot.)

This is so today. With all reads in one service it becomes worse: the waiting calls hold the service's connections, 10 today, and when all are held, screens that need none of the locked tables wait as well.

**The rules:**

1. **Reports have connections of their own,** a small number, never taken from those of the screens. That holds for the built-in reports, exports, the maintenance checks and the service's own long jobs. When all are in use, the next report waits and says so; no screen does.
2. **Every read has a time limit, kept by the database,** which ends the statement and frees the table; giving up on the service's side alone would not. Screens a short one, reports a longer one that is a setting. The run then says that it took too long and proposes a shorter period.
3. **A large report reads in portions by key** (a range of patients or of days) and frees the table between them, so a save waits for one portion and not for the report. The time of a portion is the budget: at most 0.5 seconds (a goal; measured first).
   Changes may fall between two portions. Where the total must agree to the cent with another (closing a day, for example), the report's design says how, or that it runs outside office hours.
4. **No screen's operation reads a table from end to end.** Its test looks at the database's plan (`EXPLAIN`) for each statement on a large table.
5. **Where the practice has a copy of the database** (the report or read-only server of today's settings), long reports read there.

**The proof:** a report over all years of the made-up data runs while 30 clients read and save; no save and no screen may take more than one portion longer than without it.

**InnoDB would end the cause:** it locks rows, readers block nobody, a save can be undone as a whole, and an answer can be from one moment. It is **a package of its own, for later, and only with the owner's own yes**; nothing in this design needs it. It can come only when the service is the only program at the database. What it touches:

- **The rule for Open Dental's tables.** No column, key or row would change, but the engine of every one of them would, and the rule also says that a migrated database must match Open Dental's reference schema. The engine is part of that comparison (`SchemaVerifier.cs:308`), so each of Open Dental's tables would be a difference:
  the owner would have to allow it, as was done once for `patient._portal_active_email`.
- **Open Dental's next schema on top.** Before a conversion the program turns a database with two engines into the server's default one (`ClassConvertDatabase.cs:139`). The default would have to change with the tables, or the next conversion turns them back; the fork's own steps name MyISAM.
- **Backup and restore.** A copy of the folder is a complete backup of MyISAM tables only ([adoption-runbook.md](../admin/adoption-runbook.md)), and the program's restore refuses a database with InnoDB tables (`FormBackup.cs:520`).
- **Every design that says "nothing rolls back"** and orders its writes for it. They stay right, but are no longer needed.

The window that converts between the engines exists already (Database Maintenance, InnoDB). This design does not propose to use it.

## 6. When the API is away

Today reads go on when the API does not answer, as they do not use it. At the end they stop with it, as they stop today when the database server is off. New is only the case that the database runs and the service does not. The program never goes back to the database by itself: that would need the account.

What staff need in the meantime, and what they have (owner, 2026-12-27: "Schedule copy"):

| Need | Then |
|---|---|
| Who comes today, when, for what; how to reach them; medical alerts | **the day sheet:** a copy for reading only, of today and the next working day (a setting: one to five days): time, patient, phones, operatory, provider, procedures, note, medical alerts, and the birth date where the practice's schedule shows it. Offered in the place of a day that the schedule cannot show because the API is away, and in the log-on window when the API or the directory is |
| The screen that is open | stays, marked "as of 10:42 AM" (6.1); nothing in it can be saved. A patient's module that somebody leaves is asked for anew when they come back, and says that it cannot be shown now; the days of the schedule stay also then |
| X-rays | the one on the screen stays while the Images module is open. No others are kept: they are large, and rarely what a short outage needs |
| Taking an X-ray | goes on: kept on the computer and filed when the API is back, as the capture design says |
| Text typed in an open window | stays in the window; Save works again when the API is back. A note of a module that is left or goes to another patient is shown to be copied |

**Built,** and each row has its test: `ScheduleCopyTests` and `AppointmentsModuleTests` (the day sheet, in the schedule and in the log-on window, for the API and for the directory), `ShownAsOfTests`, `AccountModuleWindowTests` and `AppointmentPeriodScreenTests` (the screen that stays, its mark, the note that is typed and saved later), `ImagesModuleTests` (the X-ray on the screen), `WaitingCapturesTests` (X-rays taken meanwhile). [READS-ASOF](../port-notes/READS-ASOF.md) has what was found on the way.

**How the day sheet is protected** (the whole design: [schedule-copy.md](schedule-copy.md)). Encrypted with a key that Windows keeps for the Windows user of that computer, so its file is of no use to another one, nor on another computer. Shown only to the user of Open PMS it was made for: who is signed in to the program at that moment, or whom Windows on that computer knows (8.3). Overwritten every 15 minutes while the API answers, deleted at the end of its last day.
Opening it is written to the audit trail when the API is back. On or off, for which computers, and both times are settings; on for all, until somebody turns it off.

Nobody can sign in while the API is away, nor while the practice's directory does not answer (8.3). Somebody who is not signed in opens the day sheet and nothing else, when Windows on that computer runs under the account that was linked to them when the copy was made. Neither the API nor the directory is asked for that.

### 6.1 "What you see is as of 10:42 AM"

**One mark for the whole program,** in the line across the main window that says already that changes of other computers may not show (4.4; owner, 2026-12-27: "Somewhere more visible"). Nothing is added to the seven modules themselves, and there is no line where nothing is wrong.

| When | The line says |
|---|---|
| The connection for updates is lost for 5 seconds, and a module is on the screen that is read through the API | What you see is as of 10:42 AM. Changes made on other computers since then may not show by themselves. Open PMS is reconnecting. **[Refresh]** |
| It is there, but a module that has to be read again has had no answer for 5 seconds | What you see is as of 10:42 AM. It could not be read again since. Open PMS keeps trying. **[Refresh]** |
| The connection is lost, and no such module is on the screen | as before: Since 10:42 AM, changes made on other computers may not show by themselves. Open PMS is reconnecting. **[Refresh]** |
| The session has ended | as before: that alone |

- **The time is when the API last said that the screen is right:** with an answer that filled it or said "unchanged", or with a sign of life of the event stream (every 5 seconds) while nothing was missing. A schedule opened at 8:00 and followed until the server went away at 10:42 is right until 10:42, not until 8:00. Once something is known to be missing, the time stands still.
- **It goes with the first answer.** A single question that fails is told nobody.
- **With two modules on the screen,** side by side or in a window of its own, the oldest counts. A time of another day has its date.
- **Not in it:** the task lists and the mailbox, which say "(not up to date)" in their titles; the CRM, which says by itself that it cannot be read; windows over the modules, which keep what they showed and say so when a save fails.
- **It costs nothing:** no question, no timer and no reading of its own. The program that reads nothing through the API makes no watch, so there is no line.

## 7. Permission

Rules that hold for every read, each with a test that runs over all of them:

- **The service checks, the program only hides.** Every operation has its permission and its clinic limit, settled before it is served. The permission is the one the program asks for the window today (`AccountModule`, `ChartModule`, `ClaimView`, `AppointmentsModule`...).
- **A screen with parts of several areas** answers the parts the user may see and names those it left out, so the window shows what it shows today.
- **Clinics, which patient:** a user who is limited to clinics opens the patients whom Select Patient lets them open today (`FrmPatientSelect.xaml.cs`, `PatSelected`): the patient belongs to one of their clinics, or has an appointment in one of them, or the user has
  `UnrestrictedSearch`. The service asks it for every screen of a patient, by one function; any other patient answers as one that does not exist, with the program's sentence.
- **Clinics, what is on the patient:** all of it, the rows of other clinics too, as the windows show it today. An account without another clinic's charges would show a wrong balance, and a chart without its medications and allergies would be dangerous. A window that hides something
  by the clinic today (Edit Claim: "CLAIM CLINIC IS HIDDEN") goes on hiding it.
- **Clinics, lists over many patients** (schedules, worklists, reports, statements): only rows of the clinics that the window's own list offers the user, by one function of the service. Where a window shows more today, the area's design says so and the owner decides.
- **Masks:** the social security number and the birth date come masked, by `PatientSSNView`, `PatientDOBView` and the practice's settings (`PatientSSNMasked`, `PatientDOBMasked`). Showing one is a call of its own, which writes the line that `Patients.FieldViewAudit` writes today. So a full number is on a workstation only
  when somebody asked to see it.
- **A field that needs a right is not in a list for everybody.** What must use it, whoever is signed in (a tax number on a claim form, a printed claim), is made by the service; or it is read by an operation for exactly that purpose, with its own permission and line in the audit trail. No list makes an exception.
- **Secrets are never in an answer:** password hashes, keys, card tokens, passwords of e-mail accounts, clearinghouses and program links. The service makes the connection itself. Where a program on the workstation must have one, it gets it for one use, by an operation for that use.
- **Audit lines of a read:** opening a module writes one today (`AccountModules.cs:211`, `FamilyModules.cs:72`, `TreatmentPlanModules.cs:42`, `ControlChart.cs:7265`, `ControlImages.cs:3886`). The operation of such a screen writes it, also when the answer is 304, unless the call says that it is none: asked by the program itself (`Openpms-Background`) or once more by Refresh. Even then it writes the line when this session has not opened that screen for that patient yet. Operations whose window writes no line today write none.

## 8. Signing in

**Everybody signs in with their Windows account, and Open PMS keeps no password** (owner, 2026-12-27: "Windows accounts only", and, knowing that a practice without a domain can then no longer use the program: "Windows only, for everyone").

- **A Windows domain (Active Directory) of the practice's own is required.** It runs on the practice's servers, so everything stays local. Accounts that only a cloud service checks do not serve.
- **The program asks the directory** whether name and password are right, tells the API of the attempt (`recordAuthDirectoryAttempt`) and then whom it signed in (`createAuthSession`). Domain login checks in the same way today, and writes the attempt itself. People sign in to their client and never to the API, and no password reaches the API.
- **With it falls** every password of the program, its rules, windows and stored forms (8.6), and the way to check them without a database, which an earlier version of this section had designed.

An Open PMS user stays what they are: name, groups, clinics, badge, and a link to a Windows account (`userod.DomainUser`, the domain's identifier and the account name, as now). Patients' sign-in to a website is another matter and does not change.

### 8.1 Who is it?

One class asks the directory, for every place below ([built](../port-notes/SIGNIN-1.md), used by today's domain login). It says one of these:

| The directory's answer | What the person is told | Counts as a wrong attempt |
|---|---|---|
| Right | signed in | no |
| Wrong name or password | one text for all: the name or password is wrong, or the account is linked to no user of Open PMS | yes |
| Right, but the account is disabled or has expired | that whoever looks after the Windows accounts can help | no |
| Right, but the password has expired or must be changed | to change it in Windows first (Ctrl+Alt+Del) | no |
| The account is locked in Windows | that it is locked there, and that Open PMS cannot unlock it | no |
| No answer | 8.3 | no |

**Conditions:**

- **One typed password is one question to the directory.** Some of Windows' interfaces try several ways in turn, and each try would count toward the domain's own lock. Which interface is used is settled with a try against a test domain that reads the domain's counter before and after ([the list of tries](../develop/windows-sign-in-test.md); not done yet).
- **The domain answers, never this computer's own accounts,** as now (`ActiveDirectoryDomainDirectory`). A blank password is never sent: some directories take it for "anybody".
- **An account that is linked to nobody is not asked about at all.** So the program is no place to try the passwords of other accounts.
- **What was typed is cleared after the check and kept nowhere,** in memory neither: `Security.PasswordTyped`, which the Middle Tier needed, goes first of all.

| Where somebody signs in | Then |
|---|---|
| **The program's start** | signs in the Windows user who runs it, without asking, when their account is linked (as `GetStartupDomainUser` does now) and **the directory says that it is active**. Else the log-on window |
| **The log-on window; Change User; after a pause** | the Open PMS user is picked from the list, or the Windows account is typed; then the Windows password. The setting that hides the names stays. An account that is linked to several users shows today's pick list |
| **A computer with one Windows account for everybody** | that account is linked to nobody, so the log-on window comes, and each person uses their own. The window that links accounts warns when one account gets a second user: whoever uses it can choose among them |
| **Change User in signature boxes, the ortho chart and a task** | the same window and check. The person who is signed in stays so. The switch "Offer domain login in signature boxes" ends, since there is no other way |
| **"Type your present password"** | was only asked before a new password, and ends with it |
| **The command line** | `UserName=` picks the user in the log-on window; a password there is refused, with a message. `DomainUser=` as now: only the Windows user who runs the program |
| **eClinicalWorks** (tight and full mode) hands over a name and a hash of its own | the hash is no longer accepted. The name signs somebody in only when it is linked to the Windows account that runs the program; else the log-on window. A name that Open PMS does not know no longer becomes a user by itself: an administrator adds and links it |
| **Central Manager** (not shipped) | its users sign in with their Windows accounts, as its domain login does now. Its push to the practices brings the link and no password |
| **Middle Tier** (not shipped) | ends (section 9) |

**The service refuses a session** for a user without a linked account, whatever the client says of how they signed in. `Password` ends as a way (`AuthMethod`); `Directory`, `OperatingSystem` and `Badge` stay.

### 8.2 Two locks

Open PMS locks a user after five wrong attempts within five minutes, for five minutes, for domain accounts too (`Userods.IsLockedOut`). A domain can lock an account by a rule of its own; **a new domain never does** until its administrator sets a number
([Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-10/security/threat-protection/security-policy-settings/account-lockout-threshold): the default is 0).

**Both stay, each for itself.** Without ours, the log-on window would allow guessing without end in every domain that sets no number. If only the directory's counted, that would be so for exactly the practices that never thought of it.

| | What happens |
|---|---|
| Five wrong ones in Open PMS | the user is locked in Open PMS for five minutes, and the program asks the directory nothing more for them. The five have counted in Windows too; our lock itself touches nothing there |
| Can somebody lock another person's Windows account from Open PMS? | Only as at the sign-in screen of any of the practice's computers, and more slowly. At most five wrong ones for a user reach the directory before each pause of five minutes. With a domain that locks at the 10 that Microsoft recommends, one round is not enough; several rounds within the domain's own time can be. The guide says so |
| Wrong ones typed in Windows | do not count in Open PMS |
| The account is locked in Windows | no sign-in to Open PMS either, and the message says where the lock is. Nothing is added to ours |
| Somebody locks a person who is at work, by typing wrong passwords for them elsewhere | **our lock stops new sign-ins and ends no session that is open** (today's rule of the service refuses to renew it; item 11 of section 13). The guesses got nobody in, and the person at work would be thrown out for them |
| Unlock in Open PMS (Security Admin) | ends our lock only; the domain's administrator ends the other |

Our count is written by the service alone, with the database's clock. A computer that asks and keeps a wrong answer to itself can guess for as long as the domain lets it. It can do that today without Open PMS, so it is the domain's lock that stops it: the guide recommends to set one.

### 8.3 The directory does not answer

**Nobody can sign in then, with a badge neither.** Whoever is signed in goes on working. An attempt without an answer is not a wrong one.

- **Before somebody logs off** the program asks the directory. When it does not answer, it says that nobody will be able to sign in again until it does. A log-off after a pause still happens.
- **When the program opens a new session by itself** for somebody who is still signed in (after 12 hours, or when the service was away), it asks whether the account is active. A clear no signs them out; no answer lets them go on.
- **Two directory servers** make it rare; the guide recommends them. A practice that has only one should know that all sign-ins depend on it, those of Windows itself with it.

**The day sheet opens all the same** (section 6), also when the API answers and only the directory is away. The directory cannot be asked, so Windows on that computer is ([built](schedule-copy.md#2-how-it-is-protected)):

1. **The program runs under a person's own Windows account:** then Windows has let them in already, if need be with the sign-in that it keeps for this case. Nothing is typed.
2. **It must be the account linked to the user of the copy.** The directory was asked for that when the copy was made, 15 minutes ago at most while the API answers. An account that was switched off after the directory went away can still open the sheet until the next copy.
3. **It runs under an account for everybody:** then the log-on window offers nothing. The copy is encrypted for the Windows account and made for one user of Open PMS, so there is none for the others. (Typing a name and a Windows password there was considered, and is not built.)

It opens the day sheet and nothing else. **So one computer, at the front desk for example, should be one where staff sign in to Windows with their own accounts;** the guide says it.

Not tried yet with a test domain whose server is switched off.

### 8.4 Badges

**Decided** (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round), "Yes (Recommended)") **and [built](../port-notes/SIGNIN-1.md#badges).** Until the release (section 11) only a user who is linked, with domain login on, is asked about; a badge of anybody else works as before. It ends at the same moment as the passwords, by the same switch (`DomainLogin.IsWindowsAccountsOnly`), and only then does item 2 hold for everybody.

1. The badge finds the user, by the whole number, as now.
2. The user is linked to a Windows account. Without a link there is no sign-in.
3. **At every swipe the program asks the directory whether that account is active:** not disabled, not locked, not expired. It reads that with the Windows account it runs under; reading it needs no special right in a domain that has not been changed there (to be tried with the test domain). Under a local account it cannot, and then no badge signs anybody in.
4. Then the session is opened as now, with `Badge` as the way.
5. **A badge belongs to one user.** A number that another shown user has is refused where it is entered.

The window does not wait while the directory is asked: the person can sign in another way meanwhile. After ten seconds without an answer they are told to.

**So switching off a Windows account switches off the badge,** at the next swipe and on every computer. No answer from the directory: no sign-in.

An expired password does not stop a badge, since no password is shown with it; Windows asks for a new one when the person signs in there. A lost badge is taken away in Edit User. The setting that a badge only picks the name and the password is typed (`SecurityBadgesRequirePassword`) stays; the password is then that of Windows. The rule that a badge needs a stored password ends with the passwords.

### 8.5 The first sign-in, and the day of the change

**A new practice.** The domain and the accounts exist first. The server's tool that makes the database asks for the Windows account of the first administrator, asks the directory whether it exists and is active, and links it to the first user. The program never opens by itself any more because a database is new and nobody has a password.

**The way back in.** The same tool, on the server, links a named domain account to a user and gives them Security Admin if nobody has it (`restore-admin <UserName>` with the account), after the directory has said that the account is active. It lifts the user's lock in Open PMS and writes a line to the Audit Trail. It needs the server's administrator and no password of ours; it replaces the statement of [installing.md](../admin/installing.md#users-and-windows-accounts) that writes one.

**There is always an administrator** now means one with a linked account. The checks of [api-security-practice.md](api-security-practice.md#43-nobody-is-locked-out) count only those, and they also cover taking a link away. A click on Save cannot know that an account was switched off in Windows; for that there is the way back in.

**A practice whose users have passwords** changes over before the release, while passwords still work beside it:

1. A domain, a Windows account for each person, and the computers in the domain.
2. Domain login is turned on with the domain's path (Global Security Settings; it exists today).
3. **Every user is linked,** in one window for all ([windows-accounts-window.md](windows-accounts-window.md)), or one at a time in Edit User: the shown users, each with its Windows account, a proposal where the names are the same, whether the account is active, and when they last signed in that way. Nothing is linked without a click. Users who are no person who signs in stay without.
4. **Each linked account exists and is active in the directory,** and **an administrator has shown that it works, better two:** each has started the program once in their own Windows session, which signs them in without asking and leaves its line in the Audit Trail.
   For everybody else the window shows "never yet", which is no obstacle: on a computer that runs under one Windows account for all, nobody can sign in that way before the release. After it the log-on window writes who signed in how.
5. **The installation of the release checks it on the server and does not begin** while no shown administrator has a link to an active account and has signed in that way once. With exactly one it warns and goes on only after somebody confirms: two are recommended, since with one alone nobody else can let people in. A practice can have one administrator only. It lists the shown users without a link or with one to an account that is missing or not active, and goes on only when somebody confirms the list.
6. On the day, whoever was forgotten is linked by any administrator in Edit User. If no administrator gets in: the way back in, above.

**The stored passwords stay in the database until the practice says that it needs no way back** (section 11), as they are in the backup of that evening, with which the release before works. Then the server's tool puts a random value that fits no password in place of each. Not a blank: an older release or another program could take that for "no password needed".
The columns stay, as they are Open Dental's.

**When somebody leaves:** their Windows account is switched off, which ends every way in at the next sign-in, and their user is hidden, which ends the session that is open at once. If their account name is given to somebody else later, that person would be linked to the old user; hiding prevents it, and the window of step 3 names links whose user is hidden.

### 8.6 What goes

| | Places (looked through at `6d75d92ee`) |
|---|---|
| **Checking a typed password** | `Authentication.cs` (its part for users), `Userods.CheckUserAndPassword` with its callers `FormLogOn.cs:269,286`, `FormLoginFailed.cs:54`, `UserLogOn.cs:89` and `FormOpenDental.cs:6955`; `FormLoginFailed` whole |
| **Setting one** | `FormUserPassword` with File > User Password, the password button and "must be changed" of Edit User, the password that Copy User, Provider Setup, Edit Provider and the students' window ask for, `SecurityL.ChangePassword`, `PasswordSaves`, `TypedPassword`, `NewPassword` |
| **Start passwords, and being made to change one** | `StartPasswords`, `StartPasswordL`, `UserLogOn.ResetPasswordIfRequired`, `CheckPresentPassword` |
| **Nobody has one yet** | `Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache`, `GetAdminWithoutPassword`, `SetPasswordOfAdminWithoutPassword`; `DatabaseMaintenances.cs:11668` lists users without a Windows account instead |
| **Settings** | `PasswordsMustBeStrong`, `PasswordsStrongIncludeSpecial`, `PasswordsWeakChangeToStrong`: length, strength and age are the domain's rules. `DomainLoginEnabled` and `DomainLoginForSigBoxes`: always on. The path and the domain's identifier stay |
| **The stored value in lists** | `UserodCrud.cs`, the users in memory, each `SELECT *` on `userod` (`Userods.cs`, `Providers.cs:585`, `CDSPermissions.cs:54`): the service's rows have no such field |
| **Bridges and other programs** | the hash from eClinicalWorks (`FormOpenDental.cs:1140-1157`); Central Manager's sign-in and push (`FormCentralLogOn.cs:222,229`, `CentralUserods.cs:81`, `CentralPasswordReset`, `FormCentralPasswordChange`, `FormCentralUserPasswordEdit`); the Middle Tier (`DtoProcessor.cs:162`, `Security.cs:438`) |
| **In the API** | `setUserodPasswordHash`; `PasswordHash`, `IsStrong` and `IsPasswordResetRequired` in `saveUserod`, `copyUserod`, `createProviderUsers`, `saveProvider` and `applyCentralSecurity`; `badge_needs_password`. Then nothing made from a password reaches the API at all |
| **In the texts** | [ANS-ACCESS](../port-notes/ANS-ACCESS.md), "Users and passwords" in [installing.md](../admin/installing.md#users-and-windows-accounts), section 4.2 of [api-security-practice.md](api-security-practice.md#42-passwords), the how-to guides of signing in: rewritten with the release, as they describe what holds until then |

The windows are built and switched off: with `DomainLogin.IsWindowsAccountsOnly` none of them asks for a password or has a rule for one ([SIGNIN-1](../port-notes/SIGNIN-1.md#no-password-in-any-window)).

`tools/DevDbTool` (`SchemaCheck.cs:206`, `InitSqlScrub.cs:191`) stays: it works on a database file. Tests give the program a directory of their own, as now (`DomainLogin.Directory`); the program itself has no setting that would choose one.

**Outside this repository** other programs may read the practice's users with the workstations' database account. Before that account goes (section 11) each practice looks for its other users: computers with an older release, plug-ins, programs beside this one. A guide for the administrator says how: the database's list of accounts, and a day of its record of statements.

### 8.7 Better and worse than today

| Better | Worse |
|---|---|
| Open PMS and its database hold nothing from which a password could be guessed, no backup of it either | **A practice without a domain cannot use the program** |
| One password for each person, with the practice's own rules for length and age | **When the directory is away, nobody can sign in.** Today a password of the program works without it |
| Whoever leaves is switched off in one place, and with the badges of 8.4 there too | Everybody needs a Windows account of their own, also where a room's computer runs under one for all |
| Somebody who works in their own Windows session types nothing | Somebody who leaves such a session unlocked leaves Open PMS open as well; Windows' own lock after a pause matters more |
| A forgotten password never comes to an administrator of Open PMS | It needs whoever looks after the domain, also early in the morning |
| No start passwords, no lists of them, no rules to keep up; much code goes | An account that is locked in Windows is locked for Open PMS too |
| | The password typed in Open PMS opens more than Open PMS. A computer that somebody has tampered with could take it, as at Windows' own sign-in |

**What does not change:** a computer that somebody has taken over, with its certificate, can say that anybody has signed in. The API trusts the program's word; that is the rule. What they do stands in the audit trail with that computer's certificate, and it can be revoked at once.

## 9. What else needs the database

Backups, repairs and the set-up of databases move to the server, and add-ons must change (owner, 2026-12-27: "Yes, to the server").

| | Today | Then |
|---|---|---|
| **The start** | 118 trips to the database | the session and `getReferenceData` |
| **Version, update in progress, damaged database** | `DataConnection` reads preferences before anything else | in the answer that every client may ask before a session (the API's health and version) |
| **The update itself** | the updater reads `forkreleasepart` (`UpdaterSupport.cs:145`) | a download with the certificate alone, before anybody signs in. The check of the signature stays as it is |
| **The database's time** | `MiscData.GetNowDateTime` | the time in every answer (`ServerDateTime`), gone on by the computer's running time; built, switched off ([READS-RD9](../port-notes/READS-RD9.md)) |
| **Database Maintenance** | 246 methods of checks and fixes | the window stays and calls the service's checks (16 `run…MaintenanceCheck` operations, each with Check, Break Down and Fix; built, switched off, [READS-SETUP](../port-notes/READS-SETUP.md)), and `listMaintenanceRuns` shows what ran before, with counts only. Optimize, repair, redundant indexes and the storage engine are commands on the server; the program writes no log file of its own any more. A few checks that only make sense at a workstation's own connection aren't at the service, and the window says so |
| **Schema steps, a new database** | the runner at the first start; `new-database.sql` | the service applies the steps at deploy (owner, 2026-12-05); the program's runner ends with the last area. A new database is made on the server |
| **Backup** | the window copies the database table by table (`MiscData.MakeABackup`) and archives old data | a scheduled job of the server. The window stays: when the last one was, whether it was good, "Back up now", Remove Old Data. Places that make a backup first (maintenance, fee schedules) ask the job. Built, switched off ([READS-SETUP](../port-notes/READS-SETUP.md), section 11) |
| **Replication, the report server, the read-only and the archive server** | setup windows, a check of each query | set up on the server, as only the service reads. The setup windows aren't offered any more ([READS-SETUP](../port-notes/READS-SETUP.md)); without the API they stay |
| **User Query, report files (RDL) and the report designer** | any SQL, typed or in a file (`RdlEngine/Definition/Query.cs:181`) | end (9.1) |
| **Letter merge** | a query over a chosen list of fields (`LetterMergesQueries`) | an operation that takes names from a fixed list of fields |
| **Bridges** | read the patient, then start the other program | read the patient's row like any window |
| **HL7** | the program and a service that is not shipped | the service's jobs, by [their design](api-hl7.md) |
| **Jobs in the program** (threads of `FormOpenDental`) | on a workstation | jobs of the service, as decided for periodic work |
| **Image files stored in the database** | `DataStorageType.InDatabase` | `getDocumentFile` answers the picture wherever it is kept; the program no longer needs to know |
| **Image files in the shared folder** | the program opens the folder | no database access, so it may stay at first; then through the service, which checks the permission for each picture, once that is as fast (1.1) |
| **Central Manager** (not shipped) | an account at each practice's database | through each practice's API (`applyCentralSecurity` is planned). Until then it keeps its account, on its own computer |
| **Middle Tier** (not shipped) | sends the S methods to a server | the API replaces it. Its lines in the S methods go when the direct code goes |
| **Plug-ins** | can use the program's database classes | those refuse at the end. A plug-in reads through `ApiRows` and the screens' operations; `PluginExample` shows how |
| **The connection settings, Choose Database** | server, database, user, password in the configuration file | the API's address and the certificate. The tool's database page ends, and the setup removes the old password from the file |

### 9.1 User Query and report files end

The owner removes them deliberately (2026-12-27: "No saved queries", "Remove them all"). The API takes no SQL, so nothing takes their place: no approved queries, and no tool for them on the server. They end in the one release, with the packages RD-8 and RD-9. Until then they stay as they are.

**What goes:**

| | |
|---|---|
| **User Query** | Reports > User Query, the button in the Reports window (`FormReportsMore.cs:288`), `FormUserQuery`, `FormQueryEdit`, `FormQueryParser` |
| **Its favourites** | Reports > User Query Favorites with the released queries in the menu, `FormQueryFavorites`, the list `UserQueries` in memory |
| **A query as a filter** | the box in the patient list for mass e-mail (`FormAdvertisingPatientList.cs:60,219`); its other filters stay |
| **Report files (RDL) and the designer** | Custom Reports with its folder setting (`ReportFolderName`), `FormReportCustom`, `FormReportForRdl`, the projects `RdlEngine`, `RdlViewer` and `RdlDesign`, and their tests |
| **What only guarded them** | the permissions User Query Admin and Command Query, `Db.IsSqlAllowed`, `DataConnectionCancelable`, the settings `UserQueryDefaultRaw` and `ReplicationUserQueryServer` |
| **Query Monitor** | it shows the program's questions to the database, and there are none. The log of API calls takes its place |
| **The stored queries** | the table `userquery` is Open Dental's and stays, empty. The practice removes its rows by a data step on the server, after the release; the program and its schema steps delete nothing |

**What stays:**

| | |
|---|---|
| **All built-in reports** | one operation for all of them (3.4) |
| **`FormQuery`, as the viewer of built-in reports** | with its grid, printing and export; without the box for the query, Add and Favorites (`FormQuery.cs:83,249,958`). It shows the rows of a report's operation. Used by the raw reports, the Report buttons of the Recall list and the Confirmation list, evaluations, the search in patients' notes, the credit card reconciliation, the public health reports |
| **Patients - Raw and Referrals - Raw** | staff choose fields and conditions; today the window makes SQL of them (`FormRpPatients.cs:1166`). Then it sends their names, from fixed lists that the operation declares; the fields a user may not see aren't offered, and the operation refuses them with 403 ([section 3a](private-fields-on-screens.md#3a-fields-that-staff-choose)). The result shows in `FormQuery` |
| **Letter merge** | whole. Staff type no SQL there; its fields come from fixed lists (`FormLetterMergeEdit.cs`, `LetterMergesQueries.cs`), and an operation takes their names |
| **The permission User Query** | it is what the raw reports and the two Report buttons ask for (`FormReportsMore.cs:698-761`, `FormRecallList.cs:576`, `FormConfirmList.cs:372`), so it stays, for these. What it is called then is settled with RD-8 |

The release notes say it before a practice updates. A report that a practice misses can become a built-in one: designed for every practice, like any feature.

## 10. Proof

1. **Both ways on the same data, field by field.** The API trial ([api-trial.md](api-trial.md)) has the service, its users and the comparison; its last run has every area on at once, as the release will. A `ReadTrial` calls the S method directly and routed, one after the other, and compares the results: name, type and value of every column of a `DataTable`
   and its order of rows, every field of an object, every list. An allowed difference needs a reason in a list, as for writes; there should be next to none.
2. **For every read that the API can answer.** A method with a line `IsReadRouted` that the trial does not name fails a test, so none is forgotten. The arguments come from the data: the fullest days and patients, the edges, one that finds nothing; a read without any is a problem.
   Each runs as a user with all rights, the front desk, one without any right, and one with one clinic. A masked value is compared with what the window shows this user. ([Built](../port-notes/READS-G10.md))
3. **Time and calls** of both ways are written beside the result, as measured and worked out for 0.3, 3 and 10 ms on each round trip. Being slower than the direct read is a remark there, not a failure; the budgets of 1.1 are held by G9. The service's session will measure five reads and the start, with 5 and 20 ms on each of its two links, and the long report of 5.4 with 30 clients.
4. **Up to date:** the tests of 1.2, with an answer held back, events doubled, turned round and dropped, another series, midnight, and two programs at once. Every save against every screen (4.3) in the final runs.
5. **No database access.** `DataConnection` gets a guard for the tests that throws for any question on the tables of a routed area, later for any question. The main suites and the window tests run with it. At the end the last test starts the program with no database settings at all, signs in and opens every window of the window tests. Until then [`tools/NoDatabaseWatch`](../../tools/NoDatabaseWatch/README.md) lists, in any suite and in the trial, each question that a window still asks.
6. **The list only gets shorter.** `DirectReaders.tsv`, like `DirectWriters.tsv`: each table with its count of direct reads. A new one fails.
   The five tables of child care (`child`, `childparent`, `childparentlink`, `childroom`, `childroomlog`) stay in it and are no work: only Open Dental's own in-house database has them (`SchemaVerifier.ArrayHqOnlyTables`), and their windows open only with a preference that no window sets.

A difference found is a bug of the program that the move fixes, a decision of the owner, or to close, as for writes ([api-migration.md](api-migration.md#8-checks)). An area with one to close is not switched on.

## 11. Order and packages

**One release** (owner, 2026-12-27, "Wait for everything"): what the program saves and what it reads through the API come to practices together. There are no releases in steps. The order of building stays, since each package stands on the one before:

| Package | What | Needs |
|---|---|---|
| **RD-0** Groundwork | **Service:** first what speeds up today's areas as well: the ping, the checks in memory, compression, the connections for reports, `AsOf` and the events of 4.3. Then "up to N", 304, permission and clinic by one function, a save that answers a screen. **Program:** the pieces G1 to G12 (section 15) | nothing |
| **RD-1** Lists in memory, the start | `getReferenceData`, the kept copy: the pieces L1 to L5. **In the service at the same time:** the day's schedule and the patient search, the two reads that today's operations cannot give (1.1) | RD-0 |
| **RD-2** Areas whose writes are the API's already. [Compared](../port-notes/READS-RECALLS.md) | recalls, statements, e-mail, maintenance: their own windows | RD-0. The first proof, on small screens |
| **RD-3** Patients and schedule. Compared: [Select Patient](../port-notes/READS-S1.md), [the day](../port-notes/READS-S2.md), [Family](../port-notes/READS-S3.md), [Edit Patient and referrals](../port-notes/READS-EDITPAT.md), [Edit Appointment and the lists](../port-notes/READS-APPT.md) | Select Patient, Family, Edit Patient, referrals; the schedule, Edit Appointment, the confirmation and planned lists. Its first screens are the measure for all others (15.4) | RD-1 |
| **RD-4** Tasks and alerts. [Compared](../port-notes/READS-TASKS.md), and [the plan for the build](../port-notes/READS-TASKS.md#part-6-the-plan-for-the-build), with the mailbox of RD-2 | tasks, commlog, alerts, the signals without a row | RD-0 |
| **RD-5** Chart, Treatment Plan, Images. Compared: [the Chart](../port-notes/READS-CHART.md) ([the module is built](../port-notes/READS-CHART.md#the-build)), [the Treatment Plan](../port-notes/READS-TP.md) (the module is [built](../port-notes/READS-TP.md#the-package-what-is-built-in-which-order)), [Images and forms](../port-notes/READS-IMAGES.md) | the three modules with their windows, perio, prescriptions, sheets | RD-1 |
| **RD-6** Account, claims, insurance. Compared: [the Account and the claim windows](../port-notes/READS-RD6.md) (the Account is [built](../port-notes/READS-RD6.md#14-built-the-account), so are [Edit Claim](../port-notes/READS-RD6.md#13-edit-claim-as-built), Edit Claim Procedure, a claim's form, [Insurance Claims](../port-notes/READS-RD6.md#18-insurance-claims-as-built) [the ERA windows](../port-notes/READS-DEPOSITS.md#10-the-era-windows-as-built) and [the files of a claim's attachments](../port-notes/READS-RD6.md#19-the-files-of-a-claims-attachments-as-built)), [deposits and ERAs](../port-notes/READS-DEPOSITS.md) (insurance payments and deposits are [built](../port-notes/READS-INSPAY.md)), [payments, payment plans, adjustments, charges and cards](../port-notes/READS-PAYMENTS.md) (built, switched off). [Insurance plans](../port-notes/READS-INS.md), begun | the Account, payments, payment plans, Edit Claim, claim payments, carriers, fees | RD-1 |
| **RD-7** Office. Compared: [setup windows](../port-notes/READS-SETUP.md) (most of them built, switched off), [program links](../port-notes/READS-LINKS.md), [the refresh signals](../port-notes/READS-SIGNALS.md), [accounting and supplies](../port-notes/READS-ACCT.md) (both are [built](../port-notes/READS-ACCT.md#8-built-supplies), and [the time clock](../port-notes/READS-ACCT.md#9-built-the-time-clock)) | accounting, time clock, supplies, setup windows, users, audit trail | RD-1 |
| **RD-8** Reports. [Compared, and what is built](../port-notes/READS-REPORTS.md) | the built-in reports, the raw reports with their fixed lists of fields, letter merge | the figures of RD-5 and RD-6 |
| **RD-9** Without the database | signing in, the update, backup, plug-ins, the day sheet, the settings; User Query and report files end (9.1) | all others; for signing in, every user linked to a Windows account (8.5) |
| **Later, by itself** InnoDB | the tables' engine (5.4) | RD-9, and the owner's own yes, which is not among the answers here |

**The window that links all users to their Windows accounts** (8.5, step 3) comes ahead of all this, in any release before: a practice needs time for it, and it needs nothing of the packages.

**Every package lands switched off.** `IsReadRouted` answers no for every area of the build, as an area's writes do before it is in `ApiRouting.AreasInThisBuild`; only tests switch one on. So `main` stays releasable: a release with fixes can go out on any day and reads as today. The trial runs both ways on the same data (section 10), area by area as they are done.

**What goes together.** The two lists of a release are `ApiRouting.AreasOfRelease` (saves) and `AreasReadOfRelease` (reads). `ReleaseCombinations` says which of them can be on only together, a test holds every build to it, and a program with another choice doesn't start (exit code 179, before it asks the API or the database anything):

- setup lists, procedures, patients, appointments, insurance setup, treatment plans and the chart's records are saved through the API together, and with statements and supplies: each is written by a save of another one;
- the preferences, tasks and images with these or after them; the ledger and accounting together, with these or after them; users, providers and clinics last;
- every area is read through the API or none, and only once every area is saved through it: a computer that writes a table itself tells nobody (4.3), and with the lists in memory the refresh signals end;
- reading needs the sign-in with Windows accounts only ([8](#8-signing-in)): the users in the lists have no password, so a password of the program could be neither checked nor changed;
- the claims are the API's to write as soon as one of the first seven is, whoever sends them ([legacy-claims-sending.md](legacy-claims-sending.md), section 9): a practice whose database lacks that step doesn't start either;
- the release's schema step ([2026123001](../../db/migrations/2026123001_areas_through_the_api.sql)) marks the database for all of them: a program of an earlier version stops at its start. One that is still open would go on writing until it is closed, so the step does not run while a computer was heard of in the last 7 minutes, and gives these computers' numbers. All checks are asked before the first step runs, and with them the service's own rules: a practice with HL7 messages, a medical lab's too, or eClinicalWorks stays on the version that it has until the service exchanges them;
- without a database only with the lists: `StartWithoutDatabase.IsOn` asks for both.

**What a service must have for each area** is in [api-areas.json](api-areas.json), written from the program's own lists: the feature with its path, the jobs, every operation for the saves and for the reads, and what else the reads need of it. One that is missing refuses the whole area.

**The way with a database stays tested** as long as it is in the program: every test project has the areas of before the move, whatever the release does (`tests/Shared/TestAreas.cs`), and a test of the way through the API says so itself.
**The last change before the release** puts all areas in at once, those of the writes and those of the reads. What must hold on that day:

- no table that a screen shows has a direct writer left (4.3), and the guard throws for any question to the database;
- every screen is within its budget (1.1), and every save with its screen (1.2);
- the whole trial is run again with everything on, as the areas ran one by one before;
- the service that serves it all is installed first. An area whose operations it does not list is refused, as now;
- the user's own tasks (`getMyTasks`) are read from a service whose answer has, for a user who is limited to clinics, only the tasks of these and of no clinic ([1.5](../port-notes/READS-TASKS.md#15-whose-clinics)).

One release for everything is a larger step for a practice than ten small ones would be. What makes up for it: the trial with everything on, over the practice's own way of working on made-up data, and the way back below.

**Side by side:** after RD-0 and RD-1, the packages RD-3 to RD-7 meet only in the specification, the generated client and `ApiFreshness`, which are changed by one track at a time. A track that waits for the service writes its mapping and its comparison against the stand-in.

**A screen lands whole.** No screen reads partly from the service and partly from the database. The Chart's notes show procedures, appointments, lab cases, prescriptions, commlogs, tasks and forms, so the Chart is done when all of these are.

**How long it takes:** section 15.4 has the first estimate for the program's side.

**The way back is the backup of that evening, and nothing else:** the database, the service's own records and the images, made when Open PMS is closed everywhere and before the service applies the release's steps. What was entered since is lost, or is typed in again. The release before doesn't open the database as it is then: it stops at a step that it doesn't know (exit code 172, [release-process.md](../develop/release-process.md#startup-checks)), so that no computer writes beside the API. The service of the version before goes back with it, since the new one works only on a database that has the steps. No script takes the steps' marks out.

**When the account goes.** The release does not use it. But the release before it does, on the database of the backup. So:

1. Every computer runs the release, and the search of 8.6 has found no other user of the account: a script on the server **locks** the account. Not on the evening itself. Going back afterwards means putting the backup back and unlocking the account.
2. The practice says it needs no way back: the account is **deleted** on the server, the setup has removed the password from each computer's settings, and the stored passwords of the users are replaced (8.5).

The direct code goes from the program one release later, with the Middle Tier's lines and the SQL of the 1,357 methods.

## 12. The owner's answers

Asked as cards, answered on 2026-12-27 ([owner-questions.md](../decisions/owner-questions.md#reading-without-the-database-one-release-and-answers-of-the-day-2026-12-27)):

| Question | Answer | Where |
|---|---|---|
| User Query and own report files, when nobody may send SQL | "No saved queries"; the existing ones: "Remove them all" | 9.1 |
| What a computer can show when the API is not running | "Schedule copy" | section 6 |
| Backups, repairs, making and choosing a database; add-on programs that read it | "Yes, to the server" | section 9 |
| May people prove their password to the API, without sending it | "No, keep the rule" | section 8 |
| How people sign in | "Windows accounts only"; knowing that a practice without a domain can then no longer use the program: "Windows only, for everyone" | section 8 |
| First what is saved, then what is read? | "Wait for everything" | section 11 |
| Does a badge stop with the person's Windows account, asked at each swipe? | "Yes (Recommended)" | 8.4 |

## 13. What the specification and the service add

A request to their own sessions; each is designed there. "In the specification" means its main at `480703b` (2026-12-27); it does not say that the service serves it yet.

| | What | Why |
|---|---|---|
| 1 | **In the specification:** `AsOf`, a series and a number, on every answer, and the screen's own beside the save's (4.1); "up to N" on the stream every 5 seconds; a number never written declared dead | 4.1, 4.4 |
| 2 | The events of 4.3: none without its change and no change without one, in every process, waking the streams at once; events for the signals without a row | 4.3 |
| 3 | **In the specification** (`Openpms-Screen`, `x-screens`): a save may name a screen in a header and gets it with its answer, or the reason why not: the saves of 4.2, each with the screens allowed for it | 1.2 |
| 4 | **In the specification** (`x-changed-by`, with `Covers` in the answer): each screen's event types, with the test of 4.3 | 4.3 |
| 5 | 70 to 100 screens' operations (an estimate) and one form for the reports, each with today's figures; one source for the account's rows and for benefits left. **In the specification:** the modules (`getFamilyModule`, `getAccountModule`, `getTreatPlanModule`, `getChartModule`, `getImagesModule`), Edit Appointment with its lists, Edit Procedure, Group Note and Perio, the claim windows, deposits and ERAs, recalls, reactivations, billing, the mailbox, tasks, setup windows, accounting and supplies, and `fillSheet`, `fillSheets`, `fillEForm`. The papers in section 11 say of each what the program takes from it and what is still missing. **Not yet:** the reports | 3.1, 3.4 |
| 6 | **In the specification:** `getReferenceData` with versions, with the eleven lists that have no operation of their own; the day's schedule (`getAppointmentPeriod`, `getWaitingRoom`); the patient search (`searchPatients`) | 1.1, 3.3 |
| 7 | **In the specification:** `x-filter` on every filter of a list (column, comparison, key); 118 filters on 71 lists, most with many keys in one call. Still to come: what a list leaves out by itself, and the rest of the 263 filters on 117 tables, each only on a column with an index or on a small table; a resource for the tables that have none and are still used (`terminalactive`, `activeinstance`, `forksetting`, `updatehistory` and others: `lacks` is "no resource" in the inventory). For the pages of a list: an order that is said in the specification, ends with the key, and does not change for a row (a list ordered by a name or a place can lose a row
that is moved between two pages; a `Next` that names the last row in place of a number would end that); `Next` for `listOrthoHardwares` and `listReqStudents` too; `explode: false` for every filter with several values, since the service parts them at the comma | 3.2 |
| 8 | The 43 operations that a read of the inventory needs and that have no route yet | 2 |
| 9 | The ping only after idle seconds; sign-in and permission checks in memory; compression, but not of a token; 304 everywhere, with a version that knows the date, the preferences and the user's rights; `Server-Timing`; a pool measured with 30 workstations; connections, time limits and portions for reports | 4.3, 5.2, 5.4 |
| 10 | Permission and clinic limit settled for each read before it is served; the audit line of an opening; operations for one purpose where a field or a secret needs one | 7 |
| 11 | Signing in with Windows accounts only: the names for the log-on window, while the practice shows them; `findAuthDirectoryUsers` also for a user picked there and for a badge, with the linked account in its answer; no session for a user without one, and `Password` no longer a way; a lock that ends no open session (8.2); a last administrator is one with a link; `restore-admin` links an account; the day sheet's list of accounts; the operations and members of 8.6 end. The update's download and the version before a session | 8, 9 |
| 12 | The raw reports and letter merge: operations that take names from a declared list of fields and conditions | 9.1 |

**In this order:** 1, 2 and 9 first: they are the ground for everything, and make the areas that already go through the API faster too. Then 6. Then the screens of 5, area by area, each with 3, 4, 7, 8 and 10 for what it needs and with both ways compared. 12 with the reports, 11 last. Section 15 names for each piece of the program the items it waits for.

## 14. What other designs left for this one

| Left "until reads move" | Where it goes |
|---|---|
| Signals of tasks, `SignalNums[]`, ShutDownNow, ActiveInstance, Print, the kiosk ([api-tasks-commlog.md](api-tasks-commlog.md)) | RD-4; 4.1 makes `SignalNums[]` unnecessary |
| `TickRefresh` on signals ([api-appointments.md](api-appointments.md)) | RD-3 |
| Family balances shown from the stored aging ([api-ledger.md](api-ledger.md)) | RD-6 |
| Unmasking a number or a birth date ([api-patients.md](api-patients.md)) | section 7; RD-3 |
| Two writers of the audit trail and of failed sign-ins, and where a password is checked ([api-security-practice.md](api-security-practice.md)) | section 8; RD-9 |
| The two database passwords among the settings ([api-preferences.md](api-preferences.md)) | they end with RD-9 |
| `SheetFiller` fills in the program ([api-images-forms.md](api-images-forms.md)) | RD-5: the service fills (`fillSheet`, `fillSheets`, `fillEForm`), both compared |
| The wiki's read-only copy ([api-setup-lists-2.md](api-setup-lists-2.md)) | RD-7: a job of the service |
| Time card and payroll files ([api-accounting-time-supplies.md](api-accounting-time-supplies.md)) | RD-7: made by the program, from the API's figures |
| A save reads the row first, for its ETag ([api-rows.md](api-rows.md), [api-treatment-plans.md](api-treatment-plans.md)) | ends with each area: the window has the ETag of what it shows, and a save is one trip |

## 15. The plan for building

RD-0 and RD-1 of the program, cut into pieces of one helper each. Every piece lands switched off, with its tests, and is useful to those after it. "Item" is a row of section 13. The service's session does the specification and the service, the program's side does the pieces, in the order of section 11;
that session begins with items 1, 2 and 9 after its next tag, design first in its own repository.

**The stand-in** is the tests' own small server (`FakeApiServer` with `FakeRowsApi` and `FakeEventsApi`): the program's real transport, certificates and events, without the service. It shows that the program does the right thing with an answer; that the answer is right shows only in the trial.

### 15.1 Groundwork (RD-0)

| | Piece | Files | Waits for | Tested without the service by | Budget it holds, and the test |
|---|---|---|---|---|---|
| **G1** | **`SendAsync`** beside `Send`, over one piece of code | `ApiTransport.cs`, `ApiSession.cs` | nothing | `ApiSendAsyncTests`: every status, time limit, cut connection and cancelling, both ways alike | the window answers the mouse within 50 ms while an answer is held back 2 seconds; one call costs no more than now (5.1): `ApiLatencyTests` as it is |
| **G2** | **What an answer says of itself:** `AsOf`, 304 with `If-None-Match`, compression, `Server-Timing`, the screen's name in a header and what became of it; connections kept while the program is in use. **[Built](../port-notes/READS-G.md#g2-what-an-answer-says-of-itself)** | `ApiTransport.cs`, `ApiTls.cs`, new `ApiAnswerSays.cs`; the stand-in | G1 (same file). To be of use: items 1, 3, 9 | the stand-in answers each form. The 16 MB limit counts what is unpacked; a compressed answer with a token is refused | all lists at once: at most 0.5 MB on the wire (counted: 0.35 of 4.0); a 304 has no body: a count of bytes |
| **G3** | **`ApiFreshness`:** the two numbers, the series, the four rules of 4.1. **[Built](../port-notes/READS-G3.md)** | `ApiFreshness.cs` | nothing | by itself, without a window: the example 97, 99, 100; every order of saves, reads, events and waits, checked against a small model of the API; a restored database; many threads at once | 1.2, the computer that saved: **0 old states drawn** in every order; 0 calls after a save that brings its screen, 1 after any other |
| **G4** | **Events followed by number:** "up to N", three signs of life missed, `reset`, waking up, midnight, which events concern which screen. **[Built](../port-notes/READS-G4.md)** | `ApiEvents.cs`, `ApiEventStream.cs`; new `ApiEventHistory.cs`, `ApiChangedBy.cs`, `ApiScreenRefresh.cs` | G3. To be of use: items 1, 2, 4 | `ApiEventsFollowedTests`, `ApiScreenRefreshTests`: the events held back, twice, out of order, dropped, cut | 1.2, other computers: 1 second in 50 of 100 cases, 2 in 95; a cut is noticed within 15 seconds and right 2 seconds after: 200 events from the stand-in |
| **G5** | **`ApiRows` reads:** `Get`, `GetMany`, `List` with declared filters. **[Built](../port-notes/READS-G.md#g5-plain-rows-and-lists-apirows)**, with 400 filters on 152 tables: those that `x-filter` describes, an index serves and that take nothing personal, and two that it describes in words; `GetMany` for 15 tables | new `Rows/ApiRowReads.cs`, `ApiRowTable.cs`; `tools/api-client/` and what it generates | item 7 for the filters still missing and the other tables' keys, item 8 for the 43 operations | `ApiRowTableTests`, `ApiRowReadsTests`: each table there and back, each column; pages; 200 keys | 200 keys are one call, a list of three pages three: counted |
| **G6** | **`IsReadRouted`,** the switch, empty in the build. **[Built](../port-notes/READS-G6-G8.md)** | `ApiRouting.cs` | nothing | `ReadAreaTests`: no area is on; one cannot be on while `DirectWriters.tsv` has a writer of a table it shows | none; off, it asks nothing: counted |
| **G7** | **The guard:** a question on a table of a routed area throws, in tests only. **[Built](../port-notes/READS-G6-G8.md#g7-the-guard)** | new file beside `DataConnection.cs`, and one call in it | nothing | questions with joins, names in quotes, comments, temporary tables; every way `DataConnection` sends one | the end of section 10: **0 questions** to the database |
| **G8** | **The two lists that only get shorter:** `DirectReaders.tsv`, `UiThreadReads.tsv`. **[Built](../port-notes/READS-G6-G8.md#g8-the-lists-that-only-get-shorter)** | `tests/ProjectFileTests/` (new files) | nothing | they are tests: a made-up new read fails | 5.3: no new read that makes the window wait |
| **G9** | **The budgets as a test:** a table of 1.1 (screen, calls, milliseconds), with the relay that adds 0.3, 3 and 10 ms | `tests/OpenPmsApiTests/` (new `ReadBudgets.tsv`, `ReadBudgets.cs` with the screens built so far, `ReadBudgetTests.cs`; the relay moves out of `ApiLatencyTests.cs`: [built](../port-notes/READS-G.md#g9-each-screens-budget-as-a-test)) | nothing | a made-up screen with one call too many fails | **this is the test for 1.1.** Calls are counted in every run; times are measured only on a quiet computer (`OPMS_PERF`), beside the direct read |
| **G10** | **`ReadTrial`:** one method both ways, compared field by field, with its arguments from the data. **[Built](../port-notes/READS-G10.md)**, run so far against a stand-in only | `tests/ApiTrialTests/`: `Reads/`, `Compare/ReadComparer.cs`, `ReadsRoutedTests.cs` | the trial's harness on `main`; G5, G6. To run: any served read | the comparison by itself: a wrong type, a wrong order, a missing row, a value off by a cent are each found | "never slower than the direct read": writes the time and the calls of both ways |
| **G11** | **`ScreenLoader`:** a screen's answer in the background; the patient before is given up; Save is grey until it is there. The same idea as `PictureLoader`, for one answer. **[Built](../port-notes/READS-G.md#g11-a-screens-answer-in-the-background-screenloader)** | new `CodeBase/Utilities/ScreenLoader.cs` | nothing (it takes the call as a function) | `PictureLoaderTests` as the model: two patients quickly after each other, an error, a closed window | the window answers within 50 ms; the frame of the screen at once |
| **G12** | **A save names its screen,** and its answer fills it. **[Built](../port-notes/READS-G.md#g12-a-save-names-its-screen)** | new `ApiSaveScope.cs`; `ApiSession.cs`, which every area's saves go through; `ApiScreenRefresh.cs`, `ApiFreshness.cs` | G2, G3. To be of use: item 3 | the stand-in answers each of there, left out for time, not allowed, failed; a repeated save | 1.2: 0 calls after a save that brings its screen, at most 1 after any other: counted |

**Saves that answer 204** answer 200 with the screen alone when one is asked for. They stay operations without an answer type (`Send<ApiEmpty>`): the transport reads `Screen` beside the answer type, for every save alike.

### 15.2 Lists in memory and the start (RD-1)

| | Piece | Files | Waits for | Tested without the service by | Budget it holds, and the test |
|---|---|---|---|---|---|
| **L1** | **`getReferenceData`** read, and each list turned into the rows its cache holds. A column that a list leaves out stops whoever reads it. **[Built](../port-notes/READS-L1.md)** | new `ReferenceData.cs`, `TableColumns.cs`; the generated client | G2, G5; the specification of item 6 | the stand-in serves all lists; each cache filled from it equals the one filled from the database, column by column | one call for the lists of the start: counted |
| **L2** | **Where a cache is filled:** from L1 when switched on. `LimitedBetaFeatures` leaves the refresh. **[Built](../port-notes/READS-L2-L4.md)** | `Cache.cs`, `CacheAbs.cs`; new `ListsInMemory.cs`, `CacheLists.cs` (`FeeCache` holds no list of its own and stays) | L1, G6 | each of the 118 lists that stay (120 without `LimitedBetaFeatures` and the saved queries) asked for by its own methods, both ways | the lists' part of the start: 1 call in place of 41 questions |
| **L3** | **The kept copy** on the computer: protected by Windows, with versions, used only after the service has said which hold. **[Built](../port-notes/READS-G.md#l3-the-lists-kept-on-the-computer-referencedatastore)** | new `ReferenceDataStore.cs` | nothing | a damaged file, one from another computer, an older version, another series: each is thrown away and all is loaded | a normal start brings less than 20 KB of lists (goal; today 788 KB for the whole start): a count of bytes |
| **L4** | **Lists follow events:** one list asked for again, several events once. Tells the screens which preferences have another value (`NotePreferencesChanged`), as an event names only their key, and that the user's permissions or clinics changed (`NoteRightsChanged`). **[Built](../port-notes/READS-L2-L4.md)** | new `ReferenceDataFollower.cs` | G3, G4, L2. To be of use: item 2 | 100 changes of definitions in a second make at most 2 calls; an event during loading is not lost | 1.2, other computers |
| **L5** | **The start:** session, lists, first module. The main window tells the stream when Windows woke and at each input (`ComputerWoke`, `NoteInput`), and says when it is not open. **[Second half built](../port-notes/READS-G.md#l5-the-start-second-half), off with the rest.** **[First half built](../port-notes/READS-G.md#l5-the-start-first-half)** | `FormOpenDental.cs` and its parts, new `ApiStreamWatch.cs` | L2, L3; item 6 | the program starts against the stand-in, by `PerfTests`' own step for the start | 3 calls, 300 / 400 ms together, and the whole start no longer than today: G9 |

The job that turns the program's signals into events is no longer needed: in the one release nobody writes directly any more, so every change has its event.

### 15.3 What can begin now, and what meets

**Now, without the service and side by side:** G1, G3, G5 (for the filters that exist), G6, G7, G8, G9, G11, L3. No two of them change the same file.

| Then | After | Because |
|---|---|---|
| G2, then G12 | G1 | both of the first change `ApiTransport.cs`; G12 needs the header |
| G4 | G3 | it uses the two numbers |
| G10 | G5, G6 | and when the trial's harness is on `main` |
| L1, L2, L4, L5 | the specification of item 6 | the names of the lists and of the answer. Not the service itself: the stand-in answers until it does |

**Changed by one at a time:** the generator and what it makes (G5, L1, then every screen), `ApiTransport.cs` (G1, G2), the stand-in `FakeApiServer.cs` (G2; the others add files of their own), `FormOpenDental.cs` (L5 alone).

Nine at once is what the files allow, not what is recommended. G1, G3, G5 and G9 come first: all others stand on them or are measured by them.

### 15.4 The measure

**The day of the schedule is the first screen,** because the service builds it early (item 6), because today's operations cannot give it at all, and because it has everything that makes a screen hard: rows from many tables, a clinic limit, colours and texts of the program, a save that brings it back, and other computers that must see the change.

| Screen | What moves | Files | Waits for | Budget (1.1) |
|---|---|---|---|---|
| **S1** Select Patient. [Built](../port-notes/READS-S1.md#e-built) | `Patients.GetPtDataTable`, also used by three other windows | new reads class, one line in `Patients.cs`, `FrmPatientSelect.xaml.cs` | G1, G5, G11; item 6 | opens in 220 / 260 ms; a letter typed 60 / 80; 1 call |
| **S2** A day of the schedule. [Built](../port-notes/READS-S2.md#f-built) | `Appointments.GetPeriodApptsTable`, its fields, the three schedule tables, the waiting room | new reads class, a line in each method, `ControlAppt.cs` | G1 to G6, G9 to G12, L2; items 1 to 4, 6 | 120 / 150 ms; after Edit Appointment 0 calls and 100 / 100; 1 call |
| **S3** Family. [Built](../port-notes/READS-S3.md#e-built) | `FamilyModules.GetLoadData` | new reads class, `ControlFamily.cs` | as S2; items 5, 10 | 50 / 100 ms; 1 call |

**S2 gives the measure, S3 checks it.** Family is the smallest screen of one patient, and adds what a day does not have: whether this user may open this patient, masked numbers, and the audit line of opening. For each of the three is written down:

- the methods replaced and the fields compared;
- the differences found by the trial, by kind (the program's bug, the service's, a decision);
- how many rounds until there was none;
- the time spent on each side: specification, service, program, comparison.

**The first estimate** (2026-12-28), for the program's side of the other screens. It rests on [Family](../port-notes/READS-S3.md#f-the-measure) alone, as the time of the day of the schedule was not recorded, and Select Patient came after it:

| | Family | The others |
|---|---|---|
| Size | 33 reading methods, 1 screen | about 1,320 methods with a need of their own, 68 to 98 screens: **40 to 100 times Family** |
| Work of the AI assistant that builds it | 0.5 hours | 20 to 50 hours |
| Waiting for builds and tests | 2.2 hours, 16 runs | 90 to 220 hours when every screen has runs of its own; it is the larger part, and shrinks with every screen that shares a run |

- **By methods it is the lower figure, by screens the higher.** Family is the smallest screen of one patient, so the figure by screens is too low for the Chart, the Account and Edit Claim; the shared parts were built with the first two screens, so it is too high for small windows.
- **Not in it:** the comparison of a screen with its operation (done for most, section 11), the specification and the service, the about 50 reports, the trial with the service and the faults that it finds, and the approval of pictures.
- **[Select Patient](../port-notes/READS-S1.md#f-the-measure) since:** 0.7 hours of work and 3.9 hours of waiting for 18 runs of builds and tests, for 4 reading methods. A window in which somebody types, turns pages and chooses costs as much as a module, whatever it
  reads, so the figure by screens is the better one, and the estimate stands at its upper end.
- **[The Images module](../port-notes/READS-IMAGES.md#16-the-measure) since,** with the windows that show or choose its images: about 1.5 hours of work and 16 hours of waiting, for 55 runs of builds and tests (those for the long paths of the image folder among them). As one group with shared runs it took less work for each window than Select Patient; the waiting did not shrink, since every run waited for the machine.
- **When it is corrected:** after the first screens of RD-4, with the same figures written down, and after the first trial of these screens, which says how many rounds it takes until there is no difference.
