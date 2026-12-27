# API-EVENTS: the OpenPMS API's event stream (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md), section 7 (decided with the rest on 2026-12-10). The stream is
`streamEvents` (`GET /api/v1/events`, `text/event-stream`) of the specification the program is pinned to (OpenPMS-Dental-API `a42e536`,
`openapi/system.yaml`); the pin does not move. It follows [CH-INTERVENE](CH-INTERVENE.md). How-to: [Send claims and check eligibility
through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md), "Every day". No visual change, so no gallery.

Since [READS-G4](READS-G4.md) the stream is followed by number where the API has the feature `Position` on `/events`; what follows here holds for an API without it.

## Done

- **The transport** (`Api/ApiTransport.OpenEventStreamAsync`): the stream with the same TLS, client certificate and token as every call;
  `Accept: text/event-stream`, `Types`, `Last-Event-ID` (digits only); the answer's headers within the usual 30 seconds, then the body
  read line by line (`ApiEventConnection`: LF, CRLF or CR) with a read timeout of 45 seconds (three keepalives missed) on the transport's
  `TimeProvider` and no overall limit. A failure status becomes an `ApiException` as for every call; a `200` that is not an event stream is
  refused. `ApiSession.OpenEventStreamAsync` refreshes a `401` once. `streamEvents` is in `operations.txt` (the generator makes no answer
  type for it: the events are parsed by hand, `ApiEvent`, the specification's `SystemEvent`).
- **The parser** (`Api/ApiEventParser`): comments (the keepalive) skipped, `id`, `event` and `data` (several data lines joined), a blank
  line ending a message; `event: reset`. Untrusted input, refused as a whole: a line or an event over 64 KiB, an `id` that is not a
  positive number, a `data` that is not a `SystemEvent` (`EventNum`, `Type` of lower-case dotted words, `ServerDateTime`; `Resource` at
  most 500 characters), an `id` or `event` that does not match it. The message names the event by number and type only.
- **The stream** (`Api/ApiEventStream`, no window, no static state, a `TimeProvider`): one per sign-in; subscribers register a type or a
  family (`clearinghouse.*`) and get their events in order, coalesced (one delivery at a time per subscriber, what comes meanwhile is the
  next batch), through their own invoker (`BeginInvoke` for a window, the thread pool otherwise). `Types` is the union of the patterns, and
  a new pattern reconnects at once. The last `EventNum` is kept in memory and sent as `Last-Event-ID`; `reset` tells every subscriber to
  read again, and a subscriber may also read again on every connect (the report retrieval's catch-up). Reconnects after 1, 2, 5, 10, 30,
  then every 60 seconds (from the first again once it was connected); a `401` after the refresh stops it for the sign-in (the session
  ended early; since [API-RECONNECT](API-RECONNECT.md) a session that timed out leaves it waiting, and it connects again through the new
  session). Closed while the user is inactive past the alert poll's limit (`Security.DateTimeLastActivity`, 3.5 of the API mode: nothing
  keeps an idle session alive), within 5 seconds also when nothing arrives, and reopened at the next input. State: Off, Connected, or Not
  connected with why.
- **A subscriber's read again** (`Api/ApiEventRefresh`): off the UI thread, one at a time, one more queued with the latest state however
  many events come; the result is applied through the window's invoker unless it closed; a failed read is logged by type and the window
  keeps what it shows (its Refresh says why).
- **The connection** (`ApiConnection.GetEvents`): the sign-in's stream is made once the session is open and `/capabilities` lists
  `streamEvents`, kept beside the session in the connection's holder (the existing static holder of the sign-in's session, not new static
  state), and ended by `EndSession` (never waited for).
- **The main window** (`FormOpenDentalEvents`): at sign-in, with an API address, the session is opened off the UI thread and the stream
  started when served. **Workflow alerts (n)** is read again at once on `workflow.alert.*` (the interval stays). On the computer named to
  retrieve claim reports (and not when the service retrieves them), `clearinghouse.report.available` starts Get Reports for the OpenPMS API
  clearinghouse (`OpenPmsApiClearinghouseEvents`: the default dental clearinghouse when it is the API's, else the first API one), one at a
  time with one more queued, with a catch-up on every connect and `reset`; the claim report timer skips that clearinghouse while the stream
  is connected or its retrieval runs (`Clearinghouses.RetrieveReportsAutomatic`'s `funcIsSkipped`), and runs it as before otherwise. The
  subscriptions end at log off and exit, before the session.
- **Claims to Send** reads what it shows again on `clearinghouse.delivery.*` (Held, Failed) and `clearinghouse.mailing.*` (To mail) while
  open, quietly (no progress window, no message) and with the selection kept; **Clearinghouse Payers** on `clearinghouse.payer.updated`.
  Refresh and Get Reports stay.
- **A fix:** the claim report timer returned early for a clearinghouse without a report folder, so an OpenPMS API clearinghouse (which
  needs none, CH-API) was never retrieved automatically; it is now.

## Choices where the design left one

- **The read again is quiet:** an event's read shows no progress window and no message; a failure is logged and the window keeps its
  rows, so a stream that misbehaves never interrupts staff.
- **The stream opens the API session at sign-in** whenever the computer has an API address (the alert poll opened it at its first poll
  before); the session's idle rule is unchanged. The owner agreed on 2026-12-10: "Yes, at sign-in (Recommended)"
  ([owner-questions.md](../decisions/owner-questions.md#clearinghouse-follow-ups-2026-12-10)).
- **The report retrieval uses the clinic shown at sign-in**, as the timer does.
- **A reconnect without input is background** (2026-12-10, from the API service's answer: an open stream counts as activity only when it is
  opened): the first open and the reopen at the user's input count as the session's activity; every other open (after a drop, the API
  closing the stream, a subscriber's new pattern) sends `Openpms-Background: true` (`ApiCall.IsBackground`), so a reconnect never keeps an
  idle session open (`Stream_ResumesAfterADropWithLastEventId`, `Stream_ClosesWhileIdleAndReopens`).
- **The CRM's refresh** stays on its timer: its trigger is a package of its own (crm.md 11.8), as the design says.

## Tests

`OpenPmsApiTests`: `ApiEventsTests` (19): the parser (an event, comments, data in two lines, reset, refusals without data in the message),
patterns and families, the backoff schedule, not served; against the fake API's stream (`FakeEventsApi`, real TLS): events in order to
the subscribers that asked, `Types` sent; the resume after a drop and after a close with `Last-Event-ID`; reset read again; the catch-up
on every connect; closed while idle and reopened; a new pattern reconnecting; `403`, `404` and `503` retried; not answering; the session
ended; a silent connection; a malformed event (no data logged) and CRLF; Dispose; deliveries one at a time and coalesced.
`ClearinghouseEventsTests` (7): a read again one at a time with one more queued, nothing shown after the window closed or when the read
failed; the timer skipping the OpenPMS API clearinghouse only while the stream retrieves; the clearinghouse chosen; the retrieval started by
one event, never overlapping, and the catch-up on connect; Claims to Send and Payers read again, or null when the API refused, dropped or
does not offer them; the selection kept by key.
