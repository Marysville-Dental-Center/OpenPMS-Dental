# API-SESSION-END: the API says how a session ended (built)

Design: [openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.14, the follow-up of
[API-RECONNECT](API-RECONNECT.md) (3.13). The owner, 2026-12-14: "do all of the post deploy tasks now", then "the program's side of the
session follow-up: do it" ([owner-questions.md](../decisions/owner-questions.md#api-session-end-the-api-says-how-a-session-ended-2026-12-14)).
The specification's side is OpenPMS-Dental-API `b258ec8` (`AuthRefreshRefused`; `Openpms-Background` for every request), the service's
OpenPMS-Dental-API-Service `65dfd01`. Release notes: [next.md](../release-notes/next.md).

## Done

- **The pin** (`tools/api-client/spec-pin.txt`) moves from `f29ce4c` to `b258ec8`. The generator adds `AuthRefreshRefused` beside `Problem`
  (an error schema, which no operation's success answer reaches); nothing else in `ApiModels.g.cs` changes.
- **Reading the refusal** (`Api/ApiTransport`): a `401` of `refreshAuthSession` is read again as `AuthRefreshRefused`, and its
  `EndedReason` kept on `ApiException.EndedReason` when short and of safe characters (`GetEndedReason`); the log line carries it
  (`reason=Revoked`).
- **Deciding** (`Api/ApiSession`): at the refused refresh, `DecideEndTold` (a pure function) takes the API's word: `session_ended` with
  `Idle` or `Expired` is that time-out; with any other reason, known or not, and `token_bound_to_another_client`, early; anything else
  (`invalid_token`, `session_ended` alone, an older service) leaves 3.13's `DecideEnd` by the program's own clock. The moment of the end
  (`GetDateTimeEndedTold`, for `MayReopen`): the last counted use plus the idle time-out for `Idle`, the expiry for `Expired`, never later
  than now.
- **The counted use:** beside 3.13's last use of any request, the session keeps the use the API counts: requests without
  `Openpms-Background` when they finish (not a `401`), the event stream at its open's answer unless the open was background, and refreshes
  not marked background.
- **`Openpms-Background` on the refresh:** `GetAccessToken`, `Refresh` and the event stream's open take the call's flag, so a refresh the
  stream's background reconnect needs carries the header; the transport now sends the header on any call marked `IsBackground`, not only
  on the stream. The program's polls stay unmarked (3.14 part 3).

## Tests

`ApiSessionEndTests` (15 cases, against the fake API, which now tells an ended session's reason as the service does, or answers a refresh
with a given code): `Idle` told reopens on activity where the program's own clock read an early end; `Expired` told ends no later than now
and reopens on later input; `SignedOut`, `Revoked`, `RefreshReused`, `ClientRevoked` and an unknown reason stay ended, also 13 hours later;
`token_bound_to_another_client` stays ended; `invalid_token` and `session_ended` alone keep 3.13's decision both ways; a reason of unsafe
characters is dropped and never logged; the idle moment follows the counted use, not a background request; a background call's refresh
carries the header and a user's does not; `DecideEndTold` and `GetDateTimeEndedTold` at their edges. `ApiReconnectTests` runs unchanged:
its fake refuses without a reason, as the service before `65dfd01`.

## Not changed

No window, text or layout: the messages are 3.13's. Log off, user switch and exit end the sign-in and its session as before.
