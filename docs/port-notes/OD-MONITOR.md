# OD-MONITOR: the Open Dental Service monitor removed; POP3 mail downloaded by the E-mail Inbox (built)

The owner, 2026-12-12 ([owner-questions.md](../decisions/owner-questions.md#the-programs-other-periodic-jobs-the-open-dental-service-monitor-removed-2026-12-12)):
"Remove it (Recommended)". Found by the sweep of the program's periodic work under the rule "Periodic work runs in the OpenPMS API"
(CLAUDE.md; the other jobs are in the [roadmap](../roadmap.md)). A small fix: no design of its own beyond that answer.

## Why

Every program computer started a thread that, every 10 minutes, read Open Dental's service heartbeat (the preference
`OpenDentalServiceHeartbeat`). Open PMS ships no such service and nothing writes the heartbeat, so the thread always raised the alert
"No instance of Open Dental Service is running." The E-mail Inbox's Refresh used the same check for a POP3 address: it asked that service
(by a signal) to download the mail, and otherwise showed the same message, so a POP3 address's mail was never downloaded.

## Done

- `FormOpenDentalThreads`: the monitor thread is no longer started, and its method is gone (the `FormODThreadNames` value stays, as the
  other unused ones do).
- `AlertItems.CheckODServiceHeartbeat` and `IsODServiceRunning` are removed. `AlertType.OpenDentalServiceDown` stays, so alert rows a
  database already holds still read; staff mark them read as any alert.
- E-mail Inbox: a POP3 address (password sign-in, a user name and an incoming server: `EmailAddresses.IsPop3DownloadAddress`) downloads
  its new mail in the window, on open and on Refresh, under the same progress window with Cancel as Gmail and Microsoft 365 addresses
  (`ReceiveNewMail`, formerly `ReceiveFromOAuthInbox`; `EmailMessages.ReceiveFromInbox`). A failure is shown once per address while the
  window is open. Downloading on demand is not periodic work; checking inboxes on a schedule is one of the jobs going to the API.

## Tests

- `tests/VendorDirectTests/Email/Pop3InboxTests.cs`: which addresses download as POP3; the inbox never signals a service or names Open
  Dental's; the program never starts the monitor or reads the heartbeat.
- `EmailUiLayoutTests.EmailWindows_DownloadAndReauthenticate` follows the rename (the download still runs before the grid fills).
- No window's look changes (the inbox only shows the existing progress window), so there is no gallery.
