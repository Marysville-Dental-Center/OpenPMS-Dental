# SPEED: fewer waits for the database, no repeated work, X-rays in the background

Design: [speed.md](../specs/speed.md). The owner chose all three steps on 2026-12-26
([owner-questions.md](../decisions/owner-questions.md#the-settings-new-places-speed-delete-eob-and-the-lists-labels-2026-12-26)).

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
