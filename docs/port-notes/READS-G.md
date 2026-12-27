# Port note: READS-G, the groundwork for reading through the OpenPMS API

Design: [api-reads.md](../specs/api-reads.md); the pieces are those of [its section 15.1](../specs/api-reads.md#151-groundwork-rd-0). A feature of the fork's own (no Open Dental code).
**Nothing changes for staff:** no window reads through the API yet. One chapter for each piece.

## G1: SendAsync beside Send

| Part | Where |
|---|---|
| The call, both ways | `ApiTransport.cs`: `Send`, `SendAsync` |
| The same in a session, with its token, refresh and 401 | `ApiSession.cs`: `Send`, `SendAsync` |
| Tests | `OpenPmsApiTests`: `ApiSendAsyncTests` |

- **One piece of code.** The steps are written once and take `isAsync`. With `false` they use `HttpClient.Send` and a synchronous read and never await anything that is not done, so the task is complete when they return and
  nobody waits for it. `TakeCompleted` takes the result out, and throws when a later change breaks that rule. `SendMultipart`, `SendX12`, `SendForMedia` and the event stream run through the same steps.
- **Nothing of an awaited call runs on the window's thread:** not making the request, not reading the JSON, not writing the log. The first line of `SendAsync` leaves it.
- **One token for giving up:** `ApiCall.CancellationToken`, as for `Send`. The call then throws `OperationCanceledException`, is not tried again and does not count as the API failing.
- **The session's lock.** It was held while the API was asked for new tokens, and an awaited call cannot hold a lock. Now a semaphore gives the turn to refresh or to sign out, and the lock covers the fields alone. So:
  - whoever only looks at the session (`IsOpen`, how it ended) no longer waits for a refresh under way;
  - a call that waits for others' refresh can be cancelled. A refresh that was sent is never given up, for its answer has the only refresh token that still works;
  - that wait ends after 90 seconds, as the wait for a session being opened does, with a message to try again. Before, it had no end.
- **Left for later:** opening a session (`ApiConnection.GetSession`, `ApiSession.Open`) still waits. It happens at the first call after signing in and after a time-out. Who awaits a call from a window's thread gets the session in the background
  first; `ScreenLoader` (G11) is the place. `SendMultipart`, `SendX12` and `SendForMedia` have no awaited way, as nothing asks for one yet.

Measured with `ApiLatencyTests` and `MeasureTheWindow_AndOneAwaitedCall` (`OPMS_PERF`, against the tests' stand-in, a busy computer), milliseconds for one read on an open connection:

| Added to a trip | Before | Since |
|---|---|---|
| 0 | 1.0 to 2.1 | 0.6 |
| 0.3 | 0.8 to 1.0 | 0.9 |
| 3 | 3.5 to 3.8 | 3.8 |
| 10 | 10.8 to 10.9 | 11.0 |

In one run, 0.22 to 0.25 with `Send` and 0.26 with `SendAsync`. While an answer is held back for 2 seconds, a window that awaits it answers everything else within 1.4 milliseconds.
