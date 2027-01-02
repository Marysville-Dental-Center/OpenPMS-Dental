# The program's API mode: using the OpenPMS API

Owner decisions of 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "The OpenPMS API"): "our
plan today will replace the prior The Middle Tier plan"; the server component the program talks to is the OpenPMS API, specified in the
[OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) repository (its
[proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md), section 8, and its decisions log). This
document designs the program's side: how the client moves onto the API, area by area, without a rewrite and without changing a screen.

> **Status: carried out. Since version 1.0 the program works only through the OpenPMS API: every area is saved and read through it ([api-migration.md](api-migration.md), [api-reads.md](api-reads.md)), and it has no
> other mode at a practice.** This is the design; the owner answered its five questions on 2026-11-29 (section 9). Built by 2026-12-11: API-0, the plumbing (3.11,
> [port note](../port-notes/API-0.md)); API-0b, the address configured like the database connection (3.9, [port note](../port-notes/API-0b.md));
> API-1, Front Desk Devices (3.8, [port note](../port-notes/API-1.md)); API-2, the Workflow window (3.7, [port note](../port-notes/API-2.md));
> API-PIN2 (3.12, [port note](../port-notes/API-PIN2.md)); API-SET-1 to API-SET-3, the practice settings kept by the API (3.10,
> [port note API-SET-1](../port-notes/API-SET-1.md)); MAINT-API-1 and MAINT-API-2, routine maintenance routed with its release
> ([port note](../port-notes/MAINT-API-2.md)); and API-EVENTS, the event stream ([port note](../port-notes/API-EVENTS.md)). Packages in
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
4. **People sign in to the program, never to the API**, and no password reaches it (the salted hash of a new Open PMS password only to be stored; owner, 2026-12-23): the program, a client registered to
   authenticate its users, opens a session for the person it signed in (CLAUDE.md, "Identity and permissions").
5. **Permissions are checked by the API on every request**, from the program's own permission model in the practice database; the program
   only hides what a user cannot do.
