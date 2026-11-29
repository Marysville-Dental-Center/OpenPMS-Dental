# The program's API mode: using the OpenPMS API

Owner decisions of 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "The OpenPMS API"): "our
plan today will replace the prior The Middle Tier plan"; the server component the program talks to is the OpenPMS API, specified in the
[OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) repository (its
[proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md), section 8, and its decisions log). This
document designs the program's side: how the client moves onto the API, area by area, without a rewrite and without changing a screen.

> **Status (2026-11-29): designed; the owner answered its five questions the same day (section 9).** Nothing is built. Packages in
> section 8.

## 1. What it must do

From the proposal (section 8) and the owner's decisions:

1. **A new client mode, "API".** A business method whose area the server serves goes to the API; every other method runs against the
   database as today. The switch is where every business method already decides "local or remote", so no screen changes.
2. **One writer per table.** All the methods that write a table move to the API together; before that the table's one writer is the client,
   afterwards the API.
3. **Order: new features first** (owner, 2026-11-29: "For switching to API settings ordering. We'll start with new features"). The
   features built on the API, whose data the API owns from the start (workflow alerts, the CRM's communication, the API's other new
   parts), come before any existing table moves. Moving existing tables follows, then in the proposal's order: first those other programs
   write most often (patients, appointments, documents, forms), then insurance and claims with the clearinghouse, then the rest; the owner
   confirms that order when the first table move is planned. **Billing writes stay in the client** (completed procedures, claims and claim procedures, payments, pay
   splits, adjustments) until the API has its own billing engine; the API reads them.
4. **People sign in to the program, never to the API**, and no staff credential reaches it: the program, a client registered to
   authenticate its users, opens a session for the person it signed in (CLAUDE.md, "Identity and permissions").
5. **Permissions are checked by the API on every request**, from the program's own permission model in the practice database; the program
   only hides what a user cannot do.
