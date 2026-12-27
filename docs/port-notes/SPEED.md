# SPEED: fewer waits for the database, no repeated work, X-rays in the background

Design: [speed.md](../specs/speed.md). The owner chose all three steps on 2026-12-26
([owner-questions.md](../decisions/owner-questions.md#the-settings-new-places-speed-delete-eob-and-the-lists-labels-2026-12-26)).

## Step 1, one trip per question: built

- `DataConnectionBase/SessionSql.cs` decides which commands leave nothing in their session; `PlainConnections.cs` is the second pool, without the reset, and asks a connection that
  waited a second or longer whether it is alive; `DataConnection.OpenCon` chooses for each command. Nothing else takes a plain connection.
- `RunMySqlAction` empties the pools after `SET GLOBAL`; a command that is tried once more after a broken connection drops its pool first, as the reset did.
- The Connection Lost window's event is compared with the program's own connection string. Before, it was compared with the driver's, which has lost its password by then, so a thread
  that waited never heard that another one was connected again and found out by its own try half a second later.
- Tests (`DbConnectionSecurityTests`): `SessionSqlTests` (the rule, and every place in the source whose SQL changes its session: a new one fails until it is looked at) and
  `PlainConnectionTests` (one trip, counted by the relay of `PerfTests`; what each kind of command leaves, also after an error, is never met; killed connections; `SET GLOBAL`;
  a write whose answer never came is not sent again).

## Before

`PerfTests` ([testing.md](../develop/testing.md)) with synthetic data: a practice of ordinary size, the program (Debug build) and the database on one computer, a relay
between them that counts trips. A trip is one question and its answer; the program takes a new connection from the pool for each, which costs a second trip.

| Click | Questions | Trips |
|---|---|---|
| Start of the program | 112 | 228 |
| Appointments: open the module | 18 | 36 |
| Another day | 17 | 34 |
| A week | 15 | 30 |
| Click an appointment | 5 | 10 |
| Open Edit Appointment | 39 the first time, then 34 | 78, 68 |
| Close it without saving | 19 | 38 |
| Another patient: Family | 28 to 32 | 56 to 64 |
| Another patient: Treatment Plan | 36 to 46 | 72 to 92 |
| Another patient: Chart | 48 | 96 |
| Another patient: Images | 17 | 34 |
| Another patient: Images, 42 pictures without a small picture yet | | 210 |
| Open a mount | 6 | 12 |
| Look for signals, nothing new | 3 | 6 |
| Look for signals, another computer changed an appointment | 15 | 30 |

## After step 1

The same steps with the same questions; only the trips changed.

| Click | Trips before | Trips after |
|---|---|---|
| Start of the program | 228 | 122 |
| Appointments: open the module | 36 | 19 |
| Another day | 34 | 17 |
| Click an appointment | 10 | 5 |
| Open Edit Appointment, the first time and then | 78, 68 | 39, 34 |
| Close it without saving | 38 | 19 to 20 |
| Another patient: Family | 56 to 64 | 28 to 32 |
| Another patient: Treatment Plan | 72 to 92 | 36 to 46 |
| Another patient: Chart | 96 | 48 |
| Another patient: Images | 34 | 17 |
| Images, 42 pictures without a small picture yet | 210 | 120 |
| Open a mount | 12 | 6 |
| Look for signals, nothing new | 6 | 3 |

One or two trips more than questions: a connection that waited a second or longer is asked first whether it is alive. The background tasks of a click may take a new connection,
which costs several.

How long the window stands still, in milliseconds, with time added to every trip (`MeasureLatency`). Both runs were made while the computer did other work too, so single
values are not exact; the difference in the last two columns is well above that, the first is not.

| Click | 0.3 ms added: before, after | 3 ms: before, after | 10 ms: before, after |
|---|---|---|---|
| Another day | 169, 140 | 485, 174 | 501, 312 |
| Open Edit Appointment | 219, 183 | 729, 334 | 965, 517 |
| Close it without saving | 223, 211 | 558, 220 | 661, 444 |
| Another patient: Family | 89, 48 | 307, 197 | 641, 315 |
| Another patient: Treatment Plan | 82, 59 | 304, 229 | 889, 399 |
| Another patient: Chart | 148, 116 | 423, 248 | 1198, 561 |
