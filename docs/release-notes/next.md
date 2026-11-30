# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.1.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.1.1 are [v0.1.1.md](v0.1.1.md).

## A softphone in the program

- **Calls at the workstation.** Turned on per workstation in **Setup** > **Softphone** (off by default), the softphone registers with the
  office's phone system as a third-party SIP device of its own (any phone system that accepts one); the phone system's ring
  group rings every workstation together. A dial pad, hold, mute, transfer, tones during a call, and each user's microphone and speaker;
  TLS (or TCP or UDP) and SRTP (optional by default) as the workstation's settings choose.
- **The password stays on the workstation,** protected for the computer (Windows DPAPI) in `softphone.xml` beside the connection
  settings; never in the database or a log. Saving the settings needs an administrator, like the connection settings
  ([how-to](../how-to/turn-on-the-softphone.md), [specs/crm.md](../specs/crm.md) section 4.1).
- **Incoming calls through the firewall:** the setup adds the Windows Defender Firewall rule **Open PMS - Dental softphone** (inbound, the
  program, private and domain networks only), so Windows does not ask on the softphone's first start; the uninstall removes it.
- Built on PJSIP 2.18, declared as a GitHub dependency at its release commit and built from that source; its source is in the release's
  source archive (THIRD-PARTY-NOTICES.txt). Who is calling, and calls tied to a patient, come with the OpenPMS API (below).

## Click to call everywhere

- **Every window that shows a phone number can call it** on a workstation whose softphone is on: a handset button inside the phone fields
  (Ctrl+Enter too) and the Family module's and the appointment window's phone rows, and Call items in the right-click menus of the lists
  (Select Patient; the recall, confirmation and ASAP lists, the Unscheduled List, the Planned Appointment Tracker, the A/R Manager; the
  carriers, plans, pharmacies, labs, contacts, suppliers, employees; the query window's phone columns; the CRM's inbox, contacts, calls and
  voicemail) and of an appointment, with every
  number the patient has. Greyed with the reason when the softphone is not registered; with the softphone off every window is as before.
- **Extensions and a dial prefix:** a number's extension is sent with **Send ext.** once the call is connected; the digits a phone system
  needs before an outside number (such as 9) are set in **Setup** > **Softphone** and kept for the workstation in the OpenPMS API
  ([how-to](../how-to/call-a-number-from-any-window.md), [specs/click-to-call.md](../specs/click-to-call.md)). In the CRM, the contact window's **Call** button now places the call.

## Who is calling

- **The incoming-call notice says who is calling** when the OpenPMS API's CRM is there for the user: the patient (which of the chart's numbers,
  an appointment booked), several matches of a family's number, the CRM contact with its status and what waits in the inbox, or a new number;
  **Open chart**, **Open contact** and **Add and open** beside it, and nothing slows **Answer**. The softphone window shows the same for
  the call, **Got their number?** for a hidden caller, and the workstation's line from the API.
- **Calls placed and answered at the softphone are recorded in the CRM**: placed calls before they are dialled (the API gives the number
  to dial, with the workstation's dial prefix), with the patient they were placed from; answered calls as answered by the user at that
  workstation, so the inbox says "Answered by <user>". Without the API, or when it does not answer within 2 seconds, calls are placed as
  before ([how-to](../how-to/see-who-is-calling.md)).

## A sensor's settings saved once for every computer

- **Capture settings has a Shared column.** A sensor's driver settings (its X-ray source, tube current, timeouts and the others its driver
  lists) and its `Bits`, `ByteOrder16` and `Polarity` are saved once, in the database, and every computer uses them; a USB sensor that moves
  between operatories needs no setting on each computer. Hardware identifiers, such as the sensor's USB ID, start per computer; a tick moves
  any driver setting between shared and per computer.
- **On upgrade nothing moves by itself:** each sensor keeps its settings in each computer's capture.ini until a Setup user saves its Capture
  settings once; open them and save once on each other computer to remove the old values there
  ([how-to](../how-to/share-sensor-settings.md), [specs/sensor-settings-per-device.md](../specs/sensor-settings-per-device.md)).