6. **The end state:** workstations hold a certificate instead of database credentials, and only the API connects to the database.
7. **Workflow in the program** (owner, 2026-11-28: "have UI in openPMS to show workflow failed. so staff know"; 2026-11-29: "Open PMS
   Windows app would also show what workflow is on and settings associated with them"): the API's jobs, their settings and their alerts (3.7).
8. **Front Desk Devices in the program** (owner, 2026-11-29: "This should be in openPMS windows app. Crm webpage is only for crm function
   only."): enrolling and managing the practice's shared devices (a few tablets the whole practice uses) and each staff member's PIN for them (3.8).
9. **Nothing phones home; off until the office turns it on.** The API runs on the practice's own server; the program talks only to the
   address the office configures.

Not in this design: the API itself (its own repository), the billing engine, removing the direct mode (it stays for offices without an
API server), and the Middle Tier (`OpenPmsDentalServer` stays ported and unshipped; it is neither extended nor exposed).

## 2. Today: where every business method decides

Almost every business method starts with one line (5,541 of them in `OpenPmsDentalBusiness`):

```csharp
if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
	return Meth.GetObject<Patient>(MethodBase.GetCurrentMethod(),patNum);
}
```

In Middle Tier mode `Meth` (`OpenPmsDentalBusiness/Remoting/Meth.cs`) serialises the method's full name and its arguments to XML, adds the
user's name and typed password to every request, and the server runs whatever public method that names, by reflection, with no
authorization of its own. That is the interception point the proposal keeps, and the protocol it rejects (proposal, section 2): the API mode
uses the same place, with nothing of `Meth`'s by-name dispatch.

## 3. The design

### 3.1 Routed areas, not routed methods

An **area** is a set of tables that move to the API together, with every business method that writes them and the reads that go with
them: for example *appointments* (`appointment`, `apptfield`, `histappointment`, ...). The program knows its areas in code
(`ApiArea`, an enum, one value per area that has adapters in this build).

An area is **routed** on a database when all three hold:

1. this build has its adapters (section 3.2);
2. the server's `GET /api/v1/capabilities` lists every operation the area's adapters use, at an `x-since` this build supports;
3. the office turned the area on: a fork-only preference per area (`ApiAreaRouted.<Area>`, off by default), set in Setup by a user with
   Security Admin, only when 1 and 2 hold on that workstation (owner, 2026-11-29: "Office-wide switch").

The preference is office-wide, not per workstation, because of the one-writer rule: if one workstation wrote appointments through the API
and another straight to the database, the table would have two writers. A workstation reads the preferences when it connects; a change
takes effect when each workstation restarts, as the program's other connection settings do. A workstation whose build lacks an area the
office routed (an older build left on one computer) refuses to start, with a message naming the area and asking for the current release,
as the fork version guard does for a database a build is too old for.

### 3.2 Adapters: typed code, not dispatch by name

A routed method gets one line after its Middle Tier check:

```csharp
if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
	return Meth.GetObject<Appointment>(MethodBase.GetCurrentMethod(),aptNum);
}
if(ApiRouting.IsRouted(ApiArea.Appointments)) {
	return ApiAppointments.GetOneApt(aptNum);
}
```

- **One adapter class per area** (`ApiAppointments`, in `OpenPmsDentalBusiness/Api/`), with one method per business method it replaces,
  same signature and same result type (`Appointment`, `List<Appointment>`, the `DataTable` a grid expects). A screen cannot tell the
  difference.
- **Generated transport, hand-written mapping.** The request and response types and the HTTP calls are generated from the specification's
  OpenAPI 3.1 files, pinned to a released version of the specification (a generated, checked-in client, rebuilt by a script, as the CRUD is).
  The adapter maps between those types and the program's table types: the API's `null` to the schema's sentinels (`0001-01-01`, `0`) and
  back, the API's offset times to the practice's local wall-clock time, enum names to values. The mapping is the code to review and test.
- **No by-name dispatch:** nothing takes a method name or a type name from the wire, and the API never runs a method it was named. Every
  route is code a reviewer can read.
- **Which methods an area covers** is part of its package: every method that writes its tables (a test lists the area's tables and fails
  when a method that writes one has no route), and the reads the screens use. A read the API does not serve yet may stay direct during the
  transition; a write never does.

### 3.3 Calls

- **Synchronous, like the database calls they replace:** business methods are synchronous and screens call them on the UI thread, as they
  call the database. Adapters use `HttpClient.Send` (synchronous), never a task blocked with `.Result` or `.Wait()` (CLAUDE.md, "C#").
  Long operations stay where they are today (progress windows, background threads).
- **One `HttpClient` per process** with a `SocketsHttpHandler`: TLS 1.3, the workstation's certificate (3.4), connection reuse, a timeout
  per call (30 seconds; longer only where an area needs it).
- **Retries** only where they are safe: `GET`, and `POST` with an `Idempotency-Key` (every create the program sends carries one, so a retry
  after a lost answer cannot create twice). Never for `PUT` or `DELETE` without `If-Match`.
- **Concurrency:** the API requires `If-Match` on `PUT` and `DELETE` and answers `412` when the object changed. The program keeps the
  `ETag` of each object an adapter read (in the adapter, keyed by resource and ID) and sends it with the update. On `412` the user sees "This
  appointment was changed on another computer. Close it and open it again to see the change." Today the last save wins silently; in a routed
  area it no longer does (owner, 2026-11-29: "Refuse with a message").
- **Errors:** `application/problem+json`; the adapter turns a `403` into the program's usual "Not authorized for ..." message (by the
  permission the problem names), `409`/`422` into the problem's own `title`, and any other failure into an `ApiException` with the request
  ID, logged with context, never with patient data.
- **The API down:** a routed area is unavailable, with "The OpenPMS API at <address> is not answering; <area> cannot be used until it is
  back." Nothing falls back to writing the database (that would make a second writer); the rest of the program keeps working (owner,
  2026-11-29: "Unavailable until back").

### 3.4 The workstation's identity

- **The database's shared client certificate** (owner, 2026-11-29: "All work stations share the same cert. Same as for db cert"): the API
  connection presents the one certificate every workstation already holds for the database (owner decision Q2,
  [admin/db-connection-security.md](../admin/db-connection-security.md), section 3), found by the same thumbprint
  (`DataConnection.ClientCertificateThumbprint`, `FreeDentalConfig.xml` `ClientCertThumbprint`) in Local Computer, Personal, its private
  key imported as not exportable. No second certificate and no second setting. The API registers that certificate as the office's
  workstation client (`AuthenticatesUsers`).
- **What sharing means:** the API knows a request comes from one of the office's workstations, not which one; the computer's name the
  program sends is for the log, not proof. A token bound to the certificate (3.5) is then useless off the office's workstations, but not
  tied to one of them. If the office later issues a certificate per computer (the database guide already allows it), both connections
  follow with no change to the program.
