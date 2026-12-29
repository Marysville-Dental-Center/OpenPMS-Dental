# READS-G10: one read, both ways, compared

Piece G10 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#151-groundwork-rd-0). A read that the API can answer is run twice for the same user and the same data, by the program's own way and through the API, and the two results are compared field by field. Nothing in the program changes.

It is part of the API trial ([design](../specs/api-trial.md)) and uses the trial's comparison, users, kit settings, scratch databases and allowed lists. How to run it and how to add a read is in [the harness's README](../../tests/ApiTrialTests/README.md#reads).

**Run so far only against a stand-in,** which answers from the same scratch database. That shows that the trial finds what it must. Whether the API's answers are right shows only in a run against the service.

## How a read runs

| | |
|---|---|
| Where | in one process and on one database, B, the one that the service is on. Nothing but the way differs. Nothing has to be reset, because a read changes nothing |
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

**A known fault of one build of the service** is a row in `KnownFaults/Reads/(build).tsv`. The report names it as known, and the read still counts as different: it allows nothing. For the next build the file is copied to that build's name before the first run: a fault that is corrected turns the run red until its row is gone. `KnownFaults/Reads/stand-in.tsv` has what the specification itself lacks, which the stand-in shows too. Today that is one: it has no name for the permission `EmailMessageDelete` (10207, Email Delete),
so through `getReferenceData` nobody would have it. The lists in memory can't be routed before it is there.

**A read may write** only the lines of the Audit Trail that it names (`Writes`): opening a patient or a report leaves one line within 30 minutes. Such a read is asked twice through the API. The line is compared with the program's own; a second one within the 30 minutes, a missing one, another one, or any other row that changed is a fault. Showing a masked number or birth date leaves one line each time (`IsLineEachTime`); a second line for the same showing is a fault. Opening a patient in Family leaves one line for each opening, as the program's own way does, and none when the client marks the reading as a reread (`Openpms-Background: reread`). So its second reading is marked, and must have no line (`IsReread`); one case opens the same patient twice without the mark, and must have two.

## Times

For each read, as the administrator, the case with the most rows: 11 pairs in changing order, the first pair left out, the median and the slowest of both ways, the questions to the database, the calls to the API, and by the service's header Server-Timing its own part of the time; what is left is the network's and the program's. A call of the same way comes before each measured one, so both find the database and their lists alike. The harness's recorder, which reads every answer, takes 10 to 35 ms itself: it counts the calls and sizes in the first pair, and in the others notes only the headers.

The report also has the times with 0.3, 3 and 10 ms for each round trip. These are **worked out**, one wait for each question and each call, not measured. "Slower than the direct read" is a remark in the report and never fails a run. Each line also has the size of the answers and the service's own time (its header `Server-Timing`), and the header of its slowest call.

The lists in memory are measured empty (`IsMeasuredCold`). The program fetches them all in one call at its start, and after an event only those that the event concerns, also in one call (`ListsInMemoryTests.TheStart_IsOneCall…`, `ReferenceDataFollowerTests.AnEvent_AsksForItsListsOnly…`, `SeveralLists_AreOneCall`). Four lines are for these: the start with nothing held, the start with every version held, an event of the definitions, and one of the preferences.

**Where the time goes** is a run of its own, `-Areas Reads -Action parts`: three reads (the smallest question, a patient in Family, a day of the schedule) and the service's health, 30 times each on up to six ways: the program's read with and without the harness's recorder, the same with the answer from memory (the program's side alone), the request alone over the program's connection and over one as .NET makes it, and with curl inside the service's machine. Each way keeps one connection, and the report counts the TLS handshakes where they can be seen. Each read has a process of its own, so its first line of time is that of a program that has just started; beside it stand the service's part and the time in which .NET compiled code, on all threads together.

**Found with it:** with clinics on, a day of the schedule took 2 calls and not the 1 of its budget. `Providers.GetProvsForClinicList` read the list `ProviderClinicLinks` anew each time it was asked, as Open Dental has it. When the lists in memory come from the API it no longer does:
a change comes by its event. From the database it still does. `ThroughTheStandIn_EveryReadAndUser_NoDifference_AndTimes` holds the 1.