- Shared values changed outside the program stop the capture until a Setup user reviews and saves them.

## The OpenPMS API's address

- **A computer can be told where the practice's OpenPMS API server is**, where its database connection is set: the setup package's
  connection page (**OpenPMS API address**, or `/APIADDRESS=<host[:port]>` in a silent install; an upgrade keeps the address) and the
  connection settings tool's **OpenPMS API** section, with this computer's certificate by its SHA-256 fingerprint and **Test API** (TLS
  1.3 with both certificates and the API's health, or what failed). The CRM, Front Desk Devices and the Workflow window (below) use it; with no address the program works as before.
  The connection uses the database's client certificate and office CA, TLS 1.3 (Windows 11 or Windows Server 2022 and later), and sends
  no password ([how-to](../how-to/set-up-the-openpms-api.md)).
- The program has no window for the address: Setup > OpenPMS API is gone. Help > About shows what the API serves once a session is open.
- **Two refusals say what to do:** a computer whose certificate the API has registered for no client gets the same words as one not
  registered as a workstation (register its fingerprint with the API), and a user the API knows as a service account is told to sign in
  as themselves.
- The connection settings tool also saves the address alone: `OpenPmsDentalDbSettings.exe /silent /apiaddress=<host[:port]>`, or
  `/apioff`.

## The CRM module

- **A new CRM module** for leads and callers, there only when the OpenPMS API serves its communication part and the user has
  Communication Contacts; otherwise nothing of it shows ([how-to](../how-to/use-the-crm.md), [specs/crm.md](../specs/crm.md) sections 11 and 12).
- **Laid out like the practice's CRM website** (its places, words and order), in the program's own look: tabs **Inbox** (with its count),
  **Lead**, **Patient**, **Not going ahead**, **Spam**, **Business**, **All**, **Calls**, **Voicemail** and **Sync**.
- **The inbox:** **On a call now** (read every 10 seconds while on screen), **Needs attention** with **Newest first** or **Waiting longest**,
  its rows amber and red as they wait past the practice's limits, and under the list **Lead**, **Patient**, **Spam**, **Business**, **Open**,
  **Mark handled** (or **Add note**) and **Not a fit**, each answered in a line under the list; **Recently closed** item by item, with how
  and by whom, and **Reopen**.
- **Contacts** by status tab, with **Reached**, **Booked**, **How they heard of us**, assignee and follow-up filters, the website's sorts,
  **Previous** and **Next**, and **Add a number**.
- **A contact:** its status, reached and booked labels; **Status** buttons that sort at once; Assigned to and Follow up saved on their own;
  **History** with notes written in place, **Put in inbox**, notes on a call or text, earlier versions, and **Got their number?** for calls
  with no caller ID; **Details** saved apart; **Merge...**.
- **Add to Open PMS...** (one window): what the new chart will carry, the charts that may already be them (**Link to this chart**, **Other
  patient...**) and **Create a new chart**, made from the contact's details.
- **Calls** and **Voicemail** lists; a voicemail or (with Listen to Call Recordings) a call's recording plays from memory, never saved on
  the computer.
- **Communication** on the Family and Chart modules' toolbars: the patient's calls and texts beside the commlog, which is unchanged.
- **Texts:** **Send a text** at the top of a contact's History and in the patient's Communication window, through the OpenPMS API's text
  service: a counter that says one text or a picture message, the practice's templates, a picture (made smaller and its location data
  dropped on the computer), quiet hours with **Send anyway**, and the reason when a text cannot go (STOP, Text OK, not a mobile number,
  texting turned off). A send whose answer was lost is never sent twice. Texts show in History as conversations, with who sent each and
  whether it was delivered; a received picture opens in its own window and can be saved to the chart's images. **Asked not to be
  texted?** records a request made by phone or at the desk. A reply from the inbox opens the contact with the keyboard in the text box
  ([how-to](../how-to/use-the-crm.md), [specs/crm.md](../specs/crm.md) section 14).