- **The server's certificate** must chain to the office CA the database connection already trusts (`DataConnection.OfficeCaPath`) and name
  the host, as for the database over the network (owner decision Q5 of 2026-11-02). No "accept any certificate" switch.
- The API's address and port are kept in the workstation's connection settings beside the database's; no secret is stored (the private
  key stays in the certificate store).

### 3.5 Sessions and permissions

- After the program signs a user in as today (its own password check, unchanged), it opens an API session:
  `POST /api/v1/auth/sessions` with `Method: Client` and the user's `UserNum`, over mutual TLS. The API trusts the workstation's
  certificate, registered as a client that authenticates its users (`AuthenticatesUsers`), and no password is sent.
- The access token is opaque and bound to the certificate (RFC 8705); it is held in memory only, refreshed by the same workstation, and
  ended (`DELETE`) on log off, user switch and exit. A locked screen keeps it.
- The API checks permissions on every request; the program still checks before it shows a control, so a user rarely meets a `403`.
- **Service work** (the program's own services that run without a person, such as the HL7 service) uses a service session of its own with
  only the permissions its configuration lists, never a person's.

### 3.6 Caches, signals and the security log

- **Cached tables** (preferences, definitions, providers, ...) in a routed area: the API's writes go through the same rules as the
  program's (proposal 5.5), signals to other workstations included, so the program's cache refresh keeps working. In the end state the
  program listens to `GET /api/v1/events` (Server-Sent Events) instead of polling the signal table; until then both work.
- **The security log:** the API writes its entries under the real user (proposal 6.3). For a routed write the adapter does not also write
  the entry the business method wrote, so nothing is logged twice; entries for what happens only in the program (opening a window, printing)
  stay the program's. Each area's package lists which entries move.

### 3.7 The Workflow window and its alerts

Owner, 2026-11-29 (the Architecture decisions log): "Open PMS Windows app would also show what workflow is on and settings associated with
them." The API's workflow part runs the practice's automation (appointment reminders, recalls, follow-up sequences, staff lists, the call
report, the missed-call follow-up); after the cut-over this window is where the practice turns it on, so it is on the critical path for
reminders. **Workflow** (Manage menu), through the API's `workflow` operations, with Workflow Setup (changing a job's acting user needs
Security Admin, as the API requires):

- **Jobs:** every job with its type (`/workflow/jobtypes`), on or off, and its settings: templates, timing (for example reminders 72, 24 and
  2 hours before), task lists, the acting user (`/workflow/jobs`); add, change, delete; turn a job on or off. A job's settings are
  generated from its type's schema in the pinned specification, as 3.10's sections are.
- **Preview:** what a job would send now, to whom, with which template (`/workflow/jobs/{JobNum}/Preview`), before it is turned on; and
  **Run now** (`.../Run`).
- **Templates:** the message templates jobs use, with a preview (`/workflow/templates`).
- **Settings:** the workflow part's own: quiet hours for automated texts (today 8 PM to 8 AM), the delay before an unacknowledged alert is
  raised again, the practice calendar and sending limits (`/workflow/settings`, `/workflow/calendar`, `/workflow/sending`; owner, CLAUDE.md
  "Behaviour values are settings, edited in Open PMS").
- **Runs and history:** recent runs with their items and outcome, cancel a run in progress (`/workflow/runs`); a patient's history of
  automated messages (`/workflow/history`), also reachable from the patient.
- **Alerts:** the API's open alerts (`/workflow/alerts`): when, what failed (a reminder job, a payer site an adapter can no longer use, a
  reply that failed checks) and the API's suggested action, as they are raised (the event stream). Every user sees the Alerts tab and the
  count on the main toolbar; a user with Workflow Setup acknowledges or resolves one (it closes for everyone) or opens the setup it points
  to (owner, 2026-11-29: "All see, Setup acknowledges").

