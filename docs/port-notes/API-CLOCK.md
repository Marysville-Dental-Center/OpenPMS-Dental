# Port note: API-CLOCK, a time is the practice's on every computer

The program and the practice's database keep a date and time as the practice's wall clock shows it, without a zone. The OpenPMS API takes and gives a moment, with an offset. The program put the offset of the
**computer's** time zone on what it sent. On a computer in another zone than the practice (a laptop from elsewhere, a zone set wrongly with the clock corrected by hand) the API then stored every such time hours off, and nobody was told.

`PracticeClock` (`OpenPmsDentalBusiness/Api`) is now the one place where a time becomes a moment and back, with the practice's own zone, which the API names when a session opens (`TimeZone` of `getCapabilities`).

## Which offset

By the zone's rule for the day of the value, not for today. The two hours of a year that are not plain, for a practice in the Pacific zone:

| On the screen | Sent | In the database |
|---|---|---|
| 2026-03-08 01:59:59, before the clocks go forward | `2026-03-08T01:59:59-08:00` | the same |
| 2026-03-08 02:30:00, an hour that no clock shows | `2026-03-08T02:30:00-08:00` | 03:30:00: .NET gives such a time the standard offset, so it is the time one hour later |
| 2026-03-08 03:00:00 | `2026-03-08T03:00:00-07:00` | the same |
| 2026-11-01 00:59:59 | `2026-11-01T00:59:59-07:00` | the same |
| 2026-11-01 01:30:00, an hour that comes twice | `2026-11-01T01:30:00-07:00`: the first of the two | the same |
| 2026-11-01 02:00:00 | `2026-11-01T02:00:00-08:00` | the same |

The API does the same with what the database holds, so a time that is compared with the stored one is the same moment in these hours too.

**A moment of the API is put on the practice's clock**, whatever offset it has: the practice's records come with the practice's offset, the API's own (a call, a delivery, a transaction) in UTC.

## When the zone is not known

- **Areas that are moving to the API:** nothing is sent. The user is told that the time zone of the practice is not known and that nothing was saved.
- **What went through the API before** (e-mail, claims, the lease of the predeterminations' catch-up) goes on with the computer's zone, as until now, and the log says so once for a session.
- The zone stays known when a session times out, since a save is made ready before the next session is open.

## The places

| Place | What the time is | Before |
|---|---|---|
| `Api/Rows/ApiRowValues` (every table saved by its rows), `AppointmentCalls.ToDateTime`, `OrthoSaves`, `CaptureSaves`, `ChartLetterSaves`, `EobSaves`, `FormSignatures`, `MountSaves`, `FeeCalls` (a fee's last change), `CreditCardSaves` (X-Charge's report), `ApiScheduledProcesses`, `ApiSetupWholeLists` (a dashboard cell's last query), `AlertSaves`, `TaskListSaves`, `Punches`, `TreatPlanSignCalls` (an electronic signature), `NewCrop` (when a prescription was written) | the practice's wall clock | the computer's offset; areas that were switched on later, with 1.0 |
| `ApiEmail`: the time of an e-mail that is made or changed; the date of Remove Old Data | the practice's wall clock | the computer's offset: **wrong in the released version** |
| `ClaimsPaymentRouted.Entry`: when each procedure of a claim was changed last, sent with an insurance payment | the practice's wall clock, compared with the database | the computer's offset: **wrong in the released version**; the payment was refused as changed by somebody else |
| `ClaimEstimatesRouted.Preview`: the times of a claim that is only estimated | the practice's wall clock | sent as UTC |
| `UnconfirmedSendsAtApi`: since when a claim batch that the program is not sure of is looked for at the API's connection | the practice's wall clock (the claim's history) | the computer's offset; not released |
| `PredetCatchUp`: until when one computer does the predeterminations' catch-up | the database server's clock, turned into a moment | by the computer's zone: two computers in different zones could both do it |
| `ClaimsSeatDate` (when the seat visit is booked), `ApiStatements`, `StatementRunText`, `OpenPmsApiClaimsToSend`, `OpenPmsApiClearinghouse`, `OpenPmsApiInterventions`, `LegacySendRecovery`, `PayerHistory`, `CardList` | a moment that is shown | shown in the computer's time, while the rest of the program shows the practice's |
| `CommFormat`, `WorkflowTime` | the practice's zone already | the CRM fell back to the computer's zone, because Windows has another name for the zone than the API: it is looked up now as the other windows do. In the hour that comes twice both took the second |

**What stays as it is,** because the program knows the moment itself: now, for a key or a time limit; the end of a token or a certificate; a file's time; when this computer was used last; recordings and dictations, shown in the time of the
computer they were made on.

## Tests

`PracticeClockTests` (`OpenPmsApiTests`): the table above, a computer in another zone for rows, e-mail and an insurance payment, a zone that is not known, and the zone of a session. Two of them look for places that would go around it: one in
the source, one in what was built, where a `DateTime` given for a `DateTimeOffset` becomes a moment with the computer's offset and nothing in the source shows it.

Checked on 2026-12-25: a full build; `OpenPmsApiTests` 2,916, 24 skipped of 2,940; `UiRefreshTests` 507, 98 skipped of 605; `FB2Tests` 446, 2 skipped of 448; `ODOPTSTests` 358, 6 skipped of 364;
`BCLAIMTests` 320, 1 skipped of 321; `BPAYTests` 275; `BPROCTests` 272; `ProjectFileTests` 171, 1 skipped of 172; `MiddleTierMockTests` 152; `NoHqTests` 147; `M2APPTTests` 103; `EFormTests` 77; `BAPPTTests` 61; `FeeTests` 58;
`SignatureTests` 55; `P262BillingTests` 55; `BTPTests` 51, 1 skipped of 52; `BDBMTests` 44; `GoldenOutputTests` 41; `SheetTests` 32; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.
