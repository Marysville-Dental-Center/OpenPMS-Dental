# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.2 until it is released; the release renames it to `v<version>.md`. The notes of
0.2 are [v0.2.md](v0.2.md).

## The CRM module

- **Each list's buttons are at the top.** In the Inbox (Needs attention and Recently closed), the contact tabs (Lead to All), Calls and
  Voicemail, the buttons that act on the selected row (Lead, Patient, Spam, Business, Open, Mark handled, Not a fit; Reopen; Open; Open
  contact, Play, Stop) sit directly above the list, under its filters. Mark handled, Add note and Not a fit open their line in the buttons'
  place, with Cancel to go back. Previous and Next stay under the list.
- **The Inbox count is up to date after every action.** The Inbox tab's count and the toolbar's **Inbox** badge are read again from the
  OpenPMS API right after anything done in the CRM (a status button, Mark handled, Not a fit, Reopen, a note on a call, a text, Add to Open
  PMS, Add a number, a change in a contact window), not only at the next refresh.
- **The CRM button is no longer covered by the signal lights.** When the CRM became available after signing in, its button on the left
  bar could sit under Op1, Op2 and the other lights until the window was resized; the lights now move down at once.

## Setup > Manage > Workflow

- **Always there with the OpenPMS API.** Setup > Manage > Workflow is shown on every computer with an OpenPMS API address, even before the
  workflow alerts were first checked or when the alert check is off. When the API cannot show workflow, the window says why and what to do,
  and Refresh shows the tabs once it can. The
  toolbar's Workflow alerts button still shows only while the program checks for alerts, and its first check after signing in is at once.