The API is adding operations to turn a job on or off and to preview it as staff would see it (the API's session, 2026-11-29); their final
names go here when they are on the specification's main branch. It needs no routed area (it is API-owned data).

### 3.8 Front Desk Devices

Owner, 2026-11-29 (the Architecture decisions log): shared-device setup and staff PINs for the shared devices belong in the program, not in the CRM's web page:
"This should be in openPMS windows app. Crm webpage is only for crm function only." Moving the CRM, the website and the tablets onto the
API waits for it ("Wait for the Windows app"), so this window and the API connection it needs (API-0) are on that cut-over's critical
path. It is API-owned data (the API's `frontdesk` part, `openapi/frontdesk.yaml`), so it fits "new features first".

A window, **Front Desk Devices** (Setup, Security Admin), through the API's `frontdesk` operations:

- **Devices:** the list (`GET /frontdesk/devices`): name, clinic, roles, last seen, locked or not; rename or change a device's clinic and
  roles (`PUT /frontdesk/devices/{DeviceNum}`); revoke one, which ends its tokens and sessions at once (`.../Revoke`); lift a lock
  (`.../Unlock`).
- **Enrolling a tablet:** **New device** issues a one-time enroll code (`POST /frontdesk/devices/EnrollCodes`) and shows it, with its
  expiry, large enough to type on the tablet; the tablet enrolls itself with it (`POST /frontdesk/devices/Enroll`, the tablet's call, not
  the program's).
- **Settings:** session timeouts, lockout rules and device settings (`GET`/`PUT /frontdesk/settings`).
- **PINs:** who has a shared-device PIN, never the PINs (`GET /frontdesk/pins`); disable one, which ends that person's device sessions
  (`.../Disable`); open device sessions (`GET /frontdesk/sessions`).
- **My PIN for the shared devices:** the tablets are not anyone's own (owner, 2026-11-29: "Tablet doesn't belong to each staff. The are a
  couple for the whole practice to use."): a staff PIN belongs to the person and opens a session for them on every shared device.
- **PINs are assigned, never chosen** (owner, 2026-11-29, the Architecture decisions log): a person who chose a PIN could learn another's
  from "PIN in use", so the API generates a random, unique 6-digit PIN and returns it once. The program shows it once, in a window that says
  to memorise it and that it will not be shown again; it is never stored, logged or copied to the clipboard by the program.
- **Get a new PIN** (owner, 2026-11-29: "have a way for staff to get new pin if they forget it in openpms windows app"): the User menu's
  **Get a new PIN for the shared devices**, for the signed-in user; no old PIN and no administrator needed (their sign-in to the program is
  the proof). The new PIN is shown once, the old one stops working at once and the person's open sessions on shared devices end. A user with
  Security Admin can also get a new PIN for another staff member in Front Desk Devices, shown once to that administrator.
- **Not here:** the front desk time clock, which the API does not offer (the Architecture decisions log, 2026-11-29); staff clock in and out
  in the program's own time clock.

**The API's operations for it** are being renamed by the API's session (2026-11-29): a generate operation for the caller's own PIN (likely
`POST /frontdesk/pins/Me/New`, no Security Admin, staff PINs only, logged), one for another user's (Security Admin), and
`GET /frontdesk/pins/Me` (whether the user has a PIN and when it was issued, never the PIN). The final names go here when they are on the
specification's main branch.

### 3.9 Setup

**Setup > OpenPMS API** (Security Admin): the address (the certificate is the database's, 3.4), **Test** (opens a connection, shows the server's
name, version and practice time zone from capabilities, and which of this build's areas it serves), and one switch per area, enabled only
when this build has it and the server serves it. Off for every area by default; with no address set the program behaves exactly as today.

### 3.10 Practice settings kept by the API

Owner, 2026-11-29 (CLAUDE.md, "Behaviour values are settings, edited in Open PMS"): "The 8 PM–8 AM setting should be extracted as settings in
openPMS. Apply this type of extraction in the future too." A value that shapes how the practice runs is a setting, changed in the program's
Setup and kept by the component that owns it. The API's are kept by the API and changed through its settings operations; the program edits
them, it does not copy them into its own preferences. The workflow part's settings are in the Workflow window (3.7), the shared devices'
in Front Desk Devices (3.8); this section holds the other parts'.

**Setup > OpenPMS API > Practice settings** (Security Admin, or the API's own permission for each part), one section per part the server
serves (capabilities), each read and saved with its `ETag` (a change saved first elsewhere is refused with a message, 3.3):

| Section | API | What it holds (as the API defines it) |
|---|---|---|
| Forms | `GET`/`PUT /forms/settings`, `/forms/rules` | which forms and consents are due and when |
| Online scheduling | `/scheduling/rules` | booking rules: what can be booked, lead times, limits |
| Patient self-service | `GET`/`PUT /patient/settings` | what patients may see and do themselves |

- **Generated from the specification:** each section's fields come from the part's settings schema in the pinned specification (API-0's
  generated types): its labels, units, limits and defaults. A field the program does not know yet (a newer server) is shown read-only with
  its name, never dropped on save.
- **Times are the practice's:** hours are shown and entered in the practice's time zone from capabilities (3.9), never the workstation's.
- **Only the parts the server serves** appear; with no API configured the window is not shown.

## 4. What changes for an office

None until it sets up an API server and turns an area on. Then, for that area: the same screens; an edit someone else saved first is
refused with a message instead of overwritten; the area waits for the API when it is down. Everything else is unchanged.

## 5. The end state

When every area that touches patient data is routed, workstations need the database only for what is left: the caches and the reports
that run their own SQL. Those move last (the API's analytics part serves the reports; its core resources the cached tables). Then the workstation has no
database account at all, and the shared account the owner accepted on 2026-11-28 ("Every workstation holds the shared database account:
this is fine") is no longer needed. Not designed here in more detail: it depends on the API's coverage then.

## 6. Security by obscurity

The design follows the rule (CLAUDE.md, "Security"): the office's workstations are identified by their shared certificate, whose key is in
each one's key store and not exportable, people by the program's own sign-in, and permissions are checked by the server. Nothing depends on the client being unmodified: a changed program
can still call only what its user may. It removes item 10 of the roadmap's inventory ("Permissions checked only in the client") area by
area, and, in the end state, items 1 to 6 (stored credentials on the workstation).

## 7. Tests

- **A fake API server** in the tests (Kestrel in the test process, with test certificates made at run time): capabilities, sessions,
  `ETag`/`412`, `Idempotency-Key` replays, problem details, the server going away; the adapters run against it with scratch databases.
- **Mapping tests** per adapter: every field of the table type to the API's type and back, sentinels to `null`, local times to offsets.
- **Coverage test** per area: every method that writes the area's tables has a route (3.2).
- **Rules:** a routed area never writes the database (a test connection that refuses writes to the area's tables); the program talks to
  no host but the configured one (`NoHqTests`); no password in any request; an untrusted server certificate is refused.
- **Contract:** against the reference implementation when it is available to the tests, the same adapter suite runs against the real
  server.

## 8. Packages

| Package | What | Needs |
|---|---|---|
| API-0 | The plumbing, no area routed: settings and Setup window (address, Test; the certificate is the database's), the `HttpClient`, sessions, capabilities, problem details, the generated client, the fake server for tests | the specification's first released version |
| API-1 | Front Desk Devices (3.8): devices, enroll codes, settings, PINs, and Get a new PIN for the shared devices (assigned by the API, shown once). On the critical path of moving the CRM, the website and the tablets onto the API | API-0; the API's `frontdesk` part, and its operations for a new PIN (3.8) |
| API-2 | Workflow (3.7): jobs on or off with their settings, preview and run now, templates, the workflow settings (quiet hours, alert delay, calendar, sending), runs and history, alerts with the toolbar count and the event stream. On the critical path for reminders after the cut-over | API-0; the API's `workflow` part, and its operations to turn a job on or off and preview it |
| API-SET | Practice settings kept by the API (3.10): Setup > OpenPMS API > Practice settings for forms, online scheduling and patient self-service, generated from their settings schemas | API-0; the API's settings operations |
| API-3 | The communication views the CRM needs (contacts, call log, texts, inbox), API-owned data, no table moves; the CRM design builds on it | API-0; the CRM design |
| API-4 onward, new features | The other features built on the API, its data its own from the start (for example its analytics, scheduling, forms and patient parts as the program gets screens for them), one per package, before any table moves | API-0 and the API part each needs |
| Table moves, after the new features | One area of existing tables per package, in the proposal's order unless the owner changes it when the first is planned: patients, appointments, documents (metadata; files stay in the file store), forms; then insurance and claims with the clearinghouse; then the rest. Each: adapters, the area's preference, its coverage test, its security log entries, a how-to | API-0 and the API's coverage of the area |

Order: new features first, then the table moves (owner, 2026-11-29, section 1). Each package gets its design section first, as every package does.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The program's API mode":

1. **Routing switch:** "Office-wide switch": an administrator turns each area on when the server serves it (3.1).
2. **The API down:** "Unavailable until back": no fallback to the database (3.3).
3. **Edits saved first elsewhere:** "Refuse with a message" (3.3).
4. **Workflow alerts:** "All see, Setup acknowledges" (3.7).
5. **Workstation certificates:** "All work stations share the same cert. Same as for db cert": the database's shared client certificate
   (3.4).
