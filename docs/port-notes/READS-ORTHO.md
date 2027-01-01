# READS-ORTHO: the Ortho Chart, Edit Ortho Case, hardware and automatic ortho claims, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What the orthodontic windows read today, what one answer of the service has to bring in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
Built, in version 1.0: the list of automatic ortho claims, Edit Ortho Case ([Part 8](#part-8-built)) the Ortho Chart ([Part 9](#part-9-the-ortho-chart-the-design)), the columns of the Ortho Chart and the ortho setup of a coverage.

**Compared:** the program at `a83bae2b3` with OpenPMS-Dental-API's specification at `0549752` (2026-12-28). By reading only: nothing was run or measured, and the service's code was not read.

FOC is `Forms/FormOrthoChart.cs`, FOE `Forms/FormOrthoCase.cs`, FOA `Forms/FormOrthoAutoClaims.cs`, PP `Data Interface/PatPlans.cs`.

**Verdicts:** *BUG* the program is wrong today; *OWNER* somebody has to choose; *CLOSE (API)* the service adds something; *CLOSE (program)* the program adapts.

**In short.** The saves of these windows are the API's already. For reading, **two answers are missing: one for the Ortho Chart and one for Edit Ortho Case.** The list of automatic ortho claims has its answer (`listOrthoAutoClaims`), the hardware comes with the Chart, the ortho cases with the Account, and the setup lists are in memory.
One fault was found (OB1): the list of automatic claims can name the provider and the clinic of another procedure than the banding.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (`51be027`, 2026-12-29); where the two differ, this section holds.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| O1 | `getOrthoChartWindow`, `GET /patients/{PatNum}/OrthoChart`, permission `ChartModule`: `Patient`, `Lock`, `Rows`, `PatFields`; with `Parts=Ortho` `DateFirstProc`, `MonthsTotal`, `MonthsInTreatment` | sends `Parts` as `OrthoCaseInfoInOrthoChart` is. It takes no lock and makes no row for today |
| O2 | `setOrthoChartLock`, `startOrthoChartDay` and `saveOrthoChart` name it; `saveOrthoChart` still names `getChartModule` too | taking the lock brings the chart |
| O3 | `patientnote.updated` with the patient, whenever the holder changes, also when a save frees the chart. Taking what one has already sends nothing. A patient merged, archived or deleted comes with `patient.*` and `patientlink.*` | asks every 4 seconds only while the stream is down |
| O4 | `getOrthoCaseEdit`, `GET /orthocases/{OrthoCaseNum}/Edit`, permission `AccountModule`: the case, `RowETag`, `Schedule`, `Procedures` (banding, visits and debond in one list, with `ProcLinkType`), `PayPlanNum`, `PayPlan`, `HasSecondaryInsurance` | `RowETag` goes with `saveOrthoCase` and `deleteOrthoCase`. A new case reads nothing: the window is opened from the Account only, whose `Insurance` says whether there is a second coverage |

# Part 1. The Ortho Chart

## 1. What it reads today

| When | What | Place |
|---|---|---|
| Before it opens | the patient's note, for the placement date and the months of treatment | FOC constructor |
| Opening | who holds the chart; then the lock is taken, if nobody does | FOC `FillLockedInitial` |
| | all rows of the patient, and the cells of all rows in a second question | `OrthoChartRows.GetAllForPatient` |
| | today's row is made when there is none with a value in the columns shown (`startOrthoChartDay`), and all rows are read again | FOC `FormOrthoChart_Load` |
| | the patient's fields; the definitions of the fields are read anew each time | FOC `FillGridPat` |
| | with the preference `OrthoCaseInfoInOrthoChart`: every completed procedure of the patient, to find the first banding | `Procedures.GetFirstOrthoProcDate` |
| Every 4 seconds | who holds the chart, and the patient's status (merged, archived or deleted meanwhile) | FOC timer |
| Somebody else took or freed the chart | all rows again | FOC `ApplyLock` |
| Take Control | a wait of 5.5 seconds, for the other computer to save, then all rows | FOC, Take Control |
| Audit | the lines of the chart: `getRecordAuditTrail`, routed already | FOC `AuditTrails.GetRecord` |

Opening costs 6 to 9 questions. An open chart asks 2 more every 4 seconds, on each computer that has one open, also when nobody touches it.

The tabs, their columns, the definitions of the display fields and the prescriptions are lists in memory (`OrthoChartTabs`, `OrthoChartTabLinks`, `OrthoRxs`, `OrthoHardwareSpecs`).

## 2. One answer: `getOrthoChartWindow`

`GET /orthocharts/Window` with `PatNum`, permission `ChartModule`, with `ETag`, `AsOf`, `x-changed-by` and `Covers` as the other screens of one patient. The name is only a proposal; `getOrthoChart` is taken by one cell.

| Part | Content | For |
|---|---|---|
| `Rows` | every row with its cells, by `DateTimeService`, then `OrthoChartRowNum`; the cells by `OrthoChartNum`. The shape that `saveOrthoChart` and `startOrthoChartDay` answer already | the grid; the signatures are checked in the program, over the cells as they are stored |
| `Lock` | `Holder` and `UserNum`, as `getOrthoChartLock` | "Locked by" |
| `Patient` | status, primary provider, and the name that the signature's text has | whether the patient is gone; the provider of a new row |
| `PatFields` | the patient's fields | the grid of fields |
| `Ortho` | `DateFirstProc`, `MonthsTotal`, `MonthsInTreatment`, worked out by the function of `getAccountModule`'s `Ortho` | the grid that the Account shows as well. Left out unless `Parts` names it, as the preference decides |

**The rows' order is written down** because today it is by date alone: two rows of one moment stand in the database's order (OB2).

**What makes it old:** `orthochartrow.*`, `orthochart.*`, `patientnote.updated`, `patfield.*`, `procedure.*` with `Ortho`, `patient.updated`, `patient.deleted`, each for the patient; `patfielddef.*` and `displayfield.*` for all.

**What is being typed stays.** The user who holds the chart types into the grid, so events don't fill it again (api-reads 4.1, rule 4). The answer is drawn for those who only look on, and when the chart changes hands.

**Opening reads and writes.** The window takes the lock and makes today's row. In the order of today that would be three calls: lock, chart, day. So `setOrthoChartLock` and `startOrthoChartDay` may name the screen (`Openpms-Screen`): taking the lock then brings the chart, and the day is a second call only when there is no row for it yet. A user who may only read makes one call, the GET.

## 3. The lock without asking every 4 seconds

`patientnote.updated` exists. If taking and freeing the chart sends it, an open chart learns of it from the stream within a second, and nothing has to be asked while nothing happens. The same stream says that the patient was merged, archived or deleted. The specification doesn't say whether `setOrthoChartLock` sends an event (O3).

**Without the stream** (cut for 15 seconds, api-reads 4.4) the window asks `getOrthoChartLock` every 4 seconds as now. Somebody else may have taken the chart, and two people must not both believe that they hold it. The service refuses the save of the one who doesn't (409 `not_locked_by_you`), so nothing is overwritten.

**Take Control** waits 5.5 seconds because the other computer notices within 4. With the event the wait ends when the other one has saved: `orthochartrow.*` or the freed lock, and after 5.5 seconds in any case.

# Part 2. Edit Ortho Case

## 4. What it reads today

Opened from the Account, for a new case or for one of the list. The case itself comes with the Account.

| What | How |
|---|---|
| Whether there is a second insurance | all coverages of the patient |
| The schedule | the link to it, then the schedule |
| Banding, debond, visits | a link each for banding and debond, then its procedure; the links of the visits, then their procedures |
| The payment plan | its link, then the plan; again after each visit to the plan's window |
| Before Delete and Close | all links once more |

That is up to 10 questions for one case, one after the other.

## 5. One answer: `getOrthoCaseEdit`

`GET /orthocases/{OrthoCaseNum}/Edit`, permission `AccountModule`, from where the window is opened.

| Part | Content |
|---|---|
| `Case` | as `getOrthoCase`, with the `ETag` that `saveOrthoCase` takes |
| `Schedule` | as `getOrthoSchedule` |
| `Banding`, `Debond` | number, code, date, status and fee of the procedure; null without one, or when it is gone |
| `Visits` | the same for each, by date and number |
| `PayPlan` | number, whether it is closed; null without one, or when it is gone |
| `HasSecondaryInsurance` | the patient has more than one coverage |

A new case needs only the last line. The Account's answer has the patient's coverages (`Insurance`), so nothing has to be asked for it.

**What makes it old:** `orthocase.*`, `orthoproclink.*`, `orthoplanlink.*`, `orthoschedule.updated`, `procedure.*`, `payplan.*`, `patplan.*`, for the patient. The window has fields that are typed into, so a change elsewhere is only told. What the save does about it is [below](#two-people-in-one-ortho-case).

`saveOrthoCase`, `activateOrthoCase` and `deleteOrthoCase` name the Account. The window closes after each, so they need not name this answer. After the payment plan's window it is asked for once more.

# Part 3. Automatic ortho claims: `listOrthoAutoClaims`

Every column of FOA has its field, and so has what a claim is made from. Differences:

| | Today | With the answer |
|---|---|---|
| Clinics | all clinics are read, and the window leaves out those that aren't chosen | `ClinicNums`; the clinics that the user may use |
| Provider and clinic of the banding | of any completed banding procedure (OB1) | of the first banding |
| `#Sent` without a claim | empty | 0. The program shows it empty, as today |
| Whether the claim was made meanwhile | a question for each row before it is made | the row alone (`PatPlanNums`): `HasClaim`, and `ProcNum` of a try that was not finished |
| Order | last name, first name, number; two coverages of one patient by chance | then `Ordinal` |

"MonthsRem" and the wording stay the program's. **Making the claims** goes through the API already; the plans, coverages and benefits that FOA reads for it before are not needed for the list, and are compared with the making of claims.

# Part 4. The rest

| Window | What it needs |
|---|---|
| Add Hardware, Hardware Specs, Ortho Rx (select, setup, edit), Ortho Chart Setup | lists in memory. The patient's hardware is in `getChartModule` |
| Treatment Plan, printed charts | the patient's hardware, for the tooth chart: with the Treatment Plan's answer ([READS-TP](READS-TP.md)) |
| Display Fields for the Ortho Chart | whether a field is in use (`OrthoCharts.IsInUse`), before it is deleted or renamed: `listOrthoCharts` with `FieldName` and `Limit=1` |
| Ortho setup of a coverage (`FormOrthoPat`) | the coverage, the patient's name, and whether a banding is completed. `getAccountModule`'s `Ortho.DateFirstProc` says the last |
| Which procedures are linked to an ortho case (Edit Appointment, Multiple Adjustments, Treatment Plan) | belongs to the answers of those windows |

# Part 5. For the service

| | What | Verdict |
|---|---|---|
| O1 | **`getOrthoChartWindow`** by section 2 | CLOSE (API) |
| O2 | **`setOrthoChartLock` and `startOrthoChartDay` name it,** and `saveOrthoChart` too, beside `getChartModule` | CLOSE (API) |
| O3 | **Taking and freeing the chart sends an event** (`patientnote.updated`), and the specification says so | CLOSE (API) |
| O4 | **`getOrthoCaseEdit`** by section 5 | CLOSE (API) |
| O5 | The grid of the treatment's months in the Ortho Chart needs the chart's permission only; the Account's answer needs `AccountModule` | in O1 |

# Part 6. The program's own faults

| | Fault | Place |
|---|---|---|
| OB1 | The list of automatic ortho claims takes the date of the first banding, but the provider and the clinic of any completed banding procedure: the question groups by patient without saying which row's provider is meant. After a second banding by another provider or in another clinic, the claim can be made for the wrong one, and the row can be missing with a clinic chosen. **Fixed:** all three of the first completed one, by date and `ProcNum` | PP `GetOutstandingOrtho`, the part `banding` |
| OB2 | Two rows of the Ortho Chart with the same date and time change places. **Fixed:** then by `OrthoChartRowNum` | FOC, `OrderBy(x => x.DateTimeService)` |
| OB3 | Edit Ortho Case lists the completed visits as the database gives them, so one that was entered late stands before earlier ones. **Fixed:** by the day, then by `ProcNum`, both ways to read | FOE `FormOrthoCase_Load` |

OB1 and OB2 are fixed in the reads from the database: `OrthoAutoClaimListDbTests`. OB3: `OrthoCaseWindowTests`.

**A case whose schedule row is gone** (old data): through the API Edit Ortho Case opens with empty amounts, and Save makes a new schedule with what was typed. From the database the window can't be opened for such a case; that is left as it is, since this way of reading ends with the release that routes the area.

# Part 7. Not read

How the claims are made from the list; the medical and vaccine windows ([api-reads, section 11](../specs/api-reads.md#11-order-and-packages)); the printed Ortho Chart and its sheets; `orthochartlog`, which is a log for the program's makers. No size is written here before a measure: a chart of several years with 20 columns is the one to measure.

# Part 8. Built

| Window | Operations | Calls | Area |
|---|---|---|---|
| Automatic ortho claims (`FormOrthoAutoClaims`) | `listOrthoAutoClaims` | 1 for each choice of clinics, more only for more than one page. Generate Claims: 1 for all rows chosen, 1 for each procedure that an earlier try left, and the list once afterwards | Claims |
| Edit Ortho Case (`FormOrthoCase`), stored | `getOrthoCaseEdit` | 1, and 1 just before Save and Close ([why](#two-people-in-one-ortho-case)). Delete reads nothing before: `RowETag` goes with it | Procedures |
| Edit Ortho Case, new | none | 0: the Account says whether there is a second coverage | |
| Ortho Chart (`FormOrthoChart`) | `getOrthoChartWindow` | 1 to 3 at the opening ([Part 9](#part-9-the-ortho-chart-the-design)); 1 for each change made elsewhere; Take Control 1 for the lock before, and 1 after the wait | Clinical |
| Display Fields for the Ortho Chart (`FormDisplayFieldsOrthoChart`) | `listRecordUses` | 1 for each column that is taken off and stands on no other tab; without an answer it stays | Clinical |
| Ortho setup of a coverage (`FormOrthoPat`) | `getPatient`, `listProcedures` | the patient only when Edit Insurance Plan opens it; the procedures (1, more for more than one page) only when a day for the next claim is saved | InsuranceSetup |
| Payment plan of Edit Ortho Case | `getPayPlan` | 1 when its button is pressed for a plan that is linked, and 1 after the plan's window | |

### Two people in one ortho case

`saveOrthoCase` takes the case with its whole schedule, and the version of the case's row doesn't change with the schedule, the banding procedure or the payment plan. So a save put back amounts that a colleague had changed meanwhile. The database's way wrote only what this user had changed.

Edit Ortho Case reads the case once more just before Save and Close (`OrthoCaseSaver`, `OrthoCaseTerms.Merge`) and compares it with what it opened with:

- **What this user did not touch** goes as it is stored now. "Touched" is what differs from the boxes as they were filled at the opening.
- **The same field changed by both** to different values is refused with a message that names it; nothing is sent, and the window stays open. Transfer, banding procedure and banding date count as one.
- **A save without an answer** goes first when Save is pressed again, word for word and with its key, as long as the case is stored as it was before that save or as that save leaves it. So the window's own work is not taken for somebody else's. What was typed since is saved after it, compared with what the first one left.
- **When somebody else changed the case after a save without an answer**, that save doesn't go again: it may never have been done, and would put their amounts back. The new one is compared field by field: what is stored as the first one sent it is this window's own, unless it was sent only because somebody else had changed it.
- **Amounts of both that no longer add up** to the fee are refused too, and so is a case that was closed meanwhile, or that got another payment plan.

A change of the schedule alone between this reading and the save (a moment) is not noticed: the version of the row does not have it.

**A mistyped box** is refused before anything is read or sent, with a message that names it (`FormOrthoCase.IsBoxMistyped`). What was typed stays there: it used to become 0.00 on leaving the box, and counted as 0 for the patient's portion and the visits. A linked box that was emptied because of it, or because of an amount that is too high, stays empty when it is left, so that nothing is worked out from a 0 there.

**In the code:** `Api/Claims/OrthoAutoClaimReads.cs`, `Api/Procedures/OrthoCaseReads.cs`, `Api/Procedures/OrthoCaseMerge.cs`, `Api/Clinical/OrthoChartReads.cs`, and the windows' `.Reads.cs` files. The windows fill themselves by the same code both ways.

**What is different from the database**

| | With the API |
|---|---|
| The list while somebody works in it | is not drawn anew by itself; its title says that something changed. After Generate Claims it is read once, and the rows that are left stay chosen |
| A row that is not due any more when its claim is to be made (another computer made it, or the coverage was changed) | no claim is made, and the patient is named with "This claim is not due any more." From the database such a claim counts as made when it is there |
| A case that was deleted meanwhile | is said, and the window closes |
| Without an answer about the payment plan | nothing is done. It is not taken for a plan that was deleted, which would make a new one |

**Not read through the API yet:** what a claim is made from (plans, coverages, benefits, the patient), and the banding procedures to choose from (`FormProcBandingSelect`).

**Tests:** `OrthoSetupWindowTests` for the last two windows. `OrthoAutoClaimWindowTests`, `OrthoCaseWindowTests` and `OrthoChartWindowTests` open each window with a scratch database and a stand-in of the API over the same rows, compare all texts, rows and buttons both ways, and count the calls. `OrthoCaseMergeTests`: two people in one case, without a window.

# Part 9. The Ortho Chart: the design

Built (`FormOrthoChart.Reads.cs`), switched off. The window (`FormOrthoChart`) follows its answer as the other screens of one patient do (`ApiScreen`, [api-reads, 4.1](../specs/api-reads.md)). From the database it stays as it is.

**Opening**

| Who | Calls |
|---|---|
| May only read, or somebody else holds the chart | 1: `getOrthoChartWindow`, with `Parts=Ortho` when the preference `OrthoCaseInfoInOrthoChart` is on |
| May write, and nobody holds it | 2: the same, then `setOrthoChartLock`, whose answer brings the chart |
| The same, without a row for today in the columns shown | 3: then `startOrthoChartDay`, whose answer brings the chart with it |

The lock can't come first: the last one who asks for it wins, so the chart would be taken from whoever holds it.

**Who is drawn anew**

| | The rows | The patient's fields and the treatment's months |
|---|---|---|
| Who only looks on | with every answer, at the same place and tab | with every answer |
| Who holds the chart | only as long as nothing was typed, signed, added or deleted since it was read; that is also how the answers of the lock and of the day arrive | with every answer |

What the holder has typed is saved against the rows that it was typed over (`_listOrthoChartRowsLoaded`), which change only together with the rows shown. The service writes the changed cells alone, so an answer that isn't drawn loses nothing.

**The lock** is in every answer, and `patientnote.updated` brings one within a second. It goes through `ApplyLock` as the timer's question does today: somebody took it (what was typed is saved with `TakenOver`, then the window looks on), or it was freed ("Locked by: Nobody"). The answer to a change made in this window is no change of somebody else.
The timer stays, and asks `getOrthoChartLock` only while the events don't come.

**A patient who is gone** (merged, archived or deleted): `Patient.PatStatus` and `IsMerged` of the answer, or 404, in place of the question every 4 seconds.

**Take Control** reads the lock, takes it, waits 5.5 seconds and reads the chart, as today. Ending the wait as soon as the other computer has saved is left for later: it needs a word from the service that a save with `TakenOver` was the last one.

**Without an answer** at the opening the window says so and asks on; nothing in it can be used until the first answer. Later what is shown stays.

**A correction for every screen of one patient:** the answer has no `Covers`, because it is about the patient in its path alone. `ApiScreenSession` asked for one wherever events are compared by patient, and refused the answer; the perio chart's (`getPerioChart`) would have been refused too. The question's patient stays then (`ApiCovers.IsOfPatientInPath`).

**Tested** (`OrthoChartWindowTests`): texts, rows and buttons of both tabs, both ways to read; the calls of an opening with and without taking the chart; a change while somebody looks on, and while somebody types; the chart taken by somebody else with something typed; a patient who is merged. **Not yet:** the chart freed by somebody else, Take Control, a signature that stays valid, and the question about the lock while no events come.