Looked through for the same: no other list is read anew on each read of a screen that goes through the API. These still do it, each when somebody does one certain thing: `Medications.IsInUseAsGeneric` (before a medication is deleted), `RequiredField.RefreshConditions` and
`AutoCodeEdit.GetItems` (setup), `SheetFiller.FillFieldsForStatement` (statements in Australia), `ChartModules.GetPtInfoForApi`. The others refresh only when a record is not in the list, or after they made one.

## The reads so far

| Reads | Which |
|---|---|
| The schedule ([READS-S2](READS-S2.md)) | the whole day as the module shows it, in one call; and each of the 8 methods with a line for the API |
| The lists in memory ([READS-L1](READS-L1.md)) | each of them, and all at once |
| Vaccines ([READS-G, G5](READS-G.md#g5-plain-rows-and-lists-apirows)) | a patient's vaccines, the observations of one. The program's methods have no line for the API yet, so the read itself says how the API is asked |
| Select Patient ([READS-S1](READS-S1.md)) | the list for each box that somebody can type in, each order, two pages, Get All, the user's clinics |
| The Audit Trail ([READS-AUDIT](READS-AUDIT.md)) | the window by each filter, with its own line in the log, and the audit button of each of the 7 kinds of record. Only lines up to yesterday, as the trial writes some today |
| Tasks and the inbox ([READS-TASKS](READS-TASKS.md)) | a tab or an open list with its notes, attachments and figures; Search; the tasks of an appointment; every list; the tasks that the user follows; the alerts; the unfinalized payments; a box of the e-mail inbox. A user limited to clinics sees only the tasks of these and of no clinic, as the owner decided for the API (T1); the direct answer is cut to that before it is compared |
| Account | its time only (`TimeReads.cs`): the program does not read it through the API yet, so nothing is compared |
| The Family module ([READS-S3](READS-S3.md)) | a patient as the module shows them, and showing a masked number or birth date. The pop-ups are not compared: the program reads them apart from the module's data. Nor is a patient whose subscription has no plan: the program repairs it while it reads, the API only names it |

A method that gets a line `ApiRouting.IsReadRouted` and no read here fails `tests/ProjectFileTests` (`ReadTrialTests`), which needs no database.

## Rows that are sorted alike

The program sorts some reads by columns that several rows can have in common. The database then gives those rows in any order, today as through the API. A person sees a line jump between two readings only where one screen shows such rows together:

| Screen | Sorted by | Rows alike | What it needs |
|---|---|---|---|
| **A patient's vaccines** (`FormEhrVaccines`) (also the vaccines of a CCD) | `DateTimeStart` | vaccines without a date (not administered), and two at the same time | `VaccinePatNum` as the second key, when the read is routed ([api-reads.md](../specs/api-reads.md), 3.2) |
| **Vaccine Edit,** the observations | `VaccineObsNumGroup` | those of one group | `VaccineObsNum` as the second key |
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

Run it alone with `-Areas Reads -Action stream`.

## Tests

- `ReadComparerTests`: each kind of difference by itself, the lines written, medians, and the reads' permissions against the specification. No database.
- `ReadsTests`: every read and user, direct against direct and through the stand-in, on a scratch database; then one fault of each kind in the stand-in's answers, which must be found. The same for the lists while the event stream runs.
- `ReadsRoutedTests`: the run against the service's kit. Not run without one.

## Open

- **The run against the service,** which needs a kit that serves the reads. Its result decides the measure of [15.4](../specs/api-reads.md#154-the-measure).
- The stand-in's appointments have no procedures, insurance or laboratory cases, so its run does not show their columns filled; `FB2Tests/AppointmentPeriodCompareTests` does, and the kit's data have them.

## D. Differences that stay

Found by ReadTrial, each allowed there by a line that names this section.

| What | Today | Through the API |
|---|---|---|
| An appointment whose patient is gone: how to reach them (`contactMethods`) | "None" three times | empty: nobody is there to have a wish |
| The same appointment's guarantor (`GuarNum`) | no value | 0; both open nobody |
| A clinic of -1 in an old row (`ClinicNum`), of an appointment or a patient | -1 | 0, no clinic; there is no clinic -1 |
| Select Patient, the `age` of somebody whose birth date lies in the future | staff see -2 | staff see 0; the birth date itself is the same in both |
| The practice's own "Location ID" of XDR in the list of program link settings, for a user limited to clinics | in the list | not in it: such a user neither sees nor changes the practice's (decided 2026-12-22) |
