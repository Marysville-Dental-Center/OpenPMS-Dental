# Port note: API-TRIAL, the program's own way against the OpenPMS API

Design: [api-trial.md](../specs/api-trial.md), the last check of the [migration plan](../specs/api-migration.md#8-checks). A feature of the fork's own (no Open Dental code). The harness needs nothing of the program changed; the bugs it found in the program are put right (below).
How to run it and add an action: [tests/ApiTrialTests](../../tests/ApiTrialTests/README.md).

**The direct side is only for the comparison.** At a practice the program saves and reads through the OpenPMS API. The way straight into the database, which the trial calls the direct side, is what the API is measured against; no practice has a
switch for it.

## What was built

| Part | Where (`tests/ApiTrialTests/`) |
|---|---|
| The comparison: new rows paired, columns, signals, the Audit Trail and its order, HL7, what staff saw | `Compare/Comparer.cs`, `KeyPairs.cs`, `TableRows.cs`, `Difference.cs` |
| The files of the two image folders, through the rows that name them | `Compare/FileComparer.cs`, `FileHints.cs`, `DicomBytes.cs`, `PdfText.cs` (a PDF by its pages and their text, with PDFium), `Trial/FileWatcher.cs` |
| Signatures, opened with the program's own check and compared by who signed and when | `Compare/Signatures.cs` |
| What a column holds: the time of the write, a random value, another table's key | `Compare/ColumnRules.cs`, `Columns.tsv` |
| Allowed differences, held against the parity tables; known faults of a build of the service | `Compare/AllowedList.cs`, `ParityTable.cs`, `KnownFaults.cs`, `Allowed/`, `KnownFaults/` |
| A run of an area, one process for each side, its windows | `Trial/TrialRun.cs`, `SideHost.cs`, `SideProcess.cs`, `WindowThread.cs` |
| What changed in a database; two scratch databases from one start | `Trial/DatabaseWatcher.cs`, `ScratchPair.cs`, `KeyNumbers.cs` (B's new rows get numbers far from A's) |
| What is refused; each answer's mark, each save sent again: with the same key, with the old ETag, by a user without the permission | `Trial/TrialServer.cs` (`TrialGuard`), `RequestRecorder.cs` |
| The service's kit: its settings file, its reset, the connection with the kit's certificate, the areas that are on together | `Trial/TrialSettings.cs`, `KitPair.cs`, `RoutedConnection.cs`, `Actions/ActionLists.cs`; `RoutedTests.cs` runs the areas |
| The other runs through the API: every operation tried without its right; every save with an ETag sent several times at once | `Trial/RefusalRun.cs`, `TogetherRun.cs` |
| No file of the program assigns `ApiRouting.FuncIsRoutedOverride` | `tests/ProjectFileTests/RoutingOverrideTests.cs` |

**Actions.** Every area of the [migration plan](../specs/api-migration.md) that the service serves has its actions, with the checks of Database Maintenance that belong to it: some 2,300 for one user, and an action on the old rows of a table runs
once for each kind of them. Most areas have a few pairs of two people at once as well.

**Operations that no action reaches**, each with its reason:

| Reason | Operations |
|---|---|
| They need a card processor | `startCardTransaction`, `sendCardTransaction`, `recordCardTransactionResult`, `settleCardTransaction`, `getCardTransaction`, `openCareCreditPage` |
| Tests with a stand-in only: nothing goes out | `sendClaims`, `resendClaim`, `retryClaim`, `requestEligibility` |
| Only the API side has their window | `listCardTransactions`, `listLedgerSaves`, `settleLedgerSave` |
| A window calls them; not run (printing, sending, stopping a run in time) | `sendStatements`, `getStatementRunFile`, `cancelWorkflowRun` |
| Their record exists only after something was really sent | `listStatementMailings`, `getStatementMailing`, `getStatementMailingDocument`, `markStatementMailingPrinted` |
| Nothing to compare with: kept or drawn by the API alone | `setEbillCredentials`, `listEbills`, `getStatementPdf` |
| The code was read on both sides instead (the import of procedure codes, Canadian lab fees) | `applyProcedureCodeImport`, `attachProcedureLab`, `detachProcedureLab` |
| The program saves the same by another operation | `generateAllowedFeeScheds`, `updatePatientCommOptOuts`, `createOrthoHardware`, `createReqStudent`, `updateDiseaseDef`, `deleteDiseaseDef`, `getDiseaseDef`, and the single create, read, change and delete of `MaintField`, `MaintStep` and `getMaintRecordValue` |
| Nothing in the program calls them | `getAllApptFieldDefs`, `replaceApptFieldDefs`, `markStatementMailingMailed`, `cancelStatementMailing` |

**Not yet:** the run in another time zone, the run with an HL7 interface, and steps 2 and 3 of the design.

## The runs through the API

Each area runs as the front desk (the administrator for setup), and once more as the user without permissions. Where a limit of days or a clinic decides something, the users with those limits do the whole area too. What the program
does not let a user begin is sent to the service all the same and must be refused there.

- An action takes 2 to 3 seconds with everything that is checked after it, and about 2 seconds more after a difference. An area takes the minutes in the table above, and less for a user who may do little.
- Every difference is a fault of the service, a fault of the program, or a fault of the harness, and each was looked up in the code of the side it belongs to before it got a verdict. Known faults of a build of the service are in
  `tests/ApiTrialTests/KnownFaults/`; allowed differences are in `tests/ApiTrialTests/Allowed/`, each with its row in the parity table of [MA-ROUTE-PROC](MA-ROUTE-PROC.md), [MA-ROUTE-PAT](MA-ROUTE-PAT.md), [MA-ROUTE-APPT](MA-ROUTE-APPT.md) or [MA-ROUTE-ACCT](MA-ROUTE-ACCT.md).
- What only the service writes in every build (recalls, the balances after a completed procedure) is compared by its value: the direct side has the rules the program had before (`Actions/ServedBefore.cs`).

**The whole runs**, on 2026-12-27, against the service's build 080576b7; those of the front desk marked with * against 346e0bc2, the build after it. Each cell: the runs of an action that changed something on both sides / on one side only, as
allowed / nothing, with a reason / that were skipped, with a reason. Times are compared with 5 seconds of tolerance each way.

| Area | Front desk | Without permissions | With one clinic | With a limit of days | Quiet |
|---|---|---|---|---|---|
| Accounting | 33/3/5/1 | 0/0/39/0 | 2/0/37/0 | 2/0/37/0 | yes |
| Appointments | 81/0/0/0 | 0/0/81/0 | 48/0/33/0 | 48/0/33/0 | yes |
| Claims | 265/0/24/0 | 0/0/217/0 | 171/0/46/0 | 169/0/47/0 | not yet |
| Clinical * | 365/13/29/0 | 0/0/349/3 | 209/8/132/3 | 199/8/142/3 | not yet |
| Opt-outs of messages | 6/0/0/1 | 0/0/6/1 | 6/0/0/1 | 6/0/0/1 | yes |
| Images | 289/18/38/3 | 25/1/284/0 | 231/12/67/0 | 222/13/75/0 | not yet |
| Insurance setup | 312/2/37/0 | 5/0/251/0 | 130/0/126/0 | 130/0/126/0 | yes |
| Ledger | 205/2/13/13 | 0/0/148/0 | 116/1/31/0 | 112/1/35/0 | yes |
| Maintenance of equipment | 21/0/4/0 | 0/0/22/1 | 0/0/22/1 | 0/0/22/1 | yes |
| Merging patients * | 169/4/4/7 | 0/0/28/0 | 0/0/28/0 | 0/0/28/0 | yes |
| Patients * | 164/2/1/0 | 9/0/80/0 | 65/0/24/0 | 65/0/24/0 | yes |
| Preferences | 63/1/4/0 | 0/0/69/0 | 10/0/58/0 | 10/0/58/0 | yes |
| Procedures | 196/0/63/8 | 0/0/103/0 | 74/0/29/0 | 69/0/34/0 | yes |
| Recalls | 74/0/16/2 | 0/0/41/0 | 31/0/10/0 | 31/0/10/0 | yes |
| Security | 126/4/7/0 | 8/0/98/0 | 10/0/96/0 | 10/0/96/0 | yes |
| Setup's lists | 235/1/22/0 | 29/0/178/0 | 53/0/154/0 | 53/0/154/0 | not yet |
| Statements * | 57/0/0/0 | 0/0/46/0 | 39/0/7/0 | 39/0/7/0 | yes |
| Supplies | 59/0/8/0 | 34/0/17/0 | 39/0/12/0 | 39/0/12/0 | yes |
| Tasks and commlog | 222/7/11/4 | 68/4/69/0 | 108/6/27/0 | 106/6/29/0 | yes |
| Time clock | 64/0/9/0 | 7/0/47/0 | 7/0/47/0 | 7/0/47/0 | yes |
| Treatment plans | 98/4/15/3 | 1/0/86/0 | 70/4/13/0 | 61/4/22/0 | yes |

Quiet means: as the front desk and as the user without permissions, no difference is left that nothing explains, and no problem. In Claims, one run more (limit of days) changed nothing without a reason; in Images, 33 more of the front desk did
nothing by a mistake of the harness.

The whole runs were not all quiet at once. What became of the rest:

- One fault of the service was in four areas: patients were put into the export queue where the program does not do it (row 66 of [MA-ROUTE-LEDGER](MA-ROUTE-LEDGER.md)). 346e0bc2 has it corrected; the actions were run again there, and none is left.
- Mistakes of the harness, and other timings of two people at once: corrected, or a row was added, and run again as the front desk. The 33 runs of Images and 4 others: 48 on both sides, 2 with a reason, 1 skipped, with the old rows that go with them.
- **Expected quiet, not seen yet:** four causes were run again as the front desk, but not as each user who had them: the decimals of the time cards (Preferences), a group of the graphic reports and the token of QuickBooks Online (Setup's lists), and three
  problems of Statements (one clinic, limit of days).
- **Rows that no run has confirmed yet:** two people send the same claim, in its last timing (row 16 of [MA-ROUTE-CLAIMS](MA-ROUTE-CLAIMS.md)); one receives a claim while the other deletes it; two people change one contact; and the check
  `EduResourceInvalidDiseaseDefNum` (row 18 of [MA-ROUTE-CHART](MA-ROUTE-CHART.md)). Three pairs of Images have their rows, but no run has seen them: a mount described while another splits it, a picture
  taken out of its slot while another turns it, and two who save one eForm.
- **One fault is open** in 346e0bc2: two saves of one record at the same moment (below).

**Saves at once** ([api-trial.md](../specs/api-trial.md), 4.12), all areas as the front desk against 346e0bc2. Each save that names an ETag went out four times at the same moment.

- 59 operations took more than one. 26 of them change a record, so that a person's change can be lost; 29 delete, and say of a second deletion that it was done; 4 do it on purpose (a save that is already stored, or a new record for each request).
- The copies say the same, so the run shows that a second save is let in. That a field is really lost was seen for a claim only, by two people who each change another field (row 20 of [MA-ROUTE-CLAIMS](MA-ROUTE-CLAIMS.md)).
- Every other operation took one. The timing decides that, so it proves nothing.
- Giving up a new claim failed inside the service in one round for two of four at once, and not in the next. The cause is not known.

**E-mail** ([api-trial.md](../specs/api-trial.md), 4.13), with the stand-in for the mail server, against 5b0aa0ed: what differs is in [MA-ROUTE-EMAIL](MA-ROUTE-EMAIL.md).

- **To repeat** when the message's window can change a message that failed: "After a refusal the changed message is saved", and Send of a message in doubt, which that window then asks about.

**Ready:** seven pairs of two people, a person's save against work that is not a person's save of the same window: an estimate that is overridden while a change of the plan makes the estimates again; a claim's note while its payment is entered
from an ERA, and between what Edit Claim read and the payment it sends; Database Maintenance's fix of a claim's write-off, and of a patient's missing provider; and a merge of patients, while the patient or their claim is saved.

What the harness itself learnt from them:

- Since 0647a301 the service answers the clinic of an old row that has -1 as none. The program took that for a change of another computer and did not save the row: put right in the program (`ApiRowValues.IsAsStored`, `TimeClockTests`).
- Two new rows that say the same are paired by their key first, if both sides have it: such a key was given to the row (the plan that Database Maintenance makes again under the number an old row names), not counted.
- A column of a table class that was taken out as a comment leaves its description behind; it is not read as that of the next column.
- The window the user would have pressed cannot be left out: a class method called alone lacks the signals, the log lines and the balances that the window adds. `SideHost` therefore tells the other computers as the main window does.
- A right that looks at the date of a row is checked by the service after the ETag, so a request sent again by another user needs the ETag of now to be refused for the right reason.
- Two rows that only one side adds, each of them allowed, are not each other's partners: at the end of an area they are left out of the comparison.
- A service that makes a signature and checks it with one and the same function finds every signature right. Only the program's own check of the stored row showed that no signature of a note was (row 59 of
  [MA-ROUTE-PROC](MA-ROUTE-PROC.md)); its fixed values are in `tests/OpenPmsApiTests/SignatureValues/signatures.json` now.
- A list read without an order comes back in the order of its place in the file: `Procedures.GetProcsForSingle` now reads by number.
- A list that is deleted and written again (the operatories of a schedule, the parts of an appointment view) has new rows with the old content, and rows paired by their number alone hid what the service changed in them: such rows are paired by their
  content and their place in the list.
- A row of `language` is added the first time a text is shown, on whichever side shows it first. The comparison leaves that one table out by name (`Comparer.DictAddedAloneLeftOut`).
- A window whose loading broke off can still be saved, and writes half of a row: it is put away without a save, and the action is a problem.
- The program reads the image folder itself in every build, and makes the patient's folder while it does. What it may not do in a routed area is write a file without a save: the harness reports that.

## What a run costs

Measured on 2026-12-25, direct against direct, while other work ran on the same computer:

| What | Time |
|---|---|
| Both databases made from the start, once for a run | 12 s |
| Two processes, connected | 0.4 s |
| 470 tables read once, on both sides | 0.3 to 0.5 s |
| Both databases put back after a difference: the changed tables, new processes | about 1 s |
| One action: arranged, done on both sides, the changed tables found (`CHECKSUM TABLE` over all) and compared | 0.5 to 2 s, 1 s on the average. About half a second of it was a wait. **Since then an action waits until a second after its rows were arranged** (a time that only one side writes would be missed otherwise), so it takes about a second more, against the service too: not measured yet |

So 168 actions (72 of patients, 88 of procedures, 8 of appointments, most of them on old rows) took three minutes, and a thousand would have taken about 20 minutes; with the longer wait, some 35. Neither the processes nor the checksums set the limit.

## Found on the way

- An `information_schema` query that joins two of its tables, or names the database as `DATABASE()`, makes MariaDB open the tables of every database of the server: 10 to 20 seconds. The harness asks one table and
  names the database.
- What is added and deleted in one action leaves nothing to compare: one save for each action.
- **Edit Procedure did not open** on an old procedure of the clinic -1, and broke at a tooth range that is no list of the teeth 1 to 32 ("1-4", "33"): put right in the program (`OldProcedureRowsDbTests` in `BPROCTests`), and with it every other window that shows a stored row's clinic
  (`ComboBoxClinicPicker.SelectClinicOfRow` and `GetClinicNumToStore`; `ClinicOfOldRowTests` in `BPAYTests`) and the teeth of a range in X12 claims (`Tooth.GetTeethOfRange`, the one place with the rule; `X12ToothRangeTests` in `GoldenOutputTests`). The 1500 claim
  form broke in the same way at a range of primary teeth ("A-D") and, in an international numbering, at one of the upper right teeth ("18-16"); put right as well (`CodeRangeAndToothTests`).
- **Open:** ask DentalXChange how several surfaces of one tooth are given in its claim check (XConnect). Until then a filling with several surfaces goes there with its tooth and without a surface (`XConnectTooth.FromProc`).
- A procedure whose patient is gone is left out of the trial: Edit Procedure ends in an error as it opens (`ProcEdit.GetLoadData` reads the patient), and no list shows such a procedure.
- **Another provider for a planned appointment** on the pinboard did not reach its procedures, and the length was that of no procedure: put right (`BugsWiringTests` in `M2APPTTests`).
- An exception that both sides run into looks as if they were the same. An action that breaks on the direct side fails.

## Tests

`ApiTrialTests`: `ComparerTests`, `FileComparerTests` and `SignaturesTests` (each rule of the comparison, without a database), `WindowThreadTests` (how the windows are worked in), `MadeUpDifferencesTests` (19 faults and a control on two small databases, each fault found as what it is), `GuardTests` (what is refused; a stand-in for the service's
answers), `ListTests`, and `HarnessTests` (the harness's own nine actions, windows, a picture and two at once among them, and with `OPMS_API_TRIAL_DIRECT` the areas'). `ProjectFileTests`: `RoutingOverrideTests`.
