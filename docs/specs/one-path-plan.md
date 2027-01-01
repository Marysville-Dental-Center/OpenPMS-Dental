# One path: every area through the OpenPMS API only (plan)

For a version after 1.0.4. The owner, 2026-12-31: "anything that had the API check should be gone now b/c everything is going via the API now". What a person
notices of such checks goes in 1.0.1 ([no-api-question.md](no-api-question.md)); this plan is for the switches in the code and the database paths behind them. Nothing
of it is built.

## 1. What has to come first

- **a. The tests.** `tests/Shared/TestAreas.cs` lets every test project run the program's old way with a database, unless a test says otherwise; 146 test files in 21
  projects connect to a database. A test that covers an old path gets the API's path, or a rig of its own, before that path goes. No test is dropped with it.
- **b. The comparison.** The trial (`tests/ApiTrialTests`) runs the old path as its other side. From then on it runs version 1.0, built once and kept, as that side.
- **c. Programs with a database and no API:** `OpenPmsDentalServer`, `tools/DevDbTool`, `tools/AdoptionValidation`. They use the same code. What they need of it
  is listed, and gets its place, before it leaves the program.
- **d. Legacy Open Dental claims** stay, with the program's own sending. Their path is cut free from the switches of Claims, Ledger and Procedures first.
- **e. A list per area of what has no counterpart.** Each old branch is compared with the API's path before it goes. One without a counterpart is named and stays until
  it has one, or until the owner decides. Replication, the reporting server and the read-only server in the program's setup, which 1.0 no longer shows, are such a case.
- **f. The server's minimum version.** The start compares this program with the published release, and nothing refuses a server that is older than the program
  needs; only each area does, for its own operations. The start gets that check first. Then the questions "does the server list this feature?" go.

## 2. How large it is

About 2,700 questions "is this area switched to the API?", counted by a text search, and 595 of a window for its own reading (`IsReadThroughApi`, 138 files).

| Area | Questions | Files |
| --- | --- | --- |
| Setup lists | 320 | 120 |
| Clinical | 377 | 83 and more |
| Ledger | 233 | 76 |
| Claims | 192 | 83 |
| Insurance setup | 189 | 87 |
| Images | 187 | 75 |
| Procedures | 181 | 69 |
| Patients | 163 | 85 |
| Tasks and Commlog | 152 | 52 |
| Appointments | 147 | 49 |
| Security | 111 | 15 and more |
| E-mail | 64 | 16 |
| Reference data | 60 | 44 |
| Supplies | 49 | 13 and more |
| Time clock | 35 | 2 and more |
| Preferences | 32 | 22 |
| Statements | 30 | 10 |
| Accounting | 30 | 4 and more |
| Treatment plans | 26 | 14 |
| Maintenance | 23 | 7 |
| Recalls | 20 | 6 |
| Opt-outs, reports, merging patients | 6 | 5 |

## 3. The order

1. Small and closed: Maintenance, Time clock, Supplies, Accounting, Recalls, Statements.
2. Setup lists, Preferences, Reference data, Security.
3. Patients, Appointments, Tasks and Commlog, Images, E-mail.
4. Insurance setup, Treatment plans, Clinical, Procedures.
5. Ledger and Claims, last.

One area at a time: its list (e), its tests (a), the comparison with version 1.0 (b), then the old path goes, and the suites that cover the area run. At the end
of each area `DatabaseWaysTests` says what is left: it reads the compiled program and lists every class that can still reach a method that asks the database
(about 600 calls when it was made; some of them can't happen, which the tool can't know, and it doesn't see calls by name). The list only gets shorter. When the last area
is through, the switches themselves go (`ApiRouting`, `IsReadThroughApi`, `StartWithoutDatabase.IsOn`).