- **The patient text window is replaced** where the OpenPMS API's texting is set up: the main toolbar's **Text**, the appointment's **Send
  Text** and **Send Confirmation Text** and Edit Appointment's **Text** open the patient's Communication window with Send a text.
- **Setup > OpenPMS API > Practice settings**, its **Communication** tab: the inbox's amber and red limits, the practice's list of how people
  hear of it, Recently closed's days and the users left out of the CRM, kept by the OpenPMS API for every workstation.
- **Setup > CRM:** how often the CRM refreshes (60 seconds), and after how many idle minutes a computer stops (10), so an idle computer
  lets its API session end. Calls from the program come with the softphone (a later version).
- **NAudio 3.3.0** (MIT) is a new library of the program, for playing recordings (THIRD-PARTY-NOTICES.txt).

## Front Desk Devices and PINs for the shared devices

- **Setup > Front Desk Devices** (Security Admin, on a computer with an OpenPMS API address): enroll the practice's shared tablets with a
  one-time code, rename them, change their roles and clinic, unlock and revoke them; see who has a PIN (never the PIN) and disable one; see
  the open sessions on the devices; and change the front desk settings the API keeps (session timeouts, lockout rules, the PIN-failure
  alert, new PINs per hour). An administrator can get a new PIN for another user, shown once.
- **File > Get a new PIN for the shared devices**, for every user: the API makes the PIN and the program shows it once; the old one stops
  working at once. The program never keeps, logs or copies a PIN ([how-to](../how-to/manage-front-desk-devices.md)).

## Manage > Workflow

- **The OpenPMS API's workflow in the program** (Manage > Workflow, on a computer set up for the API whose server offers workflow): the
  automated jobs (appointment reminders, recalls, follow-ups, staff lists) on or off, their settings, a preview of what a job would send,
  Run now, the message templates, the quiet hours and the switch that stops every outgoing message, recent runs and what they did, a
  patient's history (also from the Family module's patient grid) and the alerts. Everyone sees the alerts; Workflow Setup acknowledges
  them, changes jobs and settings ([how-to](../how-to/use-the-workflow-window.md)).
- **Workflow alerts (n)** on the main toolbar counts the open alerts, checked as often as the program checks its own alerts (Setup >
  Preferences > Main Window), and not while the user is away from the computer.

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

## Email and payment fixes

- **Microsoft 365 email: large messages.** A new setting, **Large messages (Mail.ReadWrite)** in Setup > Program Links > Microsoft 365
  email (off by default): when on, signing in also asks for the permission that messages over about 3 MB need. Without it such a message
  fails alone, with a message saying what fixes it, and every other message still sends.
- **Microsoft 365 email: no lockout for a missing permission.** A permission the tenant never granted no longer marks the mailbox as
  needing to sign in again or raises the alert; a revoked sign-in still does. A sign-in another workstation refreshed no longer resets the
  session on every send.
- **CareCredit:** one refused token request no longer stops CareCredit until the program restarts; it asks again after a minute, and a
  successful Test connection clears it at once.
- **EdgeExpress / X-Web:** the merchant's auth key is masked in the gateway's output log event too, as it already was in the input event.
- **Help > About** names the program's own copyright, "Copyright (C) 2026 Open PMS - Dental contributors", beside the attribution to Open
  Dental.

## The Audit Trail shows every entry in black

- **No more red entries.** The Audit Trail and its printout no longer draw an entry in red when it has no matching security log hash: the
  program neither writes nor checks that hash any more (it had no key, so anyone who could change an entry could also make its hash
  match). Entries written by the OpenPMS API, which writes no hash, look like every other entry. An entry no longer shows twice when the
  database holds two hash rows for it.
- **Nothing in the database changes.** The `securityloghash` table and the rows Open Dental or an earlier version wrote stay as they are;
  Remove old data still deletes those of the entries it removes
  ([specs/remove-security-log-hash.md](../specs/remove-security-log-hash.md)).
