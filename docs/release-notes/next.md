# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.1.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.1.1 are [v0.1.1.md](v0.1.1.md).

## A softphone in the program

- **Calls at the workstation.** Turned on per workstation in **Setup** > **Softphone** (off by default), the softphone registers with the
  office's phone system as a third-party SIP device (UniFi Talk or any phone system that accepts one) with one account that every
  workstation shares: every workstation rings on an incoming call, and calls go out under the office's extension. A dial pad, hold, mute,
  transfer, tones during a call, and each user's microphone and speaker; TLS and SRTP when the phone system offers them.
- **The password stays on the workstation,** protected for the computer (Windows DPAPI) in `softphone.xml` beside the connection
  settings; never in the database or a log. Saving the settings needs an administrator, like the connection settings
  ([how-to](../how-to/turn-on-the-softphone.md), [specs/crm.md](../specs/crm.md) section 4.1).
- Built on PJSIP 2.18, declared as a GitHub dependency at its release commit and built from that source; its source is in the release's
  source archive (THIRD-PARTY-NOTICES.txt). Who is calling, and calls tied to a patient, come with the OpenPMS API (CRM-3b).

## A sensor's settings saved once for every computer

- **Capture settings has a Shared column.** A sensor's driver settings (its X-ray source, tube current, timeouts and the others its driver
  lists) and its `Bits`, `ByteOrder16` and `Polarity` are saved once, in the database, and every computer uses them; a USB sensor that moves
  between operatories needs no setting on each computer. Hardware identifiers, such as the sensor's USB ID, start per computer; a tick moves
  any driver setting between shared and per computer.
- **On upgrade nothing moves by itself:** each sensor keeps its settings in each computer's capture.ini until a Setup user saves its Capture
  settings once; open them and save once on each other computer to remove the old values there
  ([how-to](../how-to/share-sensor-settings.md), [specs/sensor-settings-per-device.md](../specs/sensor-settings-per-device.md)).
- Shared values changed outside the program stop the capture until a Setup user reviews and saves them.

## Setup > OpenPMS API

- **A computer can be told where the practice's OpenPMS API server is** and test the connection (Setup > OpenPMS API, Security Admin):
  the server's name, version and time zone, or what failed. Nothing in this version uses the API beyond that test; with no address the
  program works as before. The connection uses the database's client certificate and office CA, TLS 1.3 (Windows 11 or Windows Server
  2022 and later), and sends no password ([how-to](../how-to/set-up-the-openpms-api.md)).
- The connection settings tool saves the address: `OpenPmsDentalDbSettings.exe /silent /apiaddress=<host[:port]>`, or `/apioff`.

## The BCBS Georgia dial-up connection removed

- **Removed:** the BCBS Georgia (BCBSGA) Comm Bridge, which sent claims and fetched reports through a modem, and its terminal window.
- **A clearinghouse still set to BCBSGA** keeps its settings and can be edited. Sending its claims stops with "The claims were not sent."
  and "The BCBS Georgia dial-up connection was removed from Open PMS - Dental. Choose another Comm Bridge for this clearinghouse."; the
  claims stay in the send list, unsent. Get Reports shows the same text and still imports reports saved by hand into the report folder.
  Choose another Comm Bridge in Setup > Family/Insurance > Clearinghouses
  ([specs/remove-bcbs-georgia-dialup.md](../specs/remove-bcbs-georgia-dialup.md)).

## Open Dental's headquarters permissions reserved

- **17 permissions that only Open Dental's own headquarters used** (for example Listen to Live Calls, Texting Account Edit, Headmaster
  Setup and Edit Sales Tax Adjustments) are reserved: the Security window never showed them, and now Set All no longer grants them and
  no check of one succeeds. None of them guards anything in an office.
- **Nothing to do on upgrade:** grants of them that Open Dental wrote stay in the database, unused; Set None leaves them. Edit Read Only
  Tasks is unchanged ([specs/reserved-hq-permissions.md](../specs/reserved-hq-permissions.md)).

## New permissions for the OpenPMS API's features

- **Four permissions in the security tree** (Setup > Security): Communication Contacts, Notes and Inbox; Listen to Call Recordings;
  Workflow Setup; and Analytics Drill Down. They guard features of the OpenPMS API, which this version does not use yet.
- **On upgrade**, user groups that could create or edit communication log entries get Communication Contacts, Notes and Inbox; groups with
  eServices Setup get Workflow Setup; groups with User Query get Analytics Drill Down. No group gets Listen to Call Recordings: an
  administrator grants it. A grant removed afterwards is not given back
  ([specs/openpms-api-permissions.md](../specs/openpms-api-permissions.md)).

## The Audit Trail shows every entry in black

- **No more red entries.** The Audit Trail and its printout no longer draw an entry in red when it has no matching security log hash: the
  program neither writes nor checks that hash any more (it had no key, so anyone who could change an entry could also make its hash
  match). Entries written by the OpenPMS API, which writes no hash, look like every other entry. An entry no longer shows twice when the
  database holds two hash rows for it.
- **Nothing in the database changes.** The `securityloghash` table and the rows Open Dental or an earlier version wrote stay as they are;
  Remove old data still deletes those of the entries it removes
  ([specs/remove-security-log-hash.md](../specs/remove-security-log-hash.md)).