6. **The end state:** workstations hold a certificate instead of database credentials, and only the API connects to the database.
7. **Workflow in the program** (owner, 2026-11-28: "have UI in openPMS to show workflow failed. so staff know"; 2026-11-29: "Open PMS
   Windows app would also show what workflow is on and settings associated with them"): the API's jobs, their settings and their alerts (3.7).
8. **Front Desk Devices in the program** (owner, 2026-11-29: "This should be in openPMS windows app. Crm webpage is only for crm function
   only."): enrolling and managing the practice's shared devices (a few tablets the whole practice uses) and each staff member's PIN for them (3.8).
9. **Nothing phones home.** The API runs on the practice's own server; the program talks only to the address the office configures. An
   area moved to the API needs it from the release that moves it (owner, 2026-12-05, 3.1); the API's own features stay off until the
   office sets the API up.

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

An area is **routed** when this build has its adapters (section 3.2): the release that moves an area routes it on every computer, with
no setting or switch (owner, 2026-12-05: "When something is moved from db to API. it's auto switched at next release. No need for extra
configuration."). The area then needs the API: a computer without an API address, like a server that does not serve it, finds the area
unavailable, never direct ("Every computer, API required"). This replaces the office-wide switch of 2026-11-29 (a fork-only preference
`ApiAreaRouted<Area>` set in Setup), which MAINT-API-1 built and MAINT-API-2 removed before any release carried it.

The server's capabilities never make a routed area direct again. **Served** means: the server's `GET /api/v1/capabilities` lists, in a part
that is not turned off (`Enabled` not `false`), a resource with every `operationId` the area's adapters use (a resource that lists no
`Operations` serves none), at an `x-since` this build supports, and, for an area that names a feature (`ApiRouting.GetFeature`: `EmailArea`
on `/emailmessages`, `CommOptOutArea` on `/patients`, OS-EMAIL; `RecallsArea` on `/recalls`, SP-RECALL), that feature listed on its resource, so an API that lists the operations before
it keeps the whole area is not taken for one that does. The API is updated to a release that serves an area before the computers
get the release that routes it; after sign-in the program reads the capabilities, and a routed area the server does not serve (or cannot be asked, the API down) is **unavailable**
with a message, like an area whose server is down (3.3): never a second writer. The same check serves the API-owned features (Front Desk
Devices, Workflow Alerts), which have no `ApiArea` (`ApiRouting.IsServed(capabilities, operationIds)`).

Every computer of a database routes the same areas, because of the one-writer rule: if one workstation wrote appointments through the API
and another straight to the database, the table would have two writers. So the release that routes an area carries a fork schema step
(`ApiRouting.GetStepLevel`): once a computer on that release has applied it, or the API has at deploy, a computer still on an earlier
release finds the level unknown and stops at the version guard, asking for the newer release, as for any database a build is too old for.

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
- **Generated types, hand-written transport and mapping.** The request and response types are generated from the specification's
  OpenAPI 3.1 files, pinned to a released version of the specification (a generated, checked-in file, rebuilt by a script, as the CRUD is);
  the HTTP calls go through one hand-written synchronous transport (3.3). Until the specification has its first tagged release, API-0
  pins a commit of its `main` (3.11). The adapter maps between the generated types and the program's table types: the API's `null` to the
  schema's sentinels (`0001-01-01`, `0`) and back, the API's offset times to the practice's local wall-clock time, enum names to values.
  The mapping is the code to review and test.
- **How the types are generated (decision of API-0, 2026-11-29).** A script, `tools/api-client/generate_api_client.py` (Python with PyYAML,
  the same tools the specification's own repository uses), reads the specification's bundle (`dist/openapi.yaml`) at the pinned commit,
  downloaded from GitHub by that commit and refused unless its SHA-256 is the one recorded beside the pin, or read from a local file. It
  writes one file, `OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs`: plain C# 8 classes with `[JsonPropertyName]` for the operations
  listed in `tools/api-client/operations.txt` and the schemas they reach (`allOf` flattened, inline objects named after their parent),
  enums kept as strings (the specification adds enum values within `v1`, so an unknown value must not fail), and a table of those operations
  (method, path, whether they need a token, take `Idempotency-Key` or require `If-Match` (from their parameters, so `x-no-if-match` and
  `x-no-idempotency` are honoured), `x-since`, and `x-permission`). Each package adds the operations it uses to the list and
  regenerates; nothing else in the file is edited by hand. Its output is deterministic, so a regeneration at the same pin changes nothing.
  From a second list, `rows.txt`, the script writes `ApiRowTables.g.cs`, the description of plain tables' rows ([api-rows.md](api-rows.md)),
  and `ApiRowFilters.g.cs`, the filters of their lists ([api-reads.md](api-reads.md), section 3.2).
  Why not an OpenAPI client generator: Kiota emits asynchronous clients only, and NSwag's synchronous methods block on its asynchronous
  ones (sync over async, which CLAUDE.md forbids on the UI thread); both bring their own runtime libraries, and both would need path filters
  kept in step with the list to avoid generating the bundle's 1,929 operations. The business methods are synchronous and may not block on a
  task (3.3), so the calls would need a hand-written synchronous layer anyway. Serialization is `System.Text.Json`, in the framework, with one shared
  read-only set of options; its source generator needs C# 9, and the business library stays at C# 8, so the reflection serializer is used
  (no new dependency). The descriptions of the specification are not copied: the file carries names, types and the pin.
- **Licence (decision of API-0, 2026-11-29; changed on 2026-12-05).** The specification is published under the GNU AGPL version 3 or later
  (its `info.license`, `AGPL-3.0-or-later`, since the owner's decision of 2026-12-05; GPL-3.0-only before). This repository's own code is under
  the same licence, and Open Dental's code in it keeps the GPL version 2 or later, conveyed in the program under the GPL version 3, which
  combines with the AGPL (NOTICE). So the generated file is included and says in its header that it is AGPL-3.0-or-later and derived from
  the specification at the pinned commit; NOTICE names it. Its licence follows the specification's owner, the same organisation as this
  repository's, so a pin at a commit from before the change does not keep the file under GPL-3.0-only.
  No copy of the specification itself is committed, following the owner's rule of 2026-11-29 "Declare dependencies, never copy their
  source": the script fetches the pinned bundle by commit at generation time and refuses it unless its SHA-256 is the pinned one; PyYAML is
  installed with pip where the script runs, never committed; no generator's or library's source is in the repository. What is committed is
  the generated file only, the output of this repository's own script; because it is derived from the specification's schemas it keeps the
  specification's licence. The release's source archive holds the generated file and the script with its pin; the pinned bundle is public
  at that commit.
- **No by-name dispatch:** nothing takes a method name or a type name from the wire, and the API never runs a method it was named. Every
  route is code a reviewer can read.
- **Which methods an area covers** is part of its package: every method that writes its tables (a test lists the area's tables and fails
  when a method that writes one has no route), and the reads the screens use. A read the API does not serve yet may stay direct during the
  transition; a write never does.

### 3.3 Calls

- **Synchronous, like the database calls they replace:** business methods are synchronous and screens call them on the UI thread, as they
  call the database. Adapters use `HttpClient.Send` (synchronous), never a task blocked with `.Result` or `.Wait()` (CLAUDE.md, "C#").
  Long operations stay where they are today (progress windows, background threads). The body is written and the answer read synchronously
  too (`HttpContent.ReadAsStream`), so this way never waits for a task; a window that must stay responsive while it waits (Setup's
  **Test**) runs the synchronous call on a background thread and awaits that thread, never blocking its own.
- **And awaited** ([api-reads.md](api-reads.md), piece G1): `SendAsync`, of the transport and of the session, is the same call for a window that goes on answering
  meanwhile. Both ways are one piece of code: checks, keys, the retry, time limits, cancelling, failures, the token and its refresh cannot differ.
- **One transport (decision of API-0).** `ApiTransport` (in `OpenPmsDentalBusiness/Api/`) is the only code that sends a request: it adds
  the bearer token, a new `Idempotency-Key` to every call whose operation takes one (the generated table's flag; kept for that call's
  retry), `If-Match` where the caller passes an `ETag` (required where the operation's table entry says so, from its parameters, so an
  operation marked `x-no-if-match` such as `revokeAuthSession` needs none; a call without a required one is refused before anything is
  sent), serializes the body, reads the answer, keeps its `ETag`, `Idempotent-Replayed` and `Date`, and turns every failure into an
  `ApiException` (below). A success answer must be `application/json` (its media type, parameters such as `charset` ignored), or empty
  where the operation answers with no body (`204`); a failure is read as problem details when it is `application/problem+json` or
  `application/json`. An operation whose specification answers a failure status with its own schema (`getHealth`'s `503` with a
  `SystemHealth`) lets the caller accept that status as an answer. At most 16 MB (decompression is off, so that is what arrives); anything
  else is refused as a whole, with the reason in the log.
- **One `HttpClient` per process** with a `SocketsHttpHandler`: TLS 1.3, the workstation's certificate (3.4), connection reuse, a timeout
  per call (30 seconds; longer only where an area needs it), 10 seconds to connect (a connection that is not made in time is the API not available, like any other request that ends without an answer; only the caller's own cancel stays a cancel). HTTP/1.1 exactly (the synchronous `HttpClient.Send`
  supports no other version). No proxy (the API is on the practice network), no automatic redirects, no cookies, no decompression. TLS 1.3
  only, as the task of API-0 says: on Windows that is Windows 11 or Windows Server 2022 and later, so the API mode needs them (the database
  connection still allows TLS 1.2); the Test button says so when the handshake fails. Setup's **Test** has its own short-lived client for
  the address as typed, disposed after it.
- **Retries** only where they are safe: `GET`, and a call with an `Idempotency-Key` (every create the program sends carries one, so a retry
  after a lost answer cannot create twice; so does a `PUT` whose operation takes one, as a list saved whole does). Never for any other `PUT` or for `DELETE`. API-0 retries once, at once, only when the
  connection failed or broke before an answer, never after a time-out (that would double the wait) and never the sign-out at log off; an
  answer (`503` and `429` included) is never retried by the transport, which never sleeps. Never repeated either, whatever the call says, is an operation with a key that asks somebody outside the practice anew each time
  (`ApiOperation.IsNeverRepeated`, the generator's `NEVER_REPEATED`): a query to a state's prescription monitoring service, a vendor's page or design, the test of an account outside.
- **A record that someone else is saving** (`409` `record_busy`: the API waited for the other save, and wrote nothing) is treated like a `503`, in one place (`ApiException.IsRecordBusy`, `ApiKeptSaves`), also when
  staff's window or a job knows nothing of the code. The window stays as it is and shows `Someone else is saving this right now. Nothing was saved. Please try again.` Save pressed again sends the same request with the same
  `Idempotency-Key`; one that was changed meanwhile gets a new key, since nothing was written with the old one. What the program sends again by itself after a `503` (a punch, an image, a commlog kept on the computer) it
  sends again after this too, in the background as before. A `412` is not touched by it. Some have rules or words of their own: a claim batch and the other calls of Legacy Open Dental claims, where an earlier try may have
  been taken ([legacy-claims-sending.md](legacy-claims-sending.md)); a split of a claim that a procedure has left, and fees that a fee tool is changing (`HasOwnBusyText`); and an answer about many patients, which lists it
  for one of them.
- **Failing fast** ([performance-fixes.md](performance-fixes.md), 2.1): the transport notes every call that ends without an answer (no
  connection, a time-out, the answer stopped) in the connection's `ApiFailFast`, and every answer, an error status included, as success.
  While the API is marked failing, a routed area's calls fail at once with the message below instead of each waiting for its time-out, and
  one background check (`getHealth`, the connect time-out, no retry; never on the caller's thread, never two at once) runs every 30 seconds
  until the API answers; any answer ends the failing state.
- **Concurrency:** the API requires `If-Match` on `PUT` and `DELETE` (unless the operation says otherwise) and answers `412` when the object
  changed. Only single-object answers carry an `ETag` (the specification's guide, "Reading"); objects in a list have none, so an adapter
  that edits an object from a list reads it alone first (`GET` by its ID) when the window opens, and keeps that `ETag`. The `ETag`s are kept
  in the connection's `ApiETags` (by resource path, at most 10,000, the oldest forgotten first), not in a static of the adapter, and
  forgotten at log off and user switch. On `412` the user sees "This appointment was changed on another computer. Close it and open it
  again to see the change." Today the last save wins silently; in a routed area it no longer does (owner, 2026-11-29: "Refuse with a
  message").
- **Errors:** `application/problem+json`. A `403` that a permission would have opened names it (`Permissions`, any one of which would have been
  enough; specification `22412eaef`), whatever its code, and becomes "Not authorized for <permission>". A request may need another permission than
  its operation lists, by what it is about: a stopped save of a deposit, a document by where it comes from. With `DateLimit`, or the code
  `date_limit`, the user has the permission, but not for records this old: the program's "Date limitation." follows (the day is not shown, as in
  the program). A code that says more keeps its words before that (a fee, where a program link's secret goes). `Permissions` is untrusted: 20 at most are
  looked at, and only exact names that the program knows are shown. Without it, `not_granted` gets the permission of the operation's
  `x-permission`, carried in the generated table, because an older API doesn't name one; for any other `403` no permission would have been enough
  (`clinic_restricted`, `not_yours`), and staff read the problem's `title` and `detail`;
  `409`/`422` become the problem's own `title`; any other failure an `ApiException` with the request ID, logged with context, never with
  patient data. A `403` with `client_not_trusted_for_users` says the API has not registered this computer's certificate as a workstation
  client (Setup shows the certificate's SHA-256 fingerprint, which the API registers).
  **`409 save_in_doubt` is no refusal:** the API can't say whether it saved. The message is the program's, by the kind of operation, and says where to look first ("The e-mail may have been sent. Look at
  the patient's sent e-mails before you send it again."; `ApiException.GetInDoubtText`). No window says "not saved" then (`IsMaybeSaved`, as for an answer that can't be read), and nothing is sent again
  by itself.
- **What staff read when the API has no words of its own** (`ApiException.GetStatusText`, `GetNotAvailableText`): for no answer and for `502`, `503` and `504` `The OpenPMS API is not available right now. Please try
  again in a minute.`; for any other server error `The OpenPMS API had an error. Please try again; if it stays, tell your administrator:` and one last line with the operation, the status and the request's number. A
  problem's `title` is shown as it is, and so is what has to be set right on this computer or the server (its name is not found, a certificate is refused). The log keeps how it failed. A screen that keeps trying by itself, or has a button for it, says it without "Please try again"
  (`GetNoticeText`).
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
  the host, as for the database over the network (owner decision Q5 of 2026-11-02). No "accept any certificate" switch. The chain is
  built with the office CA as its only trust anchor (the Windows root store plays no part), the certificate must be valid now and allow
  server authentication, and its name must match the configured host. Revocation is not checked, as for the database connection: the
  office CA publishes no revocation list the workstation can reach.
- The API's address and port are kept in the workstation's connection settings beside the database's (`FreeDentalConfig.xml`, element
  `OpenPmsApi`, child `Address`, `host` or `host:port`, port 443 when none; always HTTPS, base path `/api/v1`); no secret is stored (the
  private key stays in the certificate store). The program folder of an installed program is administrator-only and the program never
  rewrites that file in direct mode (db-connection-security), so the Setup window saves the address through the connection settings tool,
  run as an administrator: `OpenPmsDentalDbSettings.exe /silent /apiaddress=<host[:port]>`, or `/silent /apioff` to remove it. Those switches
  go with no other switch (no `/log=`: the elevated tool would append to a path a user chose); they take their own save path, which changes
  only that element (not `ApplyOrThrow`, which checks the database settings and removes `ConnectionString` and `ServerConnection`), with
  the same atomic replace and the same reset of the file's rights. The program starts the tool by its full path in the program folder
  (shell execute, `runas`), waits for it on a background thread, says so when the user cancels the Windows prompt (a Security Admin of
  the program need not be a Windows administrator, so the prompt may ask for an administrator's password), and maps its exit code to a
  message. This widens the tool's scope beyond the database connection (owner decision Q7, db-connection-security section 4): an owner
  question (section 9, question 8). Since API-0b (3.9) the program has no such window and never starts the tool: the address is set on
  the setup package's connection page and in the tool's window, and the silent switches also take `/log=`. The address never comes from the
  command line of the program. The places where the program itself
  rewrites the file (Choose Database in a Debug build, and the Middle Tier client's settings, `CentralConnections.TrySaveConnectionSettings`)
  read the element first and write it back.
- **The address belongs to one practice's API.** A workstation can open another database (Choose Database in a Debug build, the
  command-line switches), and would then send that database's `UserNum`s to the configured API. The capabilities name no practice or
  database, so API-0 cannot check that they belong together: a question for the API's session (a practice or database identity in
  `GET /capabilities`, compared with one the fork keeps in its own table) before the first area is routed.

### 3.5 Sessions and permissions

- After the program signs a user in as today (its own password check, unchanged), it opens an API session:
  `POST /api/v1/auth/sessions` with `Method: Client` and the user's `UserNum`, over mutual TLS. The API trusts the workstation's
  certificate, registered as a client that authenticates its users (`AuthenticatesUsers`), and no password is sent.
- The access token is opaque and bound to the certificate (RFC 8705, the certificate the workstations share); it is held in memory only,
  refreshed (`POST /auth/sessions/Refresh`; the refresh token is rotated) and ended (`POST /auth/sessions/SignOut`, the specification's
  sign-out of the token's own session) on log off, user switch and exit. A locked screen keeps it.
- **Refresh is lazy and single:** only when a request is about to be sent and the access token expires within a minute, never on a timer
  (a timer would keep an idle session alive past the practice's log-off-after-inactivity, which the API applies to the session). One lock
  in `ApiSession` lets one thread refresh while the others wait for its tokens: a refresh token used twice ends the whole session. A
  refresh lost on the wire is retried with the same `Idempotency-Key`, so the server replays its answer rather than seeing a reuse. The
  expiry is counted on the workstation's own clock (`TimeProvider`): the lifetime the answer gives (`AccessTokenExpiresAt` minus the
  answer's `Date`, or minus the time received when there is no `Date`) from when the answer arrived, so a workstation clock that differs
  from the server's does not matter.
- **A `401`** refreshes once and sends the call again. If the refresh is refused too, the session has ended. **Since API-RECONNECT (3.13;
  owner, 2026-12-13: "crm needs program restart for api connection. Can you reconnect automatically?")** the program tells how from its own
  clock: a session past its 12 hours (`ExpiresAt`) or idle past the practice's time-out (`IdleTimeout`) **timed out**, and the program opens
  a new session for the same signed-in user at the user's next activity ("The connection to the OpenPMS API timed out; it reconnects when
  you use the program."); a session the API ended before its time (revoked, signed out elsewhere, a reused refresh token, the client
  revoked, the user hidden or locked) stays ended for the sign-in: "The OpenPMS API session has ended. Log off and sign in again." A
  revocation is never undone. (Before API-RECONNECT every end was final for the sign-in.)
- **Sign-out** refreshes first when the access token has expired (`SignOut` needs a valid token), is never retried, and waits at most 3
  seconds, so log off and exit do not wait long for an API that is down; a sign-out that fails is logged, the tokens are forgotten anyway,
  and the API ends the session by inactivity. The program writes its own log-on and log-off entries and never asks the API to
  (`createAuthSession`'s `LogSignIn`, which it never sends); since API-PIN2's pin (3.12) the API writes a log-off entry only for a session
  it logged on itself, so a sign-out leaves one entry, the program's. Setup's **Test** ends its own session with
  `DELETE /auth/sessions/{SessionNum}` (`revokeAuthSession`), which writes no log-off entry.
- `AuthMethod` says how the program signed the user in: `Password` for its own sign-in, `OperatingSystem` for the Windows sign-in
  (`DomainLoginEnabled`). `SessionName` is the computer's name, as `computerpref` has it; `LogComputerName` the one the Audit Trail
  has, two on a remote desktop; `LogSource` `None`: what is done in the session is logged as the program logs it itself (3.4); `LogCulture` and `LogFormat` how this
  computer writes dates and amounts (`ApiLogFormats`: the culture with the program's short date and what the user set in Windows; sent always, en-US too); `ClientVersion` the program's
  version, as in its heartbeat, by which the API knows for each session what it leaves to the program (sent always; server 1.0.0 leaves it aside). `ClinicNum` is the clinic the program works
  in when clinics are on; a later clinic change needs a new session, which the first package that routes an area with clinic data designs.
- **When the session opens:** at sign-in, on every computer with an API address (the owner, 2026-12-10: "Yes, at sign-in
  (Recommended)"; [API-EVENTS](../port-notes/API-EVENTS.md)), so that the event stream runs from the start. It is opened off the UI
  thread, so sign-in never waits for the API; the session's idle rule is unchanged, and the stream closes while the user is idle.
- The API checks permissions on every request; the program still checks before it shows a control, so a user rarely meets a `403`.
- **Service work** (a service of the program that runs without a person; the HL7 service is none: it stops, and the API exchanges the messages itself,
  [api-hl7.md](api-hl7.md)) uses a service session of its own with
  only the permissions its configuration lists, never a person's. The specification has no operation yet by which a service principal gets
  its token (`createAuthSession` is for clients that sign people in): a question for the API's session before such a service is routed.

### 3.6 Caches, signals and the security log

- **Cached tables** (preferences, definitions, providers, ...) in a routed area: the API's writes go through the same rules as the
  program's (proposal 5.5), signals to other workstations included, so the program's cache refresh keeps working. In the end state the
  program listens to `GET /api/v1/events` (Server-Sent Events) instead of polling the signal table; until then both work.
- **The event stream** (API-EVENTS, [clearinghouse-followups.md](clearinghouse-followups.md) section 7): since API-EVENTS the program
  reads `GET /api/v1/events` (`streamEvents`) whenever the API serves it: one stream per sign-in (`ApiEventStream`, kept beside the
  session by `ApiConnection.GetEvents` and ended with it), `Types` the union of what is subscribed, resumed with `Last-Event-ID`, closed
  while the user is inactive (3.5) and reopened at the next input. The transport's streaming call (`ApiTransport.OpenEventStreamAsync`)
  uses the same TLS, certificate and token as every call, reads line by line with a read timeout of 45 seconds and no overall limit, and
  refuses as a whole a line over 64 KiB or an event that is not a `SystemEvent`. Subscribers so far: Claims
  to Send, Clearinghouse Payers and the API's alerts in Alerts (n) (ALERTS-ONE); the signal table's polling and every timer stay as the fallback.
- **The security log:** the API writes its entries under the real user (proposal 6.3). For a routed write the adapter does not also write
  the entry the business method wrote, so nothing is logged twice; entries for what happens only in the program (opening a window, printing)
  stay the program's. Each area's package lists which entries move.

### 3.7 The Workflow window and its alerts

Owner, 2026-11-29 (the Architecture decisions log): "Open PMS Windows app would also show what workflow is on and settings associated with
them." The API's workflow part runs the practice's automation (appointment reminders, recalls, follow-up sequences, staff lists, the call
report, the missed-call follow-up); after the cut-over this window is where the practice turns it on, so it is on the critical path for
reminders. **Workflow** (its daily part from the Manage module's Workflow button, its setup part from Setup > Manage > Workflow; UI-ORG-1,
3.7.1), through the API's `workflow` operations, with Workflow Setup (changing a job's acting user needs
Security Admin, as the API requires):

- **Jobs:** every job with its type (`/workflow/jobtypes`), on or off, and its settings: templates, timing (for example reminders 72, 24 and
  2 hours before), task lists, the acting user (`/workflow/jobs`); add, change, delete; turn a job on or off. A job's settings are
  generated from the `SettingsSchema` its type publishes (read from the server at run time, 3.7.1).
- **Preview:** what a job would send now, to whom, with which template (`/workflow/jobs/{JobNum}/Preview`), before it is turned on; and
  **Run now** (`.../Run`).
- **Templates:** the message templates jobs use, with a preview (`/workflow/templates`).
- **Settings:** the workflow part's own: the quiet hours for automated texts (the calendar; 8 PM to 8 AM until changed), the staff task
  filed for an alert left unacknowledged (its delay and task list), and sending: the global send switch and the test allowlist
  (`/workflow/settings`, `/workflow/calendar`, `/workflow/sending`; owner, CLAUDE.md "Behaviour values are settings, edited in Open PMS").
- **Runs and history:** recent runs with their items and outcome, cancel a run in progress (`/workflow/runs`); a patient's history of
  automated messages (`/workflow/history`), also reachable from the patient.
- **Alerts:** the API's open alerts (`/workflow/alerts`): when, what failed (a reminder job, a payer site an adapter can no longer use, a
  reply that failed checks) and the API's suggested action (polled in API-2; the event stream later, 3.7.1). Every user sees them in the
  **Alerts** window, counted in **Alerts (n)** (ALERTS-ONE, 3.7.1; until then a tab of this window with its own toolbar count); a user with
  Workflow Setup acknowledges or resolves one (it closes for everyone), and anyone opens what it points to (owner, 2026-11-29: "All see,
  Setup acknowledges").

A job is turned on or off with `Enabled` in `updateWorkflowJob` (`false` pauses it) and previewed with `previewWorkflowJob`; both are on the
specification's main branch. It needs no routed area (it is API-owned data).

#### 3.7.1 API-2: the design

**The pin and the operations.** API-2 pins the specification's `main` at commit `2ef99f91d30a560b5554b8a77d706e0b0d824ec5` (2026-11-29,
version `1.0.0-draft`, the bundle's SHA-256 in `tools/api-client/spec-pin.txt`), as API-0 did; a package that pins a later commit at the
same time (API-1) and API-2 meet in one regeneration at the merge. API-2 adds these 29 operations of `openapi/workflow.yaml`, all
`x-since: "1.0"`, to `tools/api-client/operations.txt`:

| Tab | Operations | `x-permission` (any one) |
|---|---|---|
| Jobs | `listWorkflowJobTypes`, `listWorkflowJobs`, `createWorkflowJob`, `getWorkflowJob`, `updateWorkflowJob`, `deleteWorkflowJob`, `previewWorkflowJob`, `runWorkflowJob` | `WorkflowSetup` |
| Templates | `listWorkflowTemplates`, `getWorkflowTemplate`, `previewWorkflowTemplate` (and `createWorkflowTemplate`, `updateWorkflowTemplate`, `deleteWorkflowTemplate`, `WorkflowSetup` only) | `WorkflowSetup`, `EmailSend`, `TextMessageSend` |
| Settings | `getWorkflowSettings`, `getWorkflowCalendar`, `getWorkflowSending` (anyone); `updateWorkflowSettings`, `updateWorkflowCalendar`, `updateWorkflowSending` | none to read; `WorkflowSetup` to change |
| Runs | `listWorkflowRuns`, `getWorkflowRun`, `cancelWorkflowRun`, `listWorkflowRunItems` | `WorkflowSetup` |
| History | `listWorkflowHistory` | `WorkflowSetup`, `FamilyModule` |
| Alerts (the Alerts window since ALERTS-ONE) | `listWorkflowAlerts`, `getWorkflowAlert` (anyone); `acknowledgeWorkflowAlert`, `resolveWorkflowAlert` | none to read; `WorkflowSetup` to act |

Two schema shapes of the workflow part are new to the generator, and API-2 teaches it both (its output for API-0's operations does not
change): `oneOf` of one schema and `{type: null}` (a trigger's `Schedule`, a step's `Channel`, an item's `Reason`) is that schema, nullable;
`allOf` of one schema that is not an object (`WorkflowJob.State`, `Availability`) is that schema's type, where the generator made an empty
class before. Bodies with no schema of their own (`runWorkflowJob`'s, `acknowledgeWorkflowAlert`'s, `resolveWorkflowAlert`'s `Note`) are
named after their operation, as API-0's are.

**Three additions to the plumbing** (3.3), each a few lines, nothing else changed: (1) a call's body may be a
`System.Text.Json.Nodes.JsonObject` for an operation that takes a body, and (2) an answer may be read as a `JsonObject` for an operation that
answers with one (`ApiTransport.CheckCall` relaxes its two type checks for exactly these). The first is needed because a partial update must
send an explicit `null` (clearing a job's acting user, its clinic, the alert task list), which the typed classes cannot (nulls are not
written, 3.11); the second keeps what this build does not know (a newer server's fields) for the workflow settings, the calendar and the
sending switch (a job's `Settings` is already a `JsonElement` in the generated `WorkflowJob`, so jobs are read typed). (3) `ApiException`
carries the problem's field errors (`Problem.errors`: at most 50, each field name of at most 200 characters of `A-Za-z0-9_.[]`, its message
cleaned and cut to 300, and its code when of at most 40 characters of `a-z0-9_`), for the message shown;
the log names the fields and codes only, never their messages (`ApiException.ToLogLine`, FB-4h). Typed classes stay the rule for everything else. One fix in
`ApiConnection.GetSession`: the session is opened outside the connection's lock (opening is network I/O, up to the time-out against a server
that is down, and log off takes the same lock on the UI thread), with a sign-in generation number, so an open that started before a log off
cannot leave a session for the next user.

**The adapter** `ApiWorkflow` (`OpenPmsDentalBusiness/Api/Workflow/`, `#nullable enable`): one method per operation, through the signed-in
user's `ApiSession` (3.5), no state of its own. An edit reads its object alone first (`GET` by its number, or the singleton's `GET`) and keeps
its `ETag` in `ApiConnection.ETags` by resource path (the calendar by path and `ClinicNum`: the practice's and each clinic's are different
objects at one path); the change is sent with `If-Match` and a `412` becomes "This <job, template, workflow setting, quiet hours, sending
switch> was changed on another computer. Close it and open it again to see the change." A list action (turn on or off, delete) reads the job
alone first, at the click. **Lists** are read a page at a time, `Limit` the smaller of 100 and the capabilities' `Limits.MaxPageSize`; `Next`
(a URI from the server) is only a sign that there is more, never followed: the program computes the next `Offset` itself and drops a row it
already has (by its number), as offset paging over a list that changes can repeat one. The lists without patients (jobs, job types,
templates, runs, alerts) read up to 10 pages at once and say "more not shown" beyond; the lists that name patients (a preview, a run's items,
a patient's history) read one page and offer **Show more**, because the API records every patient listed as viewed. Runs come newest first
and alerts open ones first, as the API returns them. Problem details become the message shown (3.3); a `400` with field errors
(`Settings.Steps[1].TemplateNum`) names each field by its title in the form. Nothing of the API's answers is written to the database or the
security log: the API logs its own changes (3.6).

**Served, shown, allowed.** **Setup > Manage > Workflow**, the Manage
module's **Workflow** and the Family module's **Workflow history** are always there, and the API's alerts are counted in **Alerts (n)** while
the alert check is on (API-2b, UI-ORG-1 and ALERTS-ONE, below); whether the window can show workflow follows the capabilities (read on the alert check, below), which must
list `listWorkflowAlerts` in an enabled part (`ApiRouting.IsServed`);
each tab appears when the server serves all of its read operations (the table above) and the user holds one of its permissions
(`Security.IsAuthorized(..., suppressMessage: true)`; an `x-permission` name is mapped to `EnumPermType` by its exact name, and an operation
naming one this build does not have is treated as not allowed), and its buttons that change something only with the change's permission (a
read-only tab says which permission it needs). Settings is seen by everyone, and the alerts (in the Alerts window, ALERTS-ONE). **The acting user** (`ActsAsUserNum` of a job and of the
workflow settings) is changed only by a Security Admin; for anyone else it is read-only, and so are the `Settings` of a job that acts as a
user (the API answers `403` otherwise, as its `updateWorkflowJob` says; the API would also take new settings together with clearing the
user, which the window does not offer, deliberately: clearing the acting user is a Security Admin's choice too). The API enforces all of it again; a `403` becomes "Not authorized for
<permission>" (3.3).

**Settings generated from a schema** (`WorkflowForm`, logic with no window, so it is tested without one). A job type's `SettingsSchema`
(JSON Schema 2020-12) becomes a list of fields, each with its title (or the property's name), description, required mark and limits:

| Schema | Field |
|---|---|
| `string` (`maxLength` over 255: several lines); `enum` | text; a list to pick from |
| `integer`, `number` (`minimum`, `maximum`) | a number |
| `boolean` | a check box |
| `format: date-time`, `date`; `format: duration-hms`; `pattern` of `HH:MM` | a date and time in the practice's time zone; a date; a duration `H:MM:SS` (hours may pass 24); a time of day |
| `array` of an `enum`; of strings | several choices; a list of texts, one per line |
| an object (`properties`) | its fields, inline under its title, up to three levels deep |
| an `array` of objects (a sequence's `Steps`, the quiet hours) | rows, edited in a window of their own (Add, Edit, Delete, Move up, Move down), each row a form of the item's schema |
| `ClinicNum`, `TaskListNum`, `PriorityDefNum`, `TemplateNum`, `ActsAsUserNum` and other `...UserNum` integers | a pick list of the program's clinics, task lists, task priorities, the workflow templates and users (the number stays the value) |

The schema is the server's, so it is untrusted input: `$ref` is followed only inside the schema (`#/$defs/...`, `#/definitions/...`, a JSON
pointer of the root), at most 20 hops (a loop ends there); groups go three levels deep and rows windows three windows deep, counted
together; a form has at most 500 fields (the rest read-only and kept); an enum at most 200 values; titles are cut to 120 characters and
descriptions to 1,000, control characters removed; a `pattern` of at most 500 characters is checked with `RegexOptions.ECMAScript` and a
100 ms time limit, and one that .NET cannot read or that times out is left to the API. `allOf` is merged; `oneOf`/`anyOf` of one schema and `null`, and
`type: [X, "null"]`, make a field that may be empty. Anything else (a `oneOf` of objects, `patternProperties`, a `$ref` that leaves the schema,
more than three levels) and every value the schema does not name (a newer server's field) is shown read-only, as its JSON text, and sent
back unchanged: a job's `Settings` are replaced as a whole, so nothing is dropped. A new job starts from its type's `DefaultSettings`. The
window checks what it can (required, range, length, pattern, a known value); the API validates again. The job's own fields (name,
description, clinic, start, acting user; on or off are the Jobs tab's buttons) and its trigger (the kinds its type allows, a schedule, the event types its type
lists) are the same kind of form, from schemas the program carries for `WorkflowJob` and `WorkflowTrigger`, and so are the workflow settings,
the calendar and the sending switch (`WorkflowSettings`, `WorkflowCalendar`, `WorkflowSending`): their titles are the program's, and a test
holds every property they name to the generated types of the pin, so a pin that renames one fails the build's tests. Generating those
schemas from the specification into the generated file is left for API-SET (3.10), which needs the same. Settings, calendar and sending
are partial updates ("only the fields sent change"): the window sends only the fields that were changed, as one `JsonObject`, so the fields it
does not know are not touched.

**Times** are the practice's (3.10): the time zone comes from `getCapabilities` (`TimeZone`, an IANA name; the program runs with NLS,
`System.Globalization.UseNls`, where Windows knows only its own zone names, so the name is looked up as given, then converted, then in a
table of the IANA names of North America and a few others mapped to Windows zones). Times are shown in it with the user's culture, and a date and time typed into
a form (a job's `StartAt`) is read in it and sent as UTC; `HH:MM` fields are practice time already. The zone's name is untrusted: at most 64
characters of `A-Za-z0-9_+-/`, and one the workstation does not know (`TimeZoneNotFoundException`, `InvalidTimeZoneException`) means times are
shown and read in UTC, marked "UTC", and the `HH:MM` fields (practice time, which the workstation then cannot place) are read-only.

**Refresh: polling, at the program's existing alert interval.** API-0's transport has no event stream (`GET /events` is a long-lived
`text/event-stream`; the transport is synchronous, reads at most 16 MB and stops after 30 seconds), so API-2 polls. The count rides on the
main window, on a thread of its own (`ODThread` "WorkflowAlerts", never the UI thread, and not inside `CheckAlerts`, whose worker also runs
on the UI thread when it is called with `doRunOnThread: false`), at `AlertCheckFrequencySeconds` (Setup > Preferences > Main Window, "Check
alerts every"; default 180 seconds, 0 = never), the setting the program already has for how often it checks for alerts, so there is no new
setting and no schema change. (API-EVENTS: when the API serves its event stream, the count is also read at once on `workflow.alert.*`, so a
payer's site waiting on a person shows without waiting for the interval; the interval stays as the fallback; 3.6.) **A poll is activity on the API session**, and 3.5 forbids keeping an idle session alive on a timer, so a poll
(and the window's timed refresh) is skipped while the user has been inactive (`Security.DateTimeLastActivity`) longer than
`AlertInactiveMinutes` (when set) or than the practice's log-off after inactivity (`SecurityLogOffAfterMinutes`, when set), or longer than 30
minutes when neither is set. The session is opened on the first poll (the first use of 3.5; API-2 is the first package that opens it without
Setup's Test), the capabilities read once per session, then one `listWorkflowAlerts` with `State=Open` and `Limit=100`: its count, "99+" when
a full page comes back. A poll that fails shows the count as the program's followed by "?" ("Alerts (2?)"; until ALERTS-ONE, a toolbar
button "Workflow alerts (?)"), the Alerts window saying why, logged when the state changes, not every time; after "the session has ended" the
window says to sign in again and polling stops until the next sign-in. That the API should not count a background poll as activity (as the `frontdesk` part's `Openpms-Background` header does for the
tablets) is a question for the API's session. The window refreshes a tab when it is opened, after each change, with **Refresh**, and the Runs tab
at the same interval while it is open (the Alerts tab did too, until ALERTS-ONE). When the transport gets a stream reader (3.6's end state), the window and the count listen to
the `workflow.*` events instead.

**API-2b: Setup > Manage > Workflow whenever an API address is set (owner, 2026-12-02).** The owner looked for the Workflow window and did
not find it: "could there be a reason that the workflow button doesn't show up in manage module?". The menu item and the toolbar button
were hidden until the alert poll succeeded, and the poll never ran with the alert check off (`AlertCheckFrequencySeconds` 0), so staff could
not find the window. The owner said "yes" to the menu item shown whenever an API address is set; a button in the Manage module was offered
too and then held back (owner, 2026-12-02: "we want the UI to be more consistent. Just having everything show up everywhere in all modules
defeat the purpose. should have an organization strategy"): where Workflow finally lives follows a navigation design the owner reviews
first, and no other entry point is added. So: (1) **Setup > Manage > Workflow** is shown whenever this computer has an OpenPMS API address,
whatever the poll found, and set again at each sign-in. (2) Opening it before the capabilities were read (the alert check off, or its first
poll not back) reads them then, on a background thread (the monitor's own poll). When the API cannot serve workflow, the window opens on an
empty state in the middle of its body, in the theme's text: the heading "Workflow isn't available", then the reason and what to do (not
answering: the API's message and "Check that the OpenPMS API's computer is on and connected to the network, then click Refresh."; not
offered: the OpenPMS API on this server doesn't serve workflow, ask whoever runs it to turn it on; no permission for any tab: an
administrator gives Workflow Setup in Setup > Users and Security > Security; the session ended: sign in again). **Refresh** looks again (the capabilities read
anew) and shows the tabs once the API serves workflow; the menu item while the window is open does the same; **Close**. Without Workflow
Setup the Alerts and Settings tabs still show, read only, as before (ALERTS-ONE: the alerts are in the Alerts window). (3) The toolbar button
(gone since ALERTS-ONE) keeps its rule (shown while the count is known, failed or the session ended)
and stays hidden while the alert check is off; the poll's first run is at once when the poll's thread starts at sign-in (the thread runs
its first poll before waiting), and the user counts as active from the sign-in, so that first poll is not skipped for the idle time before a
log on. The rules are logic with no window (`WorkflowEntry`, `WorkflowUnavailable` in `OpenPmsDentalBusiness/Api/Workflow/`; tested in
`WorkflowEntryTests`); the window's three new states (`unavailable-not-offered`, `unavailable-not-answering`, `unavailable-no-permission`)
are in the layout audit and the gallery.

**UI-ORG-1: the daily part in the Manage module, the setup part in Setup (owner, 2026-12-02, [ui-organization.md](ui-organization.md)
questions 1, 2 and 4; rules U3, U4, U8 and U9).** This replaces API-2b's "no other entry point" and the toolbar's rule above. Workflow's
**daily part** (Runs and History; Alerts too until ALERTS-ONE) opens from a **Workflow** button in the Manage module's Daily group (after
Maintenance; on Runs), from an alert's **Open** in the Alerts window (on Runs, the alert's run selected; until ALERTS-ONE the toolbar's
**Workflow alerts (n)**, on Alerts) and from the Family module's **Workflow history** (on History for the patient); its **setup
part** (Jobs, Templates, Settings) from **Setup > Manage > Workflow**. One window class, `FrmWorkflow`, shows each part's tabs only
(`WorkflowEntry.GetTabs`), titled Workflow and Workflow Setup, one window per part; a part none of whose tabs the user may see says so in the
empty state, and Workflow Setup without Jobs or Templates names the missing permission in its status line (`GetTabsMissingText`). Every entry is always there. (Until ALERTS-ONE a toolbar count, **Workflow
alerts (n)**, sat with the CRM's **Inbox (n)** after the program links' buttons; it is gone, below.) Tested in `WorkflowEntryTests` and the entry-point list (`UiEntryPointTests`).

**One alert list, in the Alerts menu (ALERTS-ONE, owner, 2026-12-11: "one alert list, in the Alerts menu";
[consistency-fixes.md](consistency-fixes.md) section 4).** API-2 put a **Workflow alerts (n)** button on the main toolbar that opened this
window's Alerts tab, apart from the program's **Alerts (n)** menu because the two kinds behave differently. That split followed the
technology, not the job (U12), so both are now one list, the differences kept on each row. **Alerts (n)** counts the user's unread program
alerts (rows of the database, per user and their subscriptions, marked read by each user) plus the API's open alerts (the same for every
user, not filtered by Alert Categories), red when n is above 0, "99+" above 99, the program's followed by "?" when the API's cannot be read
(the Alerts window says why; "sign in again" after the session ended). The poll (below) feeds it; the toolbar button and the window's Alerts
tab are gone. **The Alerts window** (Open Dental's `FormAlerts`) lists the program's alerts, then the API's not resolved (open first), with a
**From** column (Program or Workflow), **Read** "Ack" for an acknowledged one, the selected alert's detail under the grid (the Alerts tab's
columns: raised, last occurred, occurrences, source, who acknowledged with the note) and a **Resolve** button. On a workflow row: **Open**
goes where the alert points (a payer's site needing a person: Payer Site Needs a Person, CH-INTERVENE's Respond; a failed delivery or batch:
Claims to Send on Failed; a payer: Edit Payer; a run or job: this window on Runs with the run, or the job's newest run, selected; an alert
naming only its job: Workflow Setup editing the job, the Alerts tab's Open job); **Mark Read** and **Acknowledge** acknowledge it for
everyone and **Resolve** resolves it, each with an optional note and Workflow Setup (the click says if it is missing); **View Details** shows
the detail; **Delete** is disabled (resolved, not deleted). The rules are logic with no window (`AlertList`, tested in `AlertListTests`).
**State:** the alert monitor (`WorkflowAlertMonitor`: the capabilities of this session, the count, the last state logged) and the one
`FrmWorkflow` are fields of the main window, created at sign-in and dropped at log off, as the API session is; no new static.

**The window** `FrmWorkflow` (WpfControlsOD): an ordinary standalone window (minimise, maximise, close; it grows with its frame), opened once
per program (opening it again brings it to the front), not modal. Tabs, each a grid with its buttons on the layout grid (UI-12):

- **Jobs:** name, type, on or off, state, last run (time and outcome), next run, clinic; **Add** (pick a job type: title, category,
  availability; a type that does not allow several jobs and has one already is shown but cannot be picked; a new job is always saved off,
  and is turned on after a preview, where its kind has one), **Edit** (the job form), **Turn on**/**Turn off** (`updateWorkflowJob` with `Enabled` only; a type
  `WaitingForBillingEngine` or `Unconfigured` cannot be turned on, and `409 job_type_unavailable` says why), **Delete** (confirmed;
  `409 run_in_progress` says to pause it first), **Preview** (for the kinds of `JobPreviews`; for any other kind, also one that the program does not know, the button is grey and the
  status line says so; a refusal of the API is shown in its words), **Run now** (confirmed, with an optional note; `409 job_disabled`,
  `run_in_progress` and `job_type_unavailable` as messages; the job's row then follows the run by itself, `getWorkflowRun` every two
  seconds, until it has ended, the window is closed or the user is inactive). The form of a saved job has **Preview** too, of its unsaved settings (the
  preview needs a job number, so a new job is saved first). Moving `StartAt` earlier asks first: the job then acts on what is dated since.
- **Preview** (a window): as of now, with or without the texts; the counts and one row per item: patient, step, channel, recipient,
  template, outcome, reason, when; the rendered text of the selected row. The API records every patient in it as viewed.
- **Templates:** name, job, step, channel, language, modified; **Add**, **Edit**, **Delete**; the edit window has the subject (email), the text,
  the HTML text (email), the variables it may use, and **Preview** (`previewWorkflowTemplate` of the unsaved text with the API's sample
  values): the rendered text, its length and segments, and the variables missing or unknown.
- **Settings:** three forms on one tab: workflow settings (the alert task: delay, task list, priority, acting user), the quiet hours
  (per day, start and end, the channels they cover, extra quiet dates; practice-wide, or per clinic when clinics are on, with "Use the
  practice's") and sending (the global switch, live or test only, the test recipients, whether it stops messages staff send by hand, the
  reason). Each saved on its own with its `ETag`. Turning sending off asks first and asks for the reason. "Saved." stays in the status line until
  something is changed, a save is refused or another section is chosen.
- **Runs:** job, trigger, state, queued, started, ended, the counts; **Items** (a window: patient, step, channel, recipient, outcome, reason,
  detail, when), **Cancel** (a run queued or running; confirmed).
- **History:** a patient (the selected patient, or **Select Patient**): every item for that patient, newest first, with its job. Reached also
  from the Family module: the patient grid's right-click **Workflow history** (UI-ORG-1: shown with an API address; the window says when it
  cannot load the history).
- **Alerts** (until ALERTS-ONE; now in the Alerts window, above): severity, state, title, raised, last occurred, occurrences, source; the
  selected alert's detail. **Acknowledge** and **Resolve** (each with an optional note, no patient data) and **Open job** (the job it names)
  with Workflow Setup.

The windows show what the logic gives them: rows, texts and which buttons are on come from `WorkflowView` (no window, tested without one);
the calls run on a background thread and the window awaits that thread (3.3), with "Loading..." in its status line and the failure there
in the danger colour.

**Tests** (`tests/OpenPmsApiTests`, the fake API extended with the workflow operations): `WorkflowForm` (each kind, `$ref` and `allOf`, a
`$ref` loop, the bounds, unknown members kept, read-only JSON, required, range, pattern with a slow pattern, partial changes, a nested
object sent whole), the times (a zone, the UTC fallback, a bad zone name), every adapter call against the fake (ETag and `If-Match`, `412` to
its message, `202` of a run, the `409` codes, field errors, `403`, paging by `Offset` with a repeated row dropped and `Next` never followed,
the calendar's ETag per clinic), jobs on and off, the settings generated from a type's schema with unknown fields kept, preview and run,
templates and their preview, settings with `ETag`/`412`, runs and cancel, history, alerts acknowledge and resolve and the count ("99+"),
what is shown for each set of permissions and served operations (nothing without an address), the poll's gating by inactivity and after
an ended session, and the windows' layout audit in each state. `[assembly: DoNotParallelize]` as API-0's. **UI:** a gallery at 100% and 150%
of every tab and window, drawn on a connected desktop and audited before the owner sees it, and a how-to with a screenshot
([docs/how-to/](../how-to/README.md)); no approval is added to `approved.tsv` until the owner reviews the gallery (as API-0); fictional
data only (555-01xx numbers, example.com addresses). The port note is [API-2](../port-notes/API-2.md).

**Not in API-2:** the event stream (above); a picker of a sample patient for a template preview (the API's sample values are used); editing
the clinics' own calendars' existence beyond "Use the practice's"; the job types' `Steps` and `Variables` other than as shown on the template
form.

### 3.8 Front Desk Devices

Owner, 2026-11-29 (the Architecture decisions log): shared-device setup and staff PINs for the shared devices belong in the program, not in the CRM's web page:
"This should be in openPMS windows app. Crm webpage is only for crm function only." Moving the CRM, the website and the tablets onto the
API waits for it ("Wait for the Windows app"), so this window and the API connection it needs (API-0) are on that cut-over's critical
path. It is API-owned data (the API's `frontdesk` part, `openapi/frontdesk.yaml`), so it fits "new features first".

A window, **Front Desk Devices** (Setup, Users and Security, Security Admin), through the API's `frontdesk` operations:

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
- **Get a new PIN** (owner, 2026-11-29: "have a way for staff to get new pin if they forget it in openpms windows app"): the File menu's
  user items' **Get a new PIN for the shared devices** (the program has no User menu: User Password, User Email Address and User Settings
  are in File), for the signed-in user; no old PIN and no administrator needed (their sign-in to the program is
  the proof). The new PIN is shown once, the old one stops working at once and the person's open sessions on shared devices end. A user with
  Security Admin can also get a new PIN for another staff member in Front Desk Devices, shown once to that administrator.
- **Not here:** the front desk time clock, which the API does not offer (the Architecture decisions log, 2026-11-29); staff clock in and out
  in the program's own time clock.

**The API's operations for it**, final on the specification's main branch (commit `2ef99f91`, 2026-11-29): `assignFrontdeskPinMe`
(`POST /frontdesk/pins/Me/New`: the caller's own new PIN, no Security Admin, staff sessions only, at most the settings' `NewPinsPerHour`
in an hour, `429 too_many_new_pins` beyond, logged by the API), `assignFrontdeskPin` (`POST /frontdesk/pins` with a `UserNum`: another
staff member's, Security Admin, the same limit), and `getFrontdeskPinMe` (`GET /frontdesk/pins/Me`: whether the user has a PIN and when it
was set, never the PIN). Both answers carry the PIN once (`FrontdeskPinAssigned.Pin`, 6 digits); the API keeps only a slow hash and does not
keep the answer for an idempotent replay. The window's other operations: `listFrontdeskDevices`, `getFrontdeskDevice`,
`updateFrontdeskDevice`, `revokeFrontdeskDevice`, `unlockFrontdeskDevice`, `createFrontdeskEnrollCode`, `getFrontdeskSettings`,
`updateFrontdeskSettings`, `listFrontdeskPins`, `disableFrontdeskPin` and `listFrontdeskSessions`. Built by API-1
([port note](../port-notes/API-1.md)).

#### API-1: how it is built

- **The pin moves.** API-0's pin (`48f76936`) predates the PIN operations, so API-1 moves `tools/api-client/spec-pin.txt` to the
  specification's main at `2ef99f91d30a560b5554b8a77d706e0b0d824ec5` (still `1.0.0-draft`, with its bundle's SHA-256), adds the fourteen
  operations above to `operations.txt` and regenerates. API-0's operations must still work at the new pin (`OpenPmsApiTests` runs again).
  The device's own operations (enrolling, its sessions, check-in, the schedule, the time clock) are the tablet's, not the program's, and are
  not listed.
- **Field tables for settings.** The generator also writes, for the request schema of every listed `PUT` whose schema's name ends in
  `Settings` (here `FrontdeskSettings`; later the workflow part's and 3.10's), a table of its fields in the schema's order: JSON name, type,
  format, whether `null` is allowed, minimum, maximum and default, from the pinned specification; no descriptions (3.2). The settings tab is
  built from that table, so the program has no copy of the API's defaults or limits (CLAUDE.md, "Behaviour values are settings"). A
  hand-written partial of `FrontdeskSettings` adds `[JsonExtensionData]`, so a field the table does not have (a newer server) is read and
  shown, read-only, with its name and value.
- **Changes only, and `null` that clears.** The specification's `PUT` sends only the fields to change (its style guide, "Writes"), and
  `null` means "no value". The JSON options never write `null`, so `ApiCall` gets `NullFields`: JSON names the transport writes as `null`
  (through a `JsonNode` step). The generated types write every optional field as `T?`, so a field that may be `null` and one that may only
  be left out look alike: the generator also writes, per request type, the fields whose schema allows `null` (`ApiNullableFields`), and
  the transport refuses before sending a name that is not one of them (`updateFrontdeskDevice`'s `Name` is not), and a name whose value is
  also set. Changing a device's clinic to none, or `DevicesActAsUserNum` to none, uses it. Every `PUT` body is a new object with only the
  changed fields; a value that staff cleared is one of them, so it is sent as `null` by its name, or as the number that stands for "none"
  (-1 for an amount of a claim's row), never left out; a device edit that changes nothing is not sent (the schema's `minProperties: 1`). A settings save sends only the changed
  fields, so a field the program does not know is never sent and never dropped.
- **The adapter** `ApiFrontDesk` (`OpenPmsDentalBusiness/Api/`, `#nullable enable`, no window): one method per operation, over a
  `Func<ApiSession>` (`ApiConnection.GetSession` in the program, a session to the fake API in the tests) and the connection's `ApiETags`. Lists
  are read with `Offset` and `Limit=1000` until `Next` is null (the transport never follows a link), at most 10 pages, duplicates (a list
  that changed between pages) removed by their key; a list cut at 10 pages says so under its grid. The device list is read without
  `State`; whether that includes revoked devices, and whether an administrator's lists are practice-wide when the session was opened in a
  clinic, are questions for the API's session (the window filters revoked devices itself). An edit reads the device alone first (`getFrontdeskDevice`)
  and keeps its `ETag` (3.3: list items have none); settings keep the `ETag` of `getFrontdeskSettings`. `FrontDeskMessages` turns failures
  into what the window says: `412` "This device (or: These front desk settings) was changed on another computer. Close it and open it again
  to see the change."; `404` the device or PIN is gone; `429 too_many_new_pins` "No more new PINs can be made for this person for now (the front desk setting
  New PINs per hour). Try again in N minutes." from `Retry-After` (seconds rounded up; "later" without it), another `429` "busy";
  `422` the problem's title (`alert_above_cap`); `403` 3.3's message (the operation's permission, or the problem's title for the PIN
  operations, which name none: `staff_required`); the session ended 3.5's message; no certificate or CA the configuration's message; the API
  down 3.3's "The OpenPMS API at <address> is not answering; Front Desk Devices cannot be used until it is back." Every call runs on a
  background thread; the windows await it.
- **When it shows.** Setup > **Front Desk Devices** and File > **Get a new PIN for the shared devices** (after User Settings, the program's
  user items) are shown to every signed-in user; Front Desk Devices needs Security Admin, and a click
  without it says so (`Security.IsAuthorized`'s message; UI-ORG-1, [ui-organization.md](ui-organization.md) #4 and U8, owner 2026-12-02:
  a missing permission no longer hides it). Neither reads the network to decide (sign-in never waits for the API, 3.5): `FormOpenDental`
  sets both items' `Available` both ways at every sign-in and user switch (the end of `ShowLogOn`, and at start-up), from the address file,
  and each click checks again. Each window, when it opens, reads `GET /capabilities` and says "The OpenPMS API at <address> does
  not offer Front Desk Devices." when the server does not serve every operation of its own list (`FrontDeskOperations`: the window's twelve,
  the PIN window's `getFrontdeskPinMe` and `assignFrontdeskPinMe`; the PINs tab's admin PIN needs `assignFrontdeskPin`, in the window's
  list); a window works whole or says why, no tab is hidden. With no address neither is shown. The API still checks every call.
- **Front Desk Devices** (a resizable standalone window, the WPF `FrmFrontDeskDevices`): four tabs. **Devices**: a grid (name, clinic when
  clinics are on, roles, state, locked until, last seen, enrolled), Show revoked, **New device**, **Edit** (the device edit window: name,
  clinic, the roles the API offers: `StaffSessions` and `CheckIn`; `TimeClock` is deprecated and not offered, but a role a device already
  has is kept), **Unlock** (a locked device), **Revoke** (asks first), **Refresh**; Revoke and Unlock answer with no `ETag`, so the device's kept one is
  forgotten. With clinics off the clinic column and picker are not shown and no `ClinicNum` is sent; with clinics on the picker lists the
  clinics the user may see (`Clinics.GetForUserod`), "None" is `null` (the list filter's `0` is not used). **PINs**: who has one (name, kind, active, set), never a
  PIN; **Disable** (asks first: the person's device sessions end); **New PIN for a user...** (the program's user picker, visible users only: the API
  requires one; then the PIN window for that user, whose PIN state is that user's active `Staff` record among all pages). **Sessions**: the open device sessions (device, kind, who, started, last active, ends). **Settings**: one row per field of
  the table (a label from the field's name, its value, the format of a duration, the specification's default), **Save** and **Reload**;
  after Save the rows and the kept `ETag` are the `PUT` answer's, so a second Save needs no reload. **New device** opens a window that
  takes an optional name, clinic and roles, issues the code and shows it in the display font (`UiTheme.FONT_SIZE_WPF_DISPLAY`, a new token)
  with its expiry ("Expires at 2:45 PM, in 10 minutes": the clock time is the answer's `ExpiresAt` in the practice's zone, the minutes its
  lifetime counted as 3.5 counts a token's, `ExpiresAt` minus the answer's `Date`, from when it arrived) and "Type this code on the tablet;
  it works once." The code is shown once and treated as the PIN is (below).
- **Settings rows** come from the field table: a `duration-hms` field a text box in `h:mm:ss` (normalised to `HH:MM:SS`, refused unless it
  is one), an integer a number box with the schema's minimum and maximum, a boolean a check box, an integer whose name ends in `UserNum` a
  list of the practice's visible users (with "None" when `null` is allowed; a user it names who is now hidden is still listed, marked
  hidden, never silently None); a field the table does not have is read-only, with its name and value. The time clock's fields
  (`EmployeeIdle`, `EmployeeMax`, `EndEmployeeSessionAfterPunch`) are shown like the rest: the program keeps no list of its own of
  deprecated fields (a question for the API's session: mark them in the specification).
  The API applies the rules between fields (`PracticePinFailureAlert` at most `PracticePinFailureCap`, its `422`).
- **The PIN window** (`FrmFrontDeskPin`), for the signed-in user from the File menu or for another user from the PINs tab: what the API says
  about the person's PIN (`getFrontdeskPinMe` for oneself: "You have a PIN for the shared devices, set on <date>." or "You have no PIN for
  the shared devices yet."; the PINs list for another), what a new one does (the old PIN stops working at once and the person's sessions on
  the shared devices end), and **Get a new PIN** (asks first when there is a PIN). The answer's PIN is shown in the display font, in two
  groups of three digits, with "Memorise this PIN now. It will not be shown again, and Open PMS does not keep it." (for another user: "Give
  it to <name> in person. It will not be shown again, and Open PMS does not keep it."). The button is then gone; the PIN stays until the
  window closes.
- **The PIN is never kept.** It goes from the answer to the window's label and nowhere else; the promise is "no reference kept" (a .NET
  string cannot be wiped): the adapter returns it in a `FrontDeskNewPin` and keeps no reference; the transport logs failures only, never a
  body, and for an operation whose answer is a secret (`ApiCall.IsAnswerSecret`: the two assigns and the enroll code) clears its answer
  buffers once read; assign answers carry no `ETag`, so nothing reaches `ApiETags`; the program writes no security log entry of its own
  (the API writes one, 3.6); never in a message box (Ctrl+C copies one); the label cannot be selected and the window has no copy command;
  the window is excluded from screen capture (`SetWindowDisplayAffinity`, `WDA_EXCLUDEFROMCAPTURE`: screenshots, screen sharing, Recall),
  which the gallery's off-screen drawing does not use; the window drops the PIN when it closes. The gallery and the how-to pictures show a
  fictional PIN the API never issues (`123 456`, a straight run). While the call is in flight the button and Close are disabled and the
  window cannot be closed, so no PIN is made that nobody sees and no second is asked for. The two assign calls are sent once, without the
  transport's retry after a failed connection (`IsRetryAllowed=false`): the API keeps no answer to replay, so a retry after a lost answer
  could disable the PIN it had just made. `ApiSession.Send` still sends a call again after a `401`, which is allowed: a `401` refused the
  call before it did anything. A lost answer says "The OpenPMS API at <address> did not answer. If it made a new PIN, the PIN was not shown
  and the old one may no longer work: get a new PIN again." (at most `NewPinsPerHour` in an hour). What a repeated `Idempotency-Key` gets
  for the assigns is a question for the API's session (a fixed answer, as `session_opened` for `openFrontdeskStaffSession`).
- **Times** are shown in the practice's time zone from capabilities (3.10), with the current culture (text a person reads). Capabilities
  name it by its IANA name (`America/Los_Angeles`) and the program runs in NLS mode (`System.Globalization.UseNls`, Directory.Build.Net.props),
  in which .NET does not convert IANA names; so `ApiPracticeTime` asks Windows' own ICU (`icu.dll`, `ucal_getWindowsTimeZoneID`, in Windows
  10 1903 and later; API mode needs Windows 11, 3.3) for the Windows zone, the name checked first (at most 64 characters of letters, digits,
  `/`, `_`, `+`, `-`). When it cannot, the computer's zone is used and the window says "Times are in this computer's time zone." 
- **No new static state:** the windows take their data and actions in a `FrontDeskWindowData` (the program fills it from this computer, the
  gallery and the tests with fictional values), as API-0's Setup window does.
- **Tests** (`tests/OpenPmsApiTests`, extending API-0's fake API in a file of its own): the fake API serves the frontdesk operations (devices, enroll codes, settings with `ETag` and `412`
  and a field it adds, PINs, sessions, `403` for a user without Security Admin, `429 too_many_new_pins`); the adapter against it (paging,
  `If-Match`, `NullFields`, the messages); the settings rows from the field table (durations, limits, the user list, an unknown field shown
  and never sent); a new PIN for oneself and for another, the PIN in no log line, in no `ApiETags` entry and in no field of the adapter, the
  assign sent once; the answer
  buffers cleared; `NullFields` refused for a field that may not be `null`; the practice zone found in NLS mode; nothing shown without an
  address; the field table matches the bundle; the windows' layout audit in every state, and the
  gallery at 100% and 150% and the how-to pictures (opt-in, a connected desktop).
- **Docs:** this port note ([API-1](../port-notes/API-1.md)); a how-to with pictures, "Manage the front desk devices and PINs"
  (`docs/how-to/manage-front-desk-devices.md`), in the how-to index and on the project site's how-to list; the roadmap and the release notes.
  The windows are new, so the gallery has no "before"; no approval is added to `approved.tsv` (the owner reviews the gallery first).
- **Not in API-1:** refreshing on the API's `frontdesk.device.*` events (the event stream is API-2's; the window has Refresh); the device's
  own operations; the time clock (not offered).

### 3.9 Setup: the workstation's API address, configured like its database connection

Owner, 2026-11-29: "why not configure API endpoint the same way db is configured." The API's address is a per-workstation connection
setting, kept in `FreeDentalConfig.xml` beside the database's and using the same certificate and office CA (3.4), so it is set where the
database connection is set, by an administrator, not in the program:

- **The setup package's connection page** gets the API's address (optional) beside the database server, and silent installs a switch
  `/APIADDRESS=<host[:port]>` beside `/DBSERVER=` and the others ([admin/db-connection-security.md](../admin/db-connection-security.md),
  section 6).
- **The connection settings tool** (`OpenPmsDentalDbSettings.exe`, as an administrator) gets an **OpenPMS API** section in its window: the
  address, this computer's certificate by its SHA-256 fingerprint (which the API registers as the office's workstation client, its
  `AuthClient` `Certificates`) and **Test**; its silent switches `/apiaddress=<host[:port]>` and `/apioff` stay (API-0). The tool's Test
  runs before anyone signs in to the program, so it checks the connection itself: the address, TLS with both certificates, and
  `GET /health` (a `503` with the health answer says which dependency is down), with what failed (no certificate set or found, the
  server's certificate refused and why, not answering, the certificate not registered as a workstation client). The server's texts it
  shows are cut to a bounded length with control characters removed. A change takes effect when the program is started again, as the
  other connection settings do; an empty address turns the API off.
- **The program** has no window for the address. Once a user has signed in, it opens a session and reads `GET /capabilities` (3.5); what
  the server serves (implementation, version, practice time zone, the areas of this build it serves) is shown, read-only, in Help >
  About. If the session cannot be opened, the API-mode features say why, as 3.3 describes.
- **No area switches** (3.1; owner, 2026-12-05): an area routes with its release, so Setup has no window for it (MAINT-API-1's **Setup >
  OpenPMS API > Areas** was removed by MAINT-API-2). Practice settings kept by the API are in 3.10.

API-0 built a **Setup > OpenPMS API** window in the program (address, fingerprint, Test, Save through the tool); package API-0b moves the
address, the fingerprint and Test into the connection settings tool and the setup package as above, and removes that window. **Done**
([port-notes/API-0b.md](../port-notes/API-0b.md)): the TLS side the tool's Test needs (the client certificate and its fingerprint, the office
CA, the server certificate check, the HTTP handler, the failure texts) moved from `OpenPmsDentalBusiness/Api/` to DataConnectionBase
(`ApiTls`, `ApiServerCertificateCheck`, `ApiConnectionTest`), which the program's API code now uses; the page's address check mirrors
`ApiConnectionConfig`'s rules and words, and the tool checks again.

### 3.10 Practice settings kept by the API

Owner, 2026-11-29 (CLAUDE.md, "Behaviour values are settings, edited in Open PMS"): "The 8 PM–8 AM setting should be extracted as settings in
openPMS. Apply this type of extraction in the future too." A value that shapes how the practice runs is a setting, changed in the program's
Setup and kept by the component that owns it. The API's are kept by the API and changed through its settings operations; the program edits
them, it does not copy them into its own preferences. The workflow part's settings are in the Workflow window (3.7), the shared devices'
in Front Desk Devices (3.8); this section holds the other parts'.

**The settings catalog** (API-SET-1, [api-practice-settings.md](api-practice-settings.md) section 3): every part's settings are entries of
one catalog, read with `getSettingsCatalog` (each entry's key, part, group, order, label, description, type, limits, default and the
permission that changes it) and `getSettingValues` (the part's values, with an `ETag`), and saved with `updateSettingValues`: only the keys
the user changed, with `If-Match` (a change saved first elsewhere is refused with a message, 3.3; a refused value is named by its label).
The program draws each section from the catalog when the window opens, so a newer server's entry appears without a new build:

- **Kinds:** a Setting is edited; a Derived entry is shown with its value and where it is set (Open Dental's own setup, changed there); a
  Constant is not shown. An entry of a type, a record kind or a kind this build does not know is shown read only, never dropped or sent.
- **Records** are picked from the program's lists (users, providers, clinics, operatories, appointment types, task lists, definitions of a
  category, carriers, eForms, problems), a hidden one marked; a number this computer does not have is shown with its kind.
- **Permission:** each entry names the permission that changes it; a save without it says which one before anything is sent, and the API
  checks it again.
- **Times are the practice's:** hours are shown and entered in the practice's time zone from capabilities (3.9), never the workstation's.
- **Only the parts the server serves:** a section of a part the capabilities do not list, or list as turned off, says so in staff words.

Each part's section is in its feature's setup (U2, U9; [ui-organization.md](ui-organization.md) section 4): communication in **Setup > CRM**
(3.10 below), the shared devices in **Front Desk Devices**' Settings tab (3.8), workflow in the Workflow window's **Settings** (3.7),
maintenance's work days in its setup, forms and the Patient App in **Setup > Forms and Notes > eForms**' **Settings** and **Patient App** tabs (Patient
Services Setup), online scheduling in Setup > Appointments with API-SET-3, speech with [scribing](scribing.md). The older settings
operations (`getCommSettings` and the others), which the specification deprecates, are no longer called.

**Before API-SET-1:** a **Setup > OpenPMS API > Practice settings** window held one section per part, generated from each part's settings
schema compiled into the program (`ApiSchemaFields`); CRM-1b built it with a Communication section ([crm.md](crm.md) 12.15, answer 5;
[port note](../port-notes/CRM-1b.md)), UI-ORG-1 moved that section to Setup > CRM (owner, 2026-12-02, [ui-organization.md](ui-organization.md)
question 3), and the empty window was hidden until API-SET (question 8). API-SET-1 removed it and Setup > OpenPMS API with it (owner,
2026-12-07: forms and the Patient App "Beside their work").

**Communication (UI-ORG-1, since API-SET-1 from the catalog):** **Setup > CRM** (`FrmCrmSettings`, [crm.md](crm.md) 11.2) edits the
inbox's wait colours (`Comm.Inbox.AmberMinutes`, `Comm.Inbox.RedMinutes`), the practice's lead sources (`Comm.LeadSources`, typed one per
line, each once without regard to case) and the excluded users (`Comm.ExcludedUserNames`); the closed days and the text poll interval are
the API's constants.

### 3.11 API-0: the plumbing

**The pin.** The specification has no tagged release yet, so API-0 pins commit `48f76936caa949ee5c3ddcdc576346e1a1c28498` of its `main`
(2026-11-29, version `1.0.0-draft`), recorded with the bundle's SHA-256 in `tools/api-client/spec-pin.txt`. When the specification is
tagged, the pin moves to the tag's commit in a package of its own. The operations API-0 uses, all `x-since: "1.0"`: `getHealth`,
`getCapabilities`, `createAuthSession`, `refreshAuthSession`, `signOutAuthSession`, `revokeAuthSession`, and the `Problem` schema.

**The code**, in `OpenPmsDentalBusiness/Api/` (`#nullable enable`), none of it in a window; the address rules in DataConnectionBase (C#
7.3, no `#nullable`), because the connection settings tool, which references only CodeBase and DataConnectionBase, checks `/apiaddress`
with them:

| Type | What |
|---|---|
| `ApiConnectionConfig` (DataConnectionBase, beside `DbConnectionConfig`) | The address rules (`host[:port]`: ASCII letters, digits, `-` and `.`, labels of 1 to 63 characters that neither start nor end with `-`, at most 253 characters, or an IPv4 address; port 1 to 65535), and the `OpenPmsApi` element of `FreeDentalConfig.xml`, read without DTDs and written keeping the rest of the file |
| `ApiAddress` | A checked address and its base URI `https://host:port/api/v1/`; whether a URI is on it |
| `ApiClientCertificate` | The database's client certificate from LocalMachine\My by `DataConnection.ClientCertificateThumbprint`, with its private key; a clear error when none is set or found |
| `ApiServerCertificateValidator` | The server certificate check of 3.4, against the office CA file (`DataConnection.OfficeCaPath`; its self-signed certificates are the trust anchors, any others intermediates), with the reason when it refuses |
| `ApiHttp` | Builds a `SocketsHttpHandler` and `HttpClient` of 3.3 from the address, a certificate and a CA collection (passed in, so the tests need no certificate store) |
| `ApiTransport` | The one sender of 3.3: token, `Idempotency-Key`, `If-Match`, JSON, the answer's `ETag` and `Date`, errors |
| `ApiException` | Status, the problem's `code`, `title` and `instance` (the request ID), `Retry-After`; subclasses `ApiUnavailableException` (not answering, the certificate refused), `ApiConfigurationException` (nothing sent: no certificate, no CA), `ApiPreconditionFailedException` (`412`), `ApiForbiddenException` (`403`) |
| `ApiETags` | The `ETag`s read, by resource path, for the next `If-Match`; owned by the connection, bounded |
| `ApiSession` | Open, lazy single refresh, sign out and revoke for one user; tokens in memory only; time from a `TimeProvider` |
| `ApiArea`, `ApiRouting` | The areas this build has (none); `ApiRouting.IsRouted(area)`, which returns false for every area; `IsServed(capabilities, operationIds)` and the areas served |
| `ApiConnection` | The process's connection: its address from the file, its one `HttpClient` and transport, the signed-in user's session and the capabilities read when it opened; ends the session on log off, user switch and exit |
| `ApiAboutSummary` | API-0b: Help > About's read-only lines from those capabilities (3.9); API-0's `ApiSetupTester` was replaced by the connection settings tool's Test (`ApiConnectionTest`, DataConnectionBase) |

**Static state, and why.** One `ApiConnection` per process, its address read from the file on first use and its session ended at log off,
user switch and exit: the address and certificate are per computer like `DataConnection.ClientCertificateThumbprint` (the same kind of
static the program already has), and the `HttpClient` must be one per process (3.3). It holds the signed-in user's session and `ApiETags`
(one user signs in to a process at a time). It is the one exception to CLAUDE.md's "no new static mutable state" this design makes, named
here for the owner's review. Nothing else is static and mutable; the JSON options and the operation table are read-only after construction.

**Logging.** A failure is logged with the operationId, the status, the problem's `code` and the request ID; never a token, a body, a
header, the problem's `detail`, a URI, a path or a query string (paths and queries carry patients' numbers). No `HttpRequestMessage` is
ever logged (its text includes `Authorization`). Codes and request IDs from the server are logged only when short and of safe characters.

**Tests** (`tests/OpenPmsApiTests`, a new assembly, `[assembly: DoNotParallelize]`: it opens loopback ports): a fake API in the test process
(Kestrel on `127.0.0.1`, TLS 1.3, a test CA, a server and a client certificate made at run time, client certificates required) serving
the operations, with switches for problem answers, `412`, idempotency replays and stopping. The certificates made at run time are
round-tripped through PFX (Schannel refuses ephemeral keys). Covered: capabilities and the areas served (none), and `IsServed`; session
open, lazy refresh with rotation, two threads refreshing at once (one refresh), a `401` refreshed once, an ended session, sign-out and
revoke; problem details to `ApiException` with the request ID; `ETag` kept and sent as `If-Match`, `412` to the conflict message, an
operation that requires `If-Match` refused before sending without one; one `Idempotency-Key` per `POST`, kept for the retry, replay
seen; the server going away (`ApiUnavailableException` with the address); a server certificate from another CA, an expired one and one
for another host refused; no password, password hash or database credential in any request (headers and bodies captured), and no token
in the log; no request to any host but the configured one; the address rules and the config element; the connection settings tool's
`/apiaddress` and `/apioff`; `ApiRouting.IsRouted` false for every area; the generated file matches its pin; the Setup window's layout
(3.9). `NoHqTests` keeps passing.

**Not in API-0** (CLAUDE.md, a visual change): no approvals are added to `approved.tsv`; the gallery at 100% and 150% is made by a test
the owner's review runs on a connected desktop, and a layout audit runs everywhere.

**A server from before the pin.** The program works with a server that is older than the specification it was generated from. A member that such a server leaves out of an answer (the specification's words: "Left out by a server from before it") is
not required in the generated types, and what reads it takes a missing one as unknown. A member of a request that an older server would refuse is sent only when the capabilities list its feature, and everything that says what was read only with the
feature `AsReadCompared` on `/capabilities` (`ChangedWhole.IsAsReadCompared`). A command that names its records by number alone (a merge, a deletion, the end of a group) is made within `ShownRecords`, by which the window says
what it showed: each record is read once more, and when it is another by now nothing is sent. The tests hold it: `tests/OpenPmsApiTests/ReleasedServers/1.0.0.txt` is what server 1.0.0 takes and answers, made from the specification's commit that describes it (`tools/api-client/released_server.py`).
`ReleasedServerTests` compares the generated client with it, and each request that the tests of the API make the program build is looked at just before it goes (`ReleasedServer.WatchRequests`), unless the test plays a later server. So a new generation
of the client says at once what the released server would refuse. When a practice can no longer have that server, the file of the next one takes its place.

### 3.12 API-PIN2: the pin moves before CRM-1b

Package API-PIN2 (owner, 2026-11-29, "All as recommended": [crm.md](crm.md) 12.15, answer 8): the specification pin moves in a package of its
own, before CRM-1b, so that CRM-1b starts from the practice's lead sources, the Reached, Booked and source filters, the source sort and the
communication settings. It is designed here, not in crm.md 12.9, because the pin and its generator are the client's (3.2, 3.11) and the
changes reach the sign-in (3.5) and every part the program calls, not the CRM alone; crm.md 12.9 points here. Status: **done**
([port note](../port-notes/API-PIN2.md)); the review's answers (2026-11-29) are applied below.

**The commit.** From `2ef99f91d30a560b5554b8a77d706e0b0d824ec5` (API-1 and API-2's pin) to the specification's `main` at
`229bce5dfc0777f5571e65fd0987405e4536c676` (16 commits later, still `1.0.0-draft`; bundle SHA-256
`40a1448b3aa6b6ae4b096b1035ec65909635b1c98fe5f2a72680733ca355e7dd`), the first commit with the two fields the API's session added to
`CommSettings` for the inbox's wait colours: `InboxAmberMinutes` (15 by default, 1 to 1440) and `InboxRedMinutes` (60 by default, 2 to
10080, greater than the first: `422` `red_not_after_amber`), read and changed with the other communication settings. When the design was
written `main` was `6989e06c`, without them; the comparison below was run again against `229bce5d`, which adds only those two fields and
`updateCommSettings`' `422` answer for the operations the program calls.

**What changed for the operations the program calls.** Found by generating the program's file from both bundles (the operations of
`operations.txt` and the four added below) and comparing every parameter and every schema they reach: properties, types, `null`, required,
enum values, limits and defaults. **No field was renamed, removed or retyped, and no field of an existing schema became required**: every
change is a new optional field, a new optional parameter or a new enum value, so the program at the old pin keeps working against a server
at the new one, and the program at the new pin against a server at the old one (the new fields are then absent). What breaks is the
program's own code, in five places:

1. **The lead source's name.** CRM-1 read the source from a member named `Source` (crm.md 11.8, `CommExtras.GetSource`) and sent a
   `Source` filter (`CommContactQuery.Source`). The specification settled on the contact's existing `ReferralSource`, with a new read-only
   `IsReferralSourceListed` (whether it is on the practice's list now; `null` without a source), and the filter is the query parameter
   `ReferralSource` (at most 100 characters, without regard to case, empty for the contacts with none). No server sends `Source` and no
   server knows the `Source` parameter, so both are replaced.
2. **The lead source is checked.** `updateCommContact`'s `ReferralSource` must now be one of the practice's `LeadSources` (any case, stored
   as the list spells it), the value the contact has now, or `null`; other text is refused (`400` `validation_failed`, a field error). That is the server's
   rule whatever the program's pin. The contact window's free-text box (CRM-1) stays until CRM-1b's list (12.5.3); a refused value shows the
   server's reason under the field, through the field errors CRM-1 already shows (11.6).
3. **Editing another user's note.** `updateCommNote`'s `x-permission` is now `CommContacts` alone (it was `CommContacts` and `CommlogEdit`);
   another user's note also needs Commlog Edit and is refused with `403` `not_author`. `CommClient` already replaces that `403`'s message
   with `MessageNoteEditForbidden` (who may change a note), so only the generated table and the fake's code change.
4. **Two refusals at sign-in.** Every operation refuses a certificate that no client is registered by (`403` `client_unregistered`; no
   certificate registers itself), and `createAuthSession` refuses a user that the communication settings' `ExcludedUserNames` names as a
   service account (`403` `service_account`). The first gets the same words as `client_not_trusted_for_users` (register this computer's
   certificate's fingerprint with the API) in `ApiTransport.GetForbiddenMessage` and in the connection settings tool's Test
   (`ApiConnectionTest`); the second: "The OpenPMS API does not sign people in as this user: it is a service account that programs use. Sign
   in to Open PMS as yourself." Neither names a patient or the user's name in the log (3.11).
5. **Required members of new nested objects.** `Contacted` (`State` NotYet, Tried or Reached; `DateTime`, `null` for NotYet) and `Booking`
   (`State` None, Scheduled or FirstVisitDone; `AptNum`; `AptDateTime`) are optional on a contact, but each member is required when the
   object is there. The generator names them `CommContactContacted` and `CommContactBooking` (an `allOf` inside `CommContact`, 3.2) and marks
   their members `[JsonRequired]`, so a server that sends one without its members has its answer refused as a whole, as for any required
   field (untrusted input, CLAUDE.md); CRM-1's hand-written reader skipped such an object instead.

**Added, and used now:** `Contacted`, `Booking`, `IsReferralSourceListed` and `ETag` (a list item's own) on `CommContact`; `ETag` on
`CommNote`; `ContactName` on `CommCall` and `CommVoicemail`; `listCommContacts`' `Contacted`, `Booking` and `ReferralSource` filters and its
`Sort` value `Source`; and `CreateAuthSessionRequest.LogSignIn` (optional), which the program never sends: it writes its own log-on and
log-off entries (3.5). The server now writes a log-off entry only for a session it logged on (`LogSignIn`), which answers 3.5's question:
the program's sign-out no longer leaves two log-off entries.

**Changed, and nothing to do:** `enrollFrontdeskDevice` (a shared device's operation, not the program's) refuses a certificate already
registered (`409` `already_enrolled`); the workflow's sending switch now fails closed and raises a `SendingStopped` alert with code
`sending_unreadable` (the Workflow window shows an alert's type and code as the API gives them, 3.7.1); the event stream checks each event
against the caller's permissions and keeps at most 4 streams per session (no stream was read then; the program reads one since
[API-EVENTS](../port-notes/API-EVENTS.md)). None of API-1's 14
and API-2's 29 operations changed in shape. **New, not used:** `countCommContactSources` (counts by lead source for reports: a later
package), the directory sign-in operations (for a client with no database access of its own), and the patient, intake, forms and health
history changes.

**The operations added now: `getCommSettings`, `updateCommSettings`, `listCommLiveCalls` and `assignCommCallNumber`**, and no others. They
are the whole of the contract CRM-1b adds: the practice's lead sources (12.4, 12.5.3), the inbox colours' thresholds (12.3; answer 5: the
API's setting, shared with the website, edited in Setup > OpenPMS API > Practice settings, its Communication section, as 3.10 says; since UI-ORG-1 in Setup > CRM),
On a call now and the call bar (12.3, 12.5.2), and Got their number? (12.5.2). Adding them with the pin puts every change of the generated
file in one reviewed package, and their client methods and fake handlers with it, tested at the client, so CRM-1b is windows and logic on
a client it does not change. 3.2's rule that each package adds the operations it uses holds: API-PIN2 adds their `CommClient` methods.
`listCommLiveCalls` and `assignCommCallNumber` are the same at both commits; `getCommSettings` and `updateCommSettings` are new (`CommSettings`:
`InboxClosedDays` 1 to 60, 4 by default; `ExcludedUserNames`; `LeadSources`, each 1 to 100 characters, unique without regard to case;
`DateTimeModified`, read-only; and the two thresholds). `updateCommSettings` is a `PUT` of a `...Settings` schema, so the generator also
writes `ApiSchemaFields.CommSettings` (types, limits, defaults), which the Communication section's fields take their limits from. `countCommContactSources`
waits for the package that reports on lead sources.

**How the callers are adapted:**

- **`CommExtras`** (crm.md 11.8: "When the pin moves, `CommExtras` is the one place that reads the generated properties instead"): each
  accessor reads the generated property (`Contacted`, `Booking`, `ETag`, `ContactName`), cleaned as before (`ApiTransport.CleanText`), the
  states kept as strings and an unknown one shown as given; `GetSource` goes, since the Source column already shows `ReferralSource`
  (`CommFormat.SourceText`); the `[JsonExtensionData]` partial declarations of `CommContact`, `CommCall` and `CommVoicemail` go.
- **`CommClient`:** `CommContactQuery.Source` becomes `ReferralSource`, sent as `ReferralSource` (not sent when null; sent empty for the
  contacts with none), and gains `Contacted` and `Booking`; `Sort`'s values include `Source`. New methods: `GetSettings` (with its `ETag`,
  kept under `/comm/settings`), `UpdateSettings` (a new body with only the changed fields, never the read-only `DateTimeModified`;
  `If-Match`; `412`, `400` `validation_failed` for a value out of range and `422` `red_not_after_amber`, each with its field errors as 11.6),
  `ListLiveCalls`, and `AssignCallNumber` (the call and the number; `Idempotency-Key`;
  the call moved, or `422` with the server's reason, such as a practice line's own number).
- **The CRM module** (`CtrlCrm`, CRM-1's windows): the source filter appears when the server's contacts carry `IsReferralSourceListed`
  (instead of a `Source` no server sends), offers the sources seen, as now, and sends `ReferralSource`; the Contacted and Booking columns and
  the list item's `ETag` (`CrmUi`) read the typed fields. Same controls in the same places: no layout change; CRM-1b replaces the filter's
  items with the practice's list.
- **Sign-in and the connection settings tool:** the two `403` codes of item 4.
- **API-1 (front desk) and API-2 (workflow):** nothing changes.
- **The fakes** (`tests/OpenPmsApiTests`): `FakeCommApi` sends `Contacted`, `Booking`, `IsReferralSourceListed`, the list items' `ETag`
  and `ContactName`, filters by the three new parameters and sorts by source, answers `not_author`, and serves `getCommSettings` and
  `updateCommSettings` (`ETag`, `If-Match`, `412`, `400` with field errors for a value out of range or a lead source, `422`
  `red_not_after_amber`), `listCommLiveCalls`
  (live, stale, off) and `assignCommCallNumber` (a practice line's number refused); `FakeApiServer`'s existing refusal switches
  (`RefuseSessionsCode`, `HealthRefuseCode`) answer `client_unregistered` and `service_account`; `FakeFrontDesk` and `FakeWorkflowApi` are unchanged. `CrmWindowGallery` sets the typed
  fields instead of `ExtraMembers`; its pictures must come out as before (compared, so no new approval is needed).

**Tests:** the generated file matches the pin (the existing test, and `generate_api_client.py --check`); `CommLogicTests`' reading of the
facts, the source and the item `ETag` on the typed fields, and a contact of the older specification (none of them) read without a column;
`CommClientTests`: the query parameters sent (invariant; an empty source sent empty, a null one not sent), settings read and saved with
their `ETag`, `412` and `422`, live calls, a number assigned and refused; `ApiTransportTests` and `ConnectionTestTests`: the two `403`
codes and their words; the session request carries no `LogSignIn`. The gate: a full build of `OpenDental.Local.slnf`, `OpenPmsApiTests`
targeted while iterating, and `tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput`; `element_inventory.py --check` and
`colour_literals.py --check` because `CtrlCrm` changes.

**Docs with the package:** `spec-pin.txt` and its comment; 3.5 (the doubled log-off answered); crm.md 11.8 (the typed fields,
`ReferralSource`), 12.9 (what waited for the pin, and its first gap: the thresholds are now the API's) and 12.14 step 2 (the operations
come with API-PIN2); the port note `docs/port-notes/API-PIN2.md`; the roadmap; no how-to and no release note line beyond the two sign-in
messages, which users can see.

**Moved again with CRM-1b (2026-11-30):** to the specification's `main` at `8488901ba236a6a0e973bb255eb8b8c62c17aab3` (still
`1.0.0-draft`, bundle SHA-256 `9fb8aabcef09b2c39c1a820e7d252331386a4c6982decea0e1821656da6867b7`). Compared as above for the operations the
program lists: only `CommSettings` changed, gaining `TextPollSeconds` (nullable, 15 to 3600: how often the server reads the messaging
provider's texts; no value lets it choose); `listWorkflowJobTypes` changed only in its description. `notifyCommText` (a relayed notice of a
new text, for the practice's website) is not added: the program does not call it. `CommClient.UpdateSettings` sends `TextPollSeconds` and
may set it back to no value; the fake API checks its range.

**Moved again with CRM-2 (2026-11-30):** to the specification's `main` at `e6e47bc2fb950911889eec6d9592947bf6990a02` (still `1.0.0-draft`,
bundle SHA-256 `7ecb2d4528b10e1198fe7c87e42585b6f33f2261db2dc1f3cb1d04aafaebc601`), the commit with the API's answers to CRM-2's two
requests ([crm.md](crm.md) 14.12): `CommLine.MaxPictureBytes`, and a text sent by `PatNum` or `Phone` filed under the number's contact. The
same commit changed placed calls (`Phone` and `PatNum`, `AnsweredByComputerNum`) and the inbox's `LatestInboundAnsweredBy*`: the program
lists none of the placed-call operations yet, so only `CommCall`, `CommLiveCall`, `CommInboxRow` and `CommTimelineEntry` gained fields
(nothing read them, nothing broke). CRM-2 added its eight operations ([CRM-2](../port-notes/CRM-2.md)); CRM-3b then added
`matchCommPhoneNumber` and the placed-call operations at the same pin ([CRM-3b](../port-notes/CRM-3b.md)), and the inbox reads
`LatestInboundAnsweredByUserNum`.

**The review's answers (2026-11-29):**

1. Wait for `InboxAmberMinutes` and `InboxRedMinutes` on `main`: they came in `229bce5d`, the pinned commit.
2. The API's limits apply (red at most 10080 minutes), and the program keeps no copy of the thresholds at all ([crm.md](crm.md) 12.15,
   answer 5): with the API unreachable the inbox is too.
3. Not in API-PIN2: the communication settings (lead sources, `ExcludedUserNames`, the thresholds) are edited in Setup > OpenPMS API >
   Practice settings, its Communication section, which CRM-1b builds as API-SET's first section (crm.md 12.15, answer 5); UI-ORG-1 moved it to Setup > CRM.

### 3.13 API-RECONNECT: a session that timed out reopens on the user's activity

The owner, 2026-12-13: "crm needs program restart for api connection. Can you reconnect automatically?" Until now a workstation signed in
for more than 12 hours (the refresh token's life, `auth.yaml` `createAuthSession`), or left idle past the practice's log-off-after-inactivity
(the session's `IdleTimeout`), lost every routed area, the CRM and the event stream until the user logged off or the program restarted: the
refresh's `401` ended the session, and `ApiConnection` never opened another for the sign-in (the old rule of 3.5). This section replaces
that rule.

**1. Telling a time-out from an early end.** The refresh's `401` does not say why the session ended, and once its token is gone the program
cannot read the session's `EndedReason`. The API's session (2026-12-13) confirmed what the program can rely on: `IdleTimeout` is in both the
create and the refresh answers (the practice's `SecurityLogOffAfterMinutes`; `null` when no limit is set); `ExpiresAt` is fixed at sign-in and
never moved by a refresh; and every refresh resets the idle clock. It also corrected (the same day) an earlier answer: the API honours
`Openpms-Background` on every request with a token, staff ones included, but not on `refreshAuthSession`, and an open event stream counts as
activity only at its opening request. The program nevertheless counts **every request as use**, background ones and the open stream
included: its last use is then never earlier than the API's, so a time-out it concludes is certain, and the only cost is that some idle
ends read as early (the user logs off once). Since 3.14 the `401` says how the session ended, and the program's own decision below applies
only when it does not (an API service from before). So the program keeps, for each session, from its issue and every refresh (`AuthSessionIssued` carries
`AuthSession`'s fields):

- **when it expires,** `ExpiresAt` counted on the workstation's clock as the access token's expiry is (3.5): its distance from the answer's
  `Date` (else from the time it arrived), added to the time the answer arrived: the latest the expiry can be on the workstation's clock, so a
  workstation clock that differs from the server's does not matter;
- **its idle time-out,** `IdleTimeout` (`duration-hms`; none when `null` or not a duration);
- **its last use:** when the last request of **any** kind that may have reached the API finished (its answer, or its failure without one),
  background ones, the event stream's and the refreshes included; only a `401` answer is not a use (the API refused it). The event stream's
  connection counts as in use from its open to its close;
- **the requests in flight,** each with the time it was sent.

When the refresh is refused with `401` (or there is no refresh token left), `ApiSession` decides at that moment, once, how the session ended,
and keeps it. It concludes a time-out only when it is **certain**; when unsure it is an early end:

- **Expired:** now is at or after the expiry as counted above;
- **Idle:** an idle time-out is set, now is at least that long after the last use, and no request still in flight was sent before the last
  use plus the time-out (such a request may have reached the API and kept the session alive);
- **Ended early** otherwise: revoked, signed out elsewhere, a reused refresh token, the client revoked, the user hidden, locked out or their
  password changed (the refresh refuses those, `refreshAuthSession`).

So with a 20-minute time-out, a user away 30 minutes while the event stream kept the session alive, and an administrator revoking it at
minute 25, the end is early: the stream's last use was minutes before, not 20. The decision is taken **when the end is found, never again
later**: deciding again at a later call would let a revoked session pass its expiry or its idle time and be reopened. The cost of certainty is
small and on the safe side: an end found within a second or two of its natural time (the answer's travel, the `Date` header's whole
seconds), or while a request sent before the end is still in flight, reads as early, and that user logs off and signs in again as before.
When a refresh answers without a new refresh token (the API's last one before `ExpiresAt`), the access token is used until it expires
rather than the session being given up early.

**2. Reopening.** `ApiConnection.GetSession` (every routed area, the CRM, the workflow alerts, the event stream and the queued recall syncs
use it) finds the sign-in's session ended and:

- **Ended early:** stays ended for this sign-in, as before: `ApiException` 401 with "The OpenPMS API session has ended. Log off and sign in
  again." Log off or user switch ends the sign-in, and the next sign-in opens a new session as always.
- **Expired or idle:** opens a new session for the **same signed-in user** (the same sign-in generation, the same `createAuthSession` the
  sign-in sends: `Method: Client`, the `UserNum`, the computer's name, the clinic), but **only on the user's activity after the old session
  ended**: the program's last activity (`Security.DateTimeLastActivity`, set by every key press and mouse move in any of its windows, so every
  call the user starts follows one) is after the moment the session ended (the expiry, or the last use plus the idle time-out),
  and, when the session had an idle time-out, within that time-out of now. Work the program does on its own (the event stream's background
  reconnect, the catch-up threads, the CRM's and the alerts' polls) gets the session reopened only when that holds; on an unattended computer
  it never does, so the idle time-out still means something (those requests keep a session alive on the API, which is why an end while
  they ran is read as early, part 1). Until then the call fails with `ApiException` 401 "The connection to the OpenPMS
  API timed out; it reconnects when you use the program." The new session's capabilities are read again, as at every open (3.9).
- **A reopen the API refuses** (an answer, `4xx`: the user hidden, the password changed elsewhere, the certificate no longer
  trusted) makes the end final for the sign-in, like an early end; the log gets the status and code only.
- **A user who is locked** (`423 locked_out` with `Retry-After`: somebody entered wrong passwords for them, perhaps on another computer) is not signed out. Every window says until about when, and that they
  are still signed in; what they typed stays. Nothing is asked of the API before that time is over (between 30 seconds and 5 minutes, whatever `Retry-After` says); the next call after it opens the session. The
  exception is an `ApiUserLockedException`, which is an `ApiUnavailableException`, so a save treats it as one that got no answer and was surely not done. The same holds for the sign-in's first session.
  At the start and right after a log on, where nothing is open yet, the text ends with "click Retry then, or let somebody else log on" instead (`MessageAtStart`). For the areas' fail-fast it is an answer: a locked
  user is never told that the API does not answer, and nothing else on the computer waits for it.
- **A reopen that gets no answer** (the API down) is tried again at a later call, never sooner than 5 seconds after the last attempt (a
  technical bound, so a constant), and never more than once per call: no loop.
- **One reopen at a time:** the first thread that finds the session reopenable opens the new one outside the lock (network I/O; log off takes
  the lock on the UI thread), as 3.7.1's first open does; the others wait for it (at most the open's own time limit) and get its session.
  A log off while it opens drops the new session (revoked) exactly as for the first open.
- **Logged:** "The OpenPMS API session N timed out (expired|idle); session M opened for the same sign-in." with session numbers only, and
  the early end and a refused reopen with status and code.

The ETags read in the sign-in are kept (they belong to the resources, not the session); the event stream is the sign-in's and opens through
whatever session is current, so after a reopen it connects again by itself (its background reconnect gets the new session only after the
user's activity, above); a stream whose session ended early stops for the sign-in as before.

**3. The CRM follows the connection** ([crm.md](crm.md) 11.1 and 11.5). `Ended` is final only for an early end. For a time-out, at each
refresh while the user is active the CRM asks for the session again and, once a new one is open, runs the full check (the capabilities and
permissions anew, as at sign-in); it is `Available` again, its module, windows and drafts kept. `NotServed` is no longer final either: it is
checked again at each refresh, like `Unavailable`, so the CRM appears when the API's communication part is turned on (or the service comes
back) without a new sign-in. The banner while it is ended says which: the time-out's "The connection to the OpenPMS API timed out; it
reconnects when you use the program." or the early end's "Log off and sign in again". The workflow alerts' poll treats a time-out as a failed
read (the Alerts menu's "?", polled again while the user is active) and only an early end as `Ended`.

**4. Security.** People still sign in to the program, never to the API, and no credential is sent: the new session's request is the
sign-in's, vouched for by the workstation's client certificate (mutual TLS, 3.4), and the API checks the user again (hidden, locked out,
service account) before it opens it. The 12-hour limit still bounds every session and so a stolen refresh token: a token is never extended,
and a new session needs the workstation's certificate, whose key does not leave its key store. The program renews only for the user still
signed in to it, after that user's own activity, and never after an early end, so a revocation is never undone. The idle time-out still ends
an unattended workstation's session; the program's own log-off-after-inactivity still logs the user off as before (which ends the sign-in).
Nothing here is obscurity: the decision rests on the session's own published fields and the workstation's clock.

**5. Tests** (`ApiReconnectTests`, the fake API and a clock the tests move): expired, then reopened on activity; idle, then reopened on
activity; ended early stays ended; a revocation while the event stream (or any request) kept an idle user's session alive stays ended; no activity after the end (background) opens nothing; a log off or a new sign-in opens nothing for the
old one; the API refusing the reopen stays ended; two threads at once get one new session; the decision taken at the end, not later; the
CRM from `Ended` to `Available` after a reconnect, from `NotServed` to `Available` when the capabilities list its operations, and its banner
texts.

### 3.14 API-SESSION-END: the API says how a session ended

The follow-up 3.13 left for a later batch (owner, 2026-12-14: "do all of the post deploy tasks now"). The specification
(OpenPMS-Dental-API `b258ec8`, its decision of 2026-12-14) and the service (OpenPMS-Dental-API-Service `65dfd01`) now say how a refused
refresh's session ended, and honour `Openpms-Background` on `refreshAuthSession` too. The pin moves to `b258ec8` (`AuthRefreshRefused`, the
only new type the program reads).

**1. Reading the refusal.** `refreshAuthSession`'s `401` is `AuthRefreshRefused`: the problem's `code` and, with `session_ended`, the ended
session's `EndedReason`. The transport reads it for that operation only and keeps `EndedReason` only when it is short and of safe characters
(at most 40 letters, digits and `_ - . :`, as a request ID, since it goes to the log; else ""; `ApiException.EndedReason`). `ApiSession`
still decides once, when the refresh is refused:

- `session_ended` with `Idle` or `Expired`: **timed out** (`Idle`, `Expired`), reopened on the user's activity as 3.13 part 2. The API's word
  is enough: the program no longer needs to be certain by its own clock.
- `session_ended` with `SignedOut`, `Revoked`, `RefreshReused`, `ClientRevoked`, or a reason the program does not know: **ended early**,
  final for the sign-in.
- `token_bound_to_another_client`: **ended early** (the workstation's certificate is not the one the session was issued to; the user signs
  in again).
- Anything else (`invalid_token`, `session_ended` with no reason, no code: an API service from before `65dfd01`): the program's own decision of
  3.13 part 1, unchanged, so a program of this release works with the service of the last one as before.

The checks that send nothing are unchanged: certainly past the expiry, or no refresh token left, is decided by the program's clock (3.13).

**When it ended** (for `MayReopen`, 3.13 part 2: the user's input must come after that moment): for `Idle`, the last **counted** use (part 2)
plus the idle time-out; for `Expired`, the expiry as 3.13 counts it; never later than now, and now when the program does not know the time-out
or the expiry. A moment later than the true one only asks for a later input, so an error waits for the user's next action, never the reverse.

**2. What counts as use.** The session keeps, beside 3.13's last use of any request (which its own decision still uses when the API does not
say), the **counted use**: what the API counts as activity. That is a request without `Openpms-Background` when it finishes (never earlier than
the API counted it), but a `401`; the event stream once, when the request that opens it is answered, and not when that request was marked
background; and a refresh that is not marked background. Only the moment of an `Idle` end uses it.

**3. `Openpms-Background` on the refresh.** The program refreshes when a call needs a token (a minute before the access token expires, or
once after a `401`). The refresh carries the flag of the call that needs it. The program's only background request is the event stream's
reconnect after a dropped connection (3.13; it already sends the header), so its refresh is marked too. Until `65dfd01` the service counted
every refresh, and a reconnect on an unattended computer restarted the idle time through its refresh. The other requests stay unmarked, the
polls included (the alerts' count, the CRM's refresh): they run only while the user is active in the program (3.5, [crm.md](crm.md) 11.5), so
they stand for the person at the computer, as the program's own log-off after inactivity does. Marked, they would let the session of someone
working in areas that do not use the API end and reopen at every idle time-out.

**4. Logged.** The transport's line for the refused refresh carries the reason beside the status and code (`refreshAuthSession: status=401
code=session_ended reason=Revoked request=…`); never a token or a body.

**5. Tests** (`ApiSessionEndTests`, the fake API telling the reason as the service does, and the 3.13 tests unchanged against the fake that
does not): `Idle` and `Expired` told by the API reopen on the user's activity even where the program's own clock would have read an early end
(a background request kept its clock fresh); `Revoked`, `SignedOut`, `RefreshReused`, `ClientRevoked` and an unknown reason stay ended,
past their 12 hours too; `token_bound_to_another_client` stays ended; `invalid_token` and `session_ended` without a reason keep 3.13's
decision; the moment of an `Idle` end follows the counted use (a background request does not move it); the stream's reconnect sends its
refresh with the header and a user's call does not; the transport logs the reason and drops one of unsafe characters (the program's own
decision then applies).

## 4. What changes for an office

None until a release routes an area (3.1), which needs the API: the office updates the API first and gives every computer its address.
Then, for that area: the same screens; an edit someone else saved first is
refused with a message instead of overwritten; the area waits for the API when it is down. Everything else is unchanged.

## 5. The end state

Everything the program saves and reads goes through the API, switched on in one release (owner, 2026-12-27), and each built-in report has an
operation of its own. User Query and report files with SQL of their own end with it. Then the workstation has no
database account at all, and the shared account the owner accepted on 2026-11-28 ("Every workstation holds the shared database account:
this is fine") is no longer needed. The design is [api-reads.md](api-reads.md).

## 6. Security by obscurity

The design follows the rule (CLAUDE.md, "Security"). Two different things are proven, by two different means (owner, 2026-11-29: "These are different things. The cert is for openPMS to API auth. User perm is gated by ad cred"): **the program** proves itself to the API with the workstations' shared certificate, whose key is in each one's key store and not exportable; **the person** is proven by their Active Directory credentials when they sign in to the program, and the API checks that person's permissions on every request. The API takes the person from the program's session request (`AuthenticatesUsers`); it does not see the Active Directory sign-in itself, so the person's identity rests on the program's sign-in, as it does for the database today. It removes item 10 of the roadmap's inventory ("Permissions checked only in the client") area by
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
| API-0 | The plumbing, no area routed (3.11): settings and Setup window (address, Test; the certificate is the database's), the `HttpClient`, sessions, capabilities, problem details, the generated client, the fake server for tests | the specification's first released version |
| API-0b | The API's address configured like the database connection (3.9): the setup package's connection page and `/APIADDRESS=`, the connection settings tool's OpenPMS API section (address, fingerprint, Test); the program's Setup > OpenPMS API window removed | API-0 |
| API-1 | Front Desk Devices (3.8): devices, enroll codes, settings, PINs, and Get a new PIN for the shared devices (assigned by the API, shown once). On the critical path of moving the CRM, the website and the tablets onto the API | API-0; the API's `frontdesk` part, and its operations for a new PIN (3.8) |
| API-2 | Workflow (3.7): jobs on or off with their settings, preview and run now, templates, the workflow settings (quiet hours, the alert task, sending), runs and history, alerts with the toolbar count (polled; the event stream later, 3.7.1). On the critical path for reminders after the cut-over | API-0; the API's `workflow` part, and its operations to turn a job on or off and preview it |
| API-PIN2 | The specification pin moved to its `main` with the communication settings (3.12): the program's code adapted to the changed names and codes, the four operations CRM-1b calls added to its client and the fake API; no layout change | API-2; before CRM-1b |
| API-SET | Practice settings kept by the API (3.10), from its settings catalog, each in its feature's setup ([api-practice-settings.md](api-practice-settings.md)): API-SET-1 the catalog, the existing screens moved to it and Setup > Forms and Notes > eForms' Settings and Patient App tabs; API-SET-2 forms' due rules; API-SET-3 online scheduling | API-0; the API's settings catalog |
| API-3 | The communication views the CRM needs (contacts, call log, texts, inbox), API-owned data, no table moves; the CRM design builds on it | API-0; the CRM design |
| API-4 onward, new features | The other features built on the API, its data its own from the start (for example its analytics, scheduling, forms and patient parts as the program gets screens for them), one per package, before any table moves | API-0 and the API part each needs |
| Table moves, after the new features | One area of existing tables per package, in the proposal's order unless the owner changes it when the first is planned: patients, appointments, documents (metadata; files stay in the file store), forms; then insurance and claims with the clearinghouse; then the rest. Each: adapters, the area's preference, its coverage test, its security log entries, a how-to | API-0 and the API's coverage of the area |
| API-RECONNECT | A session that timed out (its 12 hours, or idle) reopens on the user's activity; an early end stays final; the CRM follows (3.13) | API-0; nothing new from the API |
| MAINT-API-1 | Routine maintenance, the first area of existing tables routed, ahead of the order above (owner, 2026-12-04): the first-area machinery (the area switch in Setup > OpenPMS API areas, removed by MAINT-API-2, the start-up check, fail-fast, the coverage test, the write guard) and the maintenance adapters; design [maintenance-api.md](maintenance-api.md) | API-0; the specification's maintenance additions (its section 3) |

Order: new features first, then the table moves (owner, 2026-11-29, section 1). Each package gets its design section first, as every package does.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The program's API mode":

1. **Routing switch:** "Office-wide switch": an administrator turns each area on when the server serves it. Superseded on 2026-12-05: an
   area routes with its release, on every computer, with no switch (3.1).
2. **The API down:** "Unavailable until back": no fallback to the database (3.3).
3. **Edits saved first elsewhere:** "Refuse with a message" (3.3).
4. **Workflow alerts:** "All see, Setup acknowledges" (3.7).
5. **Workstation certificates:** "All work stations share the same cert. Same as for db cert": the database's shared client certificate
   (3.4).

The owner's answers to API-0's questions (2026-11-29):

6. **The specification's licence:** "Keep GPL-3.0-only": the generated types stay GPL version 3 only, named in NOTICE (3.2). Superseded on 2026-12-05: the specification and this repository's own code are under the GNU AGPL version 3 or later ([owner-questions.md](../decisions/owner-questions.md), "AGPL for the fork's code and the API specification").
7. **The certificate and the user:** "These are different things. The cert is for openPMS to API auth. User perm is gated by ad cred"
   (section 6).
8. **The connection settings tool** keeps saving the API address (`/apiaddress`, `/apioff`, 3.4).
9. **TLS 1.3 only** (3.3): API mode needs Windows 11 or Windows Server 2022 and later on every workstation.

Raised with the API's session (API-0): an identity of the practice or database in `GET /capabilities` (3.4); distinct `401` codes for an
expired token and an ended session (3.5); no `UserLogOnOff` entry on the sign-out of a `Client` session (3.5); how a service principal gets
its token (3.5).

Review of API-0's design (2026-11-29, one read-only reviewer): 26 findings, applied above: routed areas never fall back to the database
when the capabilities change (3.1); the `403` message from the operation's `x-permission` (3.3); lazy single refresh and the workstation's
clock (3.5); what the certificate and the sign-in each prove (6); `401`, sign-out time, revoke for Test and the doubled log-off entry (3.5); TLS 1.3 needs Windows 11
(3.3); answer rules for `204` and `getHealth`'s `503`, HTTP/1.1 (3.3); `ETag`s of list items and the bounded store (3.3); "served" defined
(3.1); Test's own client (3.9); the address rules in DataConnectionBase (3.11); the program's own rewrites of the file and the tool's save
path and launch (3.4); the address of another practice's API (3.4); logging (3.11); the certificate seam and the CA file's several
certificates (3.11); the SHA-256 shown (3.9); 3.8 up to date; the licence's real consequence and NOTICE (3.2); the generator reasoning
(3.2); service tokens (3.5); the static state named (3.11).

Review of API-1's design (2026-11-29, one read-only reviewer): 13 findings, applied in 3.8: `NullFields` checked against the fields whose
schema allows `null`, a contradiction or an empty `PUT` refused, every `PUT` body new; the practice's IANA zone through Windows' ICU in NLS
mode; the PIN window's life cycle (nothing closes or repeats while the call is in flight, the `401` resend allowed); answer buffers of a
secret cleared, the window excluded from screen capture, no message box, a fictional PIN in the pictures, the enroll code treated alike;
the menu items set both ways at every sign-in; per-window operation lists; messages for an ended session, the configuration, `403` without
a permission and `429` without `Retry-After`; visible users only; settings' units from the format alone, the specification's defaults, a
hidden user kept, the `PUT` answer's `ETag` kept; paging cut shown and duplicates removed; clinics (off: never sent; `null` for none; the
user's clinics); the enroll code's lifetime counted from the answer's `Date`; the `ETag` forgotten after Revoke and Unlock; the docs.

Raised with the API's session (API-1): what a repeated `Idempotency-Key` gets for `assignFrontdeskPinMe` and `assignFrontdeskPin`, whose
answers are not kept for replay; whether `listFrontdeskDevices` without `State` includes revoked devices; whether a Security Admin's front
desk lists are practice-wide when the session was opened in a clinic; marking the time clock's settings fields deprecated in the schema.

Review of API-2's design (2026-11-29, one read-only reviewer): 14 findings, applied in 3.7.1: a poll counts as activity on the API session,
so it is skipped while the user is inactive, and an ended session says so on the button (a background marker for client sessions is a
question for the API's session); the poll on a thread of its own, never inside `CheckAlerts`, and the session opened outside the
connection's lock; lists that name patients read one page at a time; bounds on the server's schema (`$ref` hops, depth with the rows
windows, fields, enums, texts, patterns with a time limit) and on the time zone's name; field errors carried by `ApiException`; the
calendar's `ETag` per clinic; a nested object sent whole; new jobs saved off and previewed, `StartAt` moved back asked first,
`job_type_unavailable`, `Unconfigured` and `AllowsMultiple`; alerts open first, the count in one request, `Next` never followed; 3.7 and
section 8 brought in line; the tests, how-to, gallery and port note named; the toolbar button's rebuild and why it is not the Alerts menu;
where the state lives; permissions mapped by exact name.
