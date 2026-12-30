# API-RECONNECT: a session that timed out reopens on the user's activity (built)

Design: [openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.13 (it replaces 3.5's old rule that an ended session was final for
the sign-in), and [crm.md](../specs/crm.md) 11.1, 11.5 and 14.11. The owner, 2026-12-13: "crm needs program restart for api connection. Can
you reconnect automatically?" ([owner-questions.md](../decisions/owner-questions.md#api-reconnect-the-api-connection-comes-back-without-a-restart-2026-12-13)).
How-to: [Use the CRM](../how-to/use-the-crm.md#when-the-crm-is-not-there) and [Set up the OpenPMS API](../how-to/set-up-the-openpms-api.md).
Nothing new from the API: the specification pin does not move. The API's session confirmed (2026-12-13) what the program relies on:
`IdleTimeout` in the create and refresh answers, `ExpiresAt` fixed at sign-in, and every refresh resetting the idle clock. It honours
`Openpms-Background` on staff requests too (not on a refresh), so the program, which counts every request as use, is cautious: some idle
ends read as early, never the reverse. The follow-up, the API saying how a session ended, is built:
[API-SESSION-END](API-SESSION-END.md) (section 3.14); this program's own decision now applies only when the API does not say.

## Done

- **How a session ended** (`Api/ApiSession`): each issue and refresh keeps `ExpiresAt` (counted on the workstation's clock as the latest it
  can be) and `IdleTimeout` (`ParseDuration`, `duration-hms`); every request of any kind is tracked in flight and, when it finishes (but a
  `401`), as the session's last use; the event stream's connection is in use from its open to its close (`ApiEventConnection.ActionClosed`).
  When the refresh is refused, `DecideEnd` (a pure function) decides once: `Expired` at or after the expiry, `Idle` when no request reached
  the API for the time-out and none still in flight could have, `Early` otherwise (`EndReason`). Past the expiry nothing is sent. A timed-out
  session's calls fail with `MessageTimedOut` ("The connection to the OpenPMS API timed out; it reconnects when you use the program.",
  code `session_timed_out`), an early end's with `MessageEnded` as before. A refresh answer without a refresh token leaves the access token
  in use until it expires.
- **The reopen** (`Api/ApiSignInSession`, new, no static state; `ApiConnection` holds the process's one and supplies the open, the clock and
  `Security.DateTimeLastActivity`): what `ApiConnection` kept of the sign-in (the session, its capabilities, the event stream, the sign-in
  generation) moved into it unchanged in behaviour. A timed-out session is replaced by a new one for the same sign-in only when
  `MayReopen` (a pure function) holds: the user's input after the end and, with an idle time-out, within it of now; one open at a time (the
  others wait for it, at most `OpenWaitLimit`); the capabilities read again; a refused reopen (`4xx`) is final for the sign-in; a reopen
  with no answer is tried again at a later call, not sooner than `ReopenRetryInterval` (5 seconds, so that a computer that has just woken goes on as soon as its network is there); a log off while it opens drops it.
  Logged with session numbers, status and code only.
- **The event stream** (`Api/ApiEventStream`, `ApiConnection.GetEvents`): the sign-in's stream opens through the sign-in's current session;
  a time-out leaves it Not connected ("... reconnects when you use the program.") and it connects again by itself after the reopen; an
  early end still stops it for the sign-in.
- **The CRM** (`Api/Comm/CrmSession`, `CrmHost`): `Ended` after a time-out (`IsEndFinal` false) and `NotServed` are asked again at each
  refresh while the user is active (`IsRecheckDue`, `Recheck`); once a new session is open the full check runs and the CRM is `Available`
  again with its module, windows and drafts kept (`CrmHost.ApplyRechecked`). The banner, the contact window's message line and the text
  band say the time-out's words or the early end's (`CrmSession.MessageEnded`, `CrmTextBandInput.MessageEnded`); a text refused by a
  time-out keeps its words and key (`CrmTextSendResult`, as no answer). A recheck that the API does not answer keeps `Ended`.
- **The workflow alerts** need no change: a time-out is a failed poll ("?" in the Alerts menu, polled again while the user is active); only
  the early end's message makes the monitor `Ended`. The routed areas and `ApiFailFast` keep no "ended" state of their own.

## Tests

`ApiReconnectTests` (16, against the fake API with a clock the tests move): expired, then reopened only on the user's activity; idle, then
reopened on activity; an early end stays ended and is not decided again 13 hours later; a revocation while a background request kept an
idle user's session alive stays ended (the API's session's case); `DecideEnd` and `MayReopen` at their edges, a request in flight included;
a log off or new sign-in opens nothing for the old one; a refused reopen stays ended and is not asked again; four threads at once get one
new session and no extra one; the event stream waits after a time-out and connects through the new session; the CRM from `Ended` to
`Available` after the reconnect, an early end staying `Ended`, a refused reopen during its recheck turning final, `NotServed` to `Available`
when the capabilities list its operations, and the text band's and send's words. The fake API now keeps each session's `ExpiresAt` fixed,
sends `IdleTimeout` when a test sets one, and can slow its `createAuthSession`. The existing API tests run unchanged.

## Not changed

No window's layout or picture: the new words appear only in a state no approved picture shows (the CRM's banner, the contact window's
message line and the text band while the session timed out), so there is no gallery. Log off, user switch and exit end the sign-in and its
session as before.
