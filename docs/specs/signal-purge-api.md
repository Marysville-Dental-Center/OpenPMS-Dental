# The weekly signal purge runs in the OpenPMS API (SIGNAL-PURGE)

Package **SIGNAL-PURGE**. **Date:** 2026-12-16. **Status: built** on the program's side ([port note SIGNAL-PURGE](../port-notes/SIGNAL-PURGE.md));
the API's side is built too (OpenPMS-Dental-API-Service `08cfb12`, by the API service's session; not yet deployed).

The owner, 2026-12-16: "Moving the weekly signal purge to the OpenPMS API do this now", the roadmap item CATCHUP-PROG's audit found
([catch-up-program.md](catch-up-program.md#6-the-weekly-signal-purge)), under the standing rule "Periodic work runs in the OpenPMS API"
(2026-12-12). The decision is in [owner-questions.md](../decisions/owner-questions.md#signal-purge-the-weekly-signal-purge-runs-in-the-openpms-api-2026-12-16).

## 1. What the program did

Signals (`signalod`) are how one computer tells the others to refresh something: each change writes a row, and every computer reads
the new rows every few seconds. The messaging buttons' messages (`sigmessage`) are kept in a table beside them. Neither is read
again once it is a few seconds old, and both grow without end unless something deletes them.

At every start-up, after reading the preferences, the program called `Signalods.ClearOldSignals`:

1. It read the database server's time (`NOW()`).
2. When the preference `SignalLastClearedDate` was later than seven days before then and earlier than then, the purge had been done
   that week: it stopped.
3. Otherwise it set `SignalLastClearedDate` to the server's time, then deleted the signals older than two days
   (`SigDateTime < NOW() - 2 days`) and, through `SigMessages.ClearOldSigMessages`, the messages acknowledged more than two days ago
   (`AckDateTime` later than 1880-01-01 and before `NOW() - 2 days`). Messages never acknowledged were kept.

So it ran on whichever computer was the first to start after a week, and that start-up waited for the deletes; a practice whose
computers stayed open for weeks did not purge at all.

## 2. What changes

- **The OpenPMS API runs it** as the workflow job `SignalPurge` (category `Practice`, one per practice, made by the API, which a person
  may pause but not delete), checking every 24 hours. Its logic is the program's, step for step: the same seven-day check on
  `SignalLastClearedDate`, the preference set first, the same two deletes by the database server's time. There is no deviation (the
  common rule "A move keeps the program's logic").
- **The program no longer purges.** `FormOpenDental`'s start-up no longer calls it, and `Signalods.ClearOldSignals` and
  `SigMessages.ClearOldSigMessages` are removed, so the logic lives in the API only. The preferences are still refreshed at that point
  of the start-up, since later steps read them.
- **Old and new side by side:** a computer still on an older release purges at its start-up as before. It reads and sets the same
  preference as the API, so the purge happens once a week either way, and both delete by the same ages.
- **Catching up:** the job deletes by age, so after the API was down one run removes everything a missed run would have (the
  specification's "one run that does everything due").
- **Fixed values:** the two days and the week stay fixed, as in the program. They are housekeeping that no practice changes, not a
  value that shapes how the practice runs, so they are not made settings.
- **Shipped together** (owner, 2026-12-12, "They will be deployed together"): the release that drops the start-up purge ships with the
  API service that lists the feature `SignalPurge`. Until the API is deployed, nothing purges; the tables only grow for those days, and
  the first run deletes everything old.

## 3. The API's part

Written from here, as the rule "A new feature's API part is written from here" says:

- **Specification** OpenPMS-Dental-API `5aa80ae`: the job type `SignalPurge` in `listWorkflowJobTypes`, its section "The weekly
  signal purge", `deleteWorkflowJob`'s `409` `job_required` for it, the feature `SignalPurge` on `/workflow/jobs`, and the decision.
- **Service design** OpenPMS-Dental-API-Service `0891e04` (`docs/signal-purge.md`): the module, its SQL, the grants and its tests.
  The clearinghouse session, which builds the API service, built it as `08cfb12`. The grants are `signalod` `SELECT, INSERT, DELETE` and `sigmessage` `SELECT, DELETE`: the API
  holds no database-wide read, and a delete whose condition reads a column needs `SELECT` on it. The owner applies them at that
  deploy. The API's database sessions are in UTC, so where the program used `NOW()` the job uses the same instant in the database
  server's own time zone (`CONVERT_TZ(UTC_TIMESTAMP(), '+00:00', @@global.time_zone)`): the preference and the two-day ages match
  the program's exactly.

The program needs no new API operation and no change to its specification pin. Nothing is shown for a run that goes well; a run that
fails raises the job's `JobFailed` workflow alert, which the program's Alerts menu shows, as for every API job.

## 4. Tests

- `BSHELLTests.SignalPurgeMovedTests`: the start-up no longer calls the purge and still refreshes the preferences; the two methods are
  gone; `SignalLastClearedDate` stays defined, since the API and older computers read it.
- The API's tests are in the service design.

## 5. Documents

- [catch-up-program.md](catch-up-program.md), section 6, and the [roadmap](../roadmap.md): the item is done.
- [Release notes](../release-notes/next.md): what the release changes and the API service it needs.
- No how-to: nothing changes on screen.
