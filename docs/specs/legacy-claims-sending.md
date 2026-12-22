# Legacy Open Dental claims: sending only (LEGACY-SEND)

Status (2026-12-22): design, not built. The owner, 2026-12-22: "no. Just lagacy sending claims stay in the program. Everything else go to API"
([decision](../decisions/owner-questions.md#legacy-open-dental-claims-is-for-sending-only-2026-12-22)). Part of [the full move](api-migration.md); it changes [claims-move-program.md](claims-move-program.md),
which describes what the released program does.

## 1. The rule

| | Setting off | Setting on |
|---|---|---|
| Sending a claim, and fetching reports and ERAs | the API | **the program, through its own connections** |
| Making, editing and deleting claims, estimates, payments, tracking, holds | the API | the API (today: the program) |
| Procedures, appointments, treatment plans, insurance setup | the API, once moved | the API, once moved |

`claim`, `claimproc` and the rest of the area then have one writer at every practice.

## 2. A send through an old connection: two calls

A claim must never be sent twice by itself, also when the program or the computer stops between the payer having it and the API knowing. So the program does not send and then tell; it asks first (proposed by the
API's session, 2026-12-22):

1. **Begin.** The API checks what its own sending checks (the claim's data, attachments, a seat hold, already sent or being sent), gives the batch number (`clearinghouse.LastBatchNumber` has one writer too),
   writes the `etrans` rows and marks the claims as being sent. A refusal sends nothing.
2. The program builds and sends the file through its connection.
3. **Result.** Sent, or refused with the reason: the claim becomes Sent, or goes back to Waiting to Send. With no result it stays "being sent, unknown", which a person settles. It is never sent again by itself.

Reports, acknowledgments and ERAs are fetched by the program and handed to the API as text, which files them; an ERA through the import that exists, its payments entered as with the setting off.

## 3. Order, and what guards it

1. The API answers the claims operations with the setting on, all but its own sending. The program routes the claims area whatever the setting; only sending asks it.
2. **Neither side may be ahead of the other.** The program's release adds a second row to `forksetting` in its schema step (`ClaimsLegacySendingOnly` = `1`). With the setting on, the API refuses the claims
   operations as today, and does not offer the features that write `claimproc`, until it reads that row. The version guard stops a computer on an earlier release.
3. **Before the first group that writes estimates** (procedures, appointments and treatment plans, [api-migration.md](api-migration.md)): without 1 and 2 a practice with the setting on would have two writers of `claimproc`.

Nothing changes at a practice with the setting off.

## 4. To work out before building

- **Canada's CDAnet:** the answer to a send can carry the payment, so the send writes `claimproc` in the same step. Result takes the response and the API posts it.
- **Connections that write to the claim before a send** (attachment numbers of ClaimConnect and the like): each listed, and put into Begin or a call of its own.
- **The API's jobs with the setting on:** claims are created by its job; its sending job never takes these claims, and its hold after a failed electronic try does not apply. Send Claims stays where a person sends.
- Resends, printed claims and undoing a send, each through the same two calls or named as an exception.
- **Changing the setting** only while nothing is being sent (`claims_in_flight`, as today).
