# Roadmap

Planned work, as agreed with the owner. Each item is scoped with the owner and starts with a design document in
[specs/](specs/) before any code (CLAUDE.md, "Design before code"). The owner's decisions are in
[decisions/owner-questions.md](decisions/owner-questions.md).

Status on January 1, 2027.

## Where it stands

- **Independent of Open Dental Software, Inc.:** no eServices, registration keys, update servers or help browser; `NoHqTests` checks on every run that nothing calls Open Dental's servers.
- **Open Dental features through 26.2** (of 26.2 a choice of the changes) on Open Dental's 26.2.0 schema. A database of Open Dental 24.3.63, 25.3.48 or 26.2 fits; the tool that moves one to the new server isn't finished yet.
- **Version 1.0.4 is the current release** (January 1, 2027; [download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v1.0.4), [release notes](release-notes/v1.0.4.md)): the program works through the practice's own OpenPMS API server, you sign in with your Windows account, and what a colleague saved meanwhile is not replaced without a word.
  **It is for new practices, and needs that server, on Linux, and a Windows domain** ([set up a new practice](how-to/set-up-a-new-database.md)).
- **A web app is being built** in the open ([OpenPMS-Dental-Web](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web)), for a browser on any computer or tablet of the practice, through the same server. It can't be used in a practice yet (January 1, 2027).
- **Not code-signed yet:** releases are unsigned, so Windows SmartScreen may warn about them and Smart App Control may block them. How to
  check a download: the [code signing policy](code-signing-policy.md); what the program sends and when: the
  [privacy statement](privacy.md); how to report a security problem: the [security policy](../SECURITY.md).
- **The UI refresh is done** ([plan](specs/ui-refresh-plan.md), 2026-11-24): new colours, controls, window frame, Fluent icons, Segoe UI 9 pt, every window laid out on one spacing grid, calendars in the new style and a progress ring.

What comes with 1.1, which is not published yet, is in [its release notes](release-notes/v1.1.md); what `main` has after it, in [the next version's](release-notes/next.md).

## Planned

Not scheduled yet; the owner sets the order. The designs of work that is already built (the CRM, PREDET, SREL) are under "Built from
these designs", below.

### The wiki becomes an internal site

Owner, 2026-12-22: "Completely revamp wiki actually. OD's wiki is not very good. We also want to have all of the clinic's documents in the wiki." and "Just remove the wiki entirely. revamp it as an internal site."
A site used in a browser, for how-to pages and policies, the practice's files, and licenses and contracts with a reminder before they expire; who reads what is set by folder; no patient documents. It is built beside the
OpenPMS API, not in this repository. The program has lost its wiki already (owner, 2026-12-30) and links to the site once it is there ([design](specs/wiki-removal.md); [decision](decisions/owner-questions.md#the-wiki-goes-before-its-site-is-ready-2026-12-30)).

### Several offices together

The old Central Manager has left the source (owner, 2027-01-01, [what went](specs/central-manager-removal.md)). A new one comes later in the web app and in the Windows program alike, over the offices' own OpenPMS API servers, as a design of its own.
It has to have **a patient transfer between offices that works** (owner, 2026-12-22: "redesign it and make it fully functional"): from one office's server to the other's. The old one wrote sheets into the other office's database, and nothing there could finish it.

### Scribing: dictation, structured drafts and ambient notes

Owner, 2026-11-26: "add some scribing features with OSS voice-to-text local model"; redesigned 2026-11-30.

- **Speech to drafts staff accept.** Dictation into notes and note templates, and into structured data: perio charting (live), existing
  conditions, endodontic measurements, treatment plans, completed procedures, next steps, lab slips, prescription drafts and medical
  history flags; claim narratives, referral letters and visit summaries written from the notes; ambient recording for consultations,
  opt-in with the patient's consent (hybrid, owner, 2026-11-30). Nothing is filed without the speaker's acceptance.
- **One transcription computer.** Workstations record to the practice's file share and create a job in the OpenPMS API; a service on
  the practice's GPU computer transcribes with Whisper (local). Open PMS reads fixed-shape speech with rule-based readers (local), and the
  OpenPMS API makes summaries and structured drafts through Anthropic's API when the office turns that on. A one-minute dictation is a transcript in about
  3 to 5 seconds, a Claude draft in about 10 to 30; a live perio phrase in 1 to 2.
- Design: [specs/scribing.md](specs/scribing.md) (redesigned 2026-11-30; the owner's answers in its section 15; refined 2026-12-19:
  quote-checked drafts, fast output for chairside kinds, cached instructions, Claude Opus 5.5 for every kind; refined 2026-12-21: the
  screens, a worn microphone whose buttons start perio, observations or treatment, observations live on the tooth chart), packages
  SCRIBE-1 to SCRIBE-8, in the order notes, perio, observations, treatment, the rest. The OpenPMS API's speech part is built, and so is the
  transcription service, in its own repository; SCRIBE-1 is built
  ([design](specs/scribe-1-dictation.md), [port note](port-notes/SCRIBE-1.md)); perio by voice (SCRIBE-5,
  [port note](port-notes/SCRIBE-5b.md)), summaries and filled note templates (SCRIBE-3, [port note](port-notes/SCRIBE-3.md)), and claim narratives, referral letters and
  visit summaries (SCRIBE-7, [port note](port-notes/SCRIBE-7.md)) are built, and so are observations on the tooth chart by voice (SCRIBE-2,
  [port note](port-notes/SCRIBE-2b.md)), treatment (SCRIBE-4, [port note](port-notes/SCRIBE-4b.md)), next steps, lab cases and medical history (SCRIBE-6,
  [port note](port-notes/SCRIBE-6.md)) and recorded visits (SCRIBE-8, [port note](port-notes/SCRIBE-8.md)). The API's later Features are used where it lists them: play from a passage, any
  note filled into a template, Write Again as a change to the draft ([port note](port-notes/SCRIBE-API.md)).
- **SCRIBE-0 done (2026-11-29):** Whisper.net with its Vulkan and CPU runtimes, the program's speech layer and the benchmark
  ([report](reports/2026-11-29-scribe-benchmark.md)): large-v3 q5_0 recommended as the default. The packages and the layer,
  which no screen used, were removed on 2026-12-21; the benchmark's tool is in `scribe-speech-to-text`.

### The OpenPMS API (replaces the Rust Middle Tier plan)

Owner, 2026-11-28: "our plan today will replace the prior The Middle Tier plan." The server component the program will talk to is the
OpenPMS API: an HTTP API (REST and JSON, described in OpenAPI 3.1, shape-compatible with Open Dental's published API) whose specification
is published in the [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) repository, starting with its
[proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md). It replaces the plan of
2026-11-26 for a Rust Middle Tier carrying the Middle Tier's messages: that protocol calls any business method by name, sends the user's
password in every request and checks no permissions on the server, so it is neither extended nor written again.

- **New areas take the API path; existing areas move to it whole** (owner, 2026-11-30, qualified 2026-12-10, a standing rule): a whole new
  area of the business (equipment maintenance, the CRM) reads and writes through the OpenPMS API from the start; an addition to an existing
  area follows that area's path, so no area is split, and an area moves to the API whole, in one
  release. The program becomes a thin client over time.
- **An "API" mode in the program**, at the point every business method already passes through; since version 1.0 the only mode at a practice.
  An area moved to the API with the release that routes it, on every computer, with no setting to turn on (owner, 2026-12-05); from then
  on it needed the API: when the server does not serve the area, the area is unavailable and
  says why, and it never runs against the database again. The methods that write a table moved together, so each table had one writer
  at a time. The first was routine maintenance (0.3, [MAINT-API-2](port-notes/MAINT-API-2.md)); with the version that works only with the API server all the others have moved
  ([what a practice does for it](admin/move-to-the-openpms-api.md)).
- **The end state, reached with version 1.0:** workstations hold a certificate instead of database credentials, and only the API connects to the database.
- **Workflow in the program** (owner, 2026-11-28: "have UI in openPMS to show workflow failed. so staff know"; 2026-11-29: "Open PMS
  Windows app would also show what workflow is on and settings associated with them"): a Workflow window over the API's workflow part:
  its jobs (appointment reminders, recalls, follow-ups, staff lists, the call report, the missed-call follow-up) on or off with their
  settings, a preview of what a job would send, templates, the workflow settings (quiet hours, alert delay, calendar, sending), runs and
  history, and its alerts (seen by everyone with a toolbar count, acknowledged with Workflow Setup). Package API-2: the program's window on the
  reminders the OpenPMS API sends ([specs/openpms-api-mode.md](specs/openpms-api-mode.md), section 3.7). **Status:** done
  ([API-2](port-notes/API-2.md), [how-to](how-to/use-the-workflow-window.md)); since API-EVENTS the alerts count is read again as the
  API's events come.
- **The API's permissions** (owner, 2026-11-29: "Add fork-only permissions for each (contacts, recordings, workflow setup, analytics
  drill-down)"): Communication Contacts, Notes and Inbox, Listen to Call Recordings, Workflow Setup and Analytics Drill Down
  in the program's security tree, granted per user group, and fork step 2026112801 granting the first, third and fourth to the
  groups holding the permissions that stood in for them ([specs/openpms-api-permissions.md](specs/openpms-api-permissions.md)).
  Since 2026-12-05 (owner) step 2026120520 gives Listen to Call Recordings to the Admin group (every group with Security Admin) by default;
  released in 0.3.
  **Status:** done (package API-PERMS, [port-notes/API-PERMS.md](port-notes/API-PERMS.md)): built and through the gate on Windows on
  2026-11-29, with `new-database.sql` regenerated; released in 0.2.
- **Front Desk Devices** (owner, 2026-11-29: "This should be in openPMS windows app"): a window in the program for the API's
  shared front-desk devices (tablets used for check-in, forms and chairside): an administrator creates a device's one-time enroll
  code (`POST /frontdesk/devices/EnrollCodes`), lists and revokes devices; each staff member gets their own PIN for the shared devices (assigned by the API, shown once; "Get a new PIN" when forgotten) (a few tablets for the whole practice, not one per person)
  (`POST /frontdesk/pins`) under their own user. API-owned data, so a new feature in the API mode's order (after API-0, as
  API-1); a practice moving its devices onto the API needs it first, as no other client sets these up.
  Moving the CRM, the website and the tablets onto the API waits for it (owner: "Wait for the Windows app").
  **Status:** built (package API-1, [port note](port-notes/API-1.md), [how-to](how-to/manage-front-desk-devices.md); released in
  0.2).
- **The API address configured like the database connection** (owner, 2026-11-29: "why not configure API endpoint the same way db is
  configured"): package API-0b moves the address, the certificate's fingerprint and Test from the program's Setup > OpenPMS API window to
  the setup package's connection page (`/APIADDRESS=`) and the connection settings tool, and removes that window
  ([specs/openpms-api-mode.md](specs/openpms-api-mode.md), section 3.9). **Status:** done (package API-0b,
  [port-notes/API-0b.md](port-notes/API-0b.md)); released in 0.2.
- **Practice settings kept by the API, edited in the program** (owner, 2026-11-29: "The 8 PM–8 AM setting should be extracted as settings
  in openPMS. Apply this type of extraction in the future too."): every API part's settings are entries of the API's settings catalog,
  each part edited in its feature's setup ([specs/api-practice-settings.md](specs/api-practice-settings.md);
  [specs/openpms-api-mode.md](specs/openpms-api-mode.md), section 3.10). The rule itself is in CLAUDE.md.
  **Status:** API-SET-1 to API-SET-3 built, released in 0.4 (below).
- **The full migration** (owner, 2026-12-22: "Start the full API migration"): every area the program still writes itself, in twelve tracks, then its reads
  ([specs/api-migration.md](specs/api-migration.md)). **Status:** done, in version 1.0: every area's saves and reads. No computer has a connection to the database any more. What is left is to take the way through the database out of the program's code. Not in it: HL7 messages, sending claims through CDAnet, the calculation of the EHR measures.
- The Middle Tier server (`OpenPmsDentalServer`) is left out of the release; the API takes its place.
- Design: [specs/openpms-api-mode.md](specs/openpms-api-mode.md): new features were built on the API first (owner, 2026-11-29: "We'll start with new features"), and the existing tables moved after them.

### The clearinghouse through the OpenPMS API: what follows

The API is the practice's clearinghouse since CH-API, and claims it would enter on a payer's website wait for staff since HELD-CLAIMS
(below, "Released in 0.4"). The follow-ups' design (the owner, 2026-12-10: "Finish clearinghouse follow-ups"; decided
2026-12-10, [specs/clearinghouse-followups.md](specs/clearinghouse-followups.md)) has seven packages: CH-MAIL, CH-PAYERS, CH-INTERVENE,
API-EVENTS, CH-270 and CH-ATTACH are built (released in 0.4), and so are the payer's claim number kept on the claim (CH-PAYERNUM;
the owner, 2026-12-10: "Yes, plan it") and a patient found by it (CH-CLAIMSEARCH). Radiographs never go by fax, so that setting needs
nothing.

- **Built:** retrying a failed delivery from Claims to Send (CH-RETRY, the API's `retryClearinghouseDelivery`, warning when the API's
  `MayBeWithPayer` says the payer may already have the claim; the owner scheduled it 2026-12-12; released in 0.4,
  [port note](port-notes/CH-RETRY.md)). The API's service builds the retry and `MayBeWithPayer` in its own session.

### CareCredit, rebuilt direct to Synchrony

Owner, 2026-11-28: "Rebuild it (vendor-direct list is right)" ([decisions/owner-questions.md](decisions/owner-questions.md)). CareCredit
patient financing (QuickScreen prescreening, one patient or a nightly batch; credit applications; cardholder lookup; purchases and
refunds from the payment window) worked through Open Dental's closed `Bridges.dll` and its servers, which held the Synchrony credentials.

- **Built (2026-10-19):** an in-repo client for Synchrony's Integrated Hosted Solution and Patient Data Service
  (`OpenPmsDentalBusiness/Bridges/CareCredit/`), with the office's own partner credentials and the OAuth client-credentials grant, the
  pending-result poll and the batch QuickScreen as jobs on a chosen computer, and its tests (`tests/VendorDirectTests/CareCredit/`). It
  never contacts an Open Dental host. Built against the public material: it ships configurable but disabled, and **Enabled** unlocks only
  after **Test connection** succeeds with the office's credentials. The Daily Payments report has its Show merchant fees option.
- **Moved to the OpenPMS API (OS-VENDOR, 2026-12-12; owner: "Whole connection in API"):** the credentials, the token, the pages, the
  pullbacks, the poll and the batch run in the API; the program opens the pages it returns ([port note](port-notes/OS-VENDOR.md)).
- **Partner-gated:** Synchrony's API reference, sandbox, partner code and production approval are behind its partner login; the office
  applies for partner access (merchant enrollment, a merchant number per location) before the client can be tried against Synchrony.
- **Still to do:** the four Open Dental 25.2 and 25.3 CareCredit items the port had excluded (merchant fee adjustments, the Self-Service
  link, the transactions' Net Amount column, and 25.3's merchant refund adjustment type), with the Daily Payments report's CareCredit fees
  checked ([specs/port-backlog.md](specs/port-backlog.md)); the design [specs/vendor-direct/carecredit.md](specs/vendor-direct/carecredit.md)
  (a draft of 2026-10-18) refreshed against the program first.
- **Moves to the OpenPMS API:** the poll and the nightly batch become API jobs with the credentials in the API's key store (OS-VENDOR,
  [specs/od-service-jobs-api.md](specs/od-service-jobs-api.md), released in 0.4).

### Open Dental 26.3

When Open Dental marks it stable: `main` moves to its schema and its features are re-implemented from its public documents, as 24.4 to
26.2 were ([specs/features-26.2.md](specs/features-26.2.md)).

### Code signing through SignPath Foundation

Owner, 2026-12-13: "Lets do the sign path route in parallel", then "Don't apply yet. We need to build some reputation". The design
([specs/code-signing.md](specs/code-signing.md)) audits the project against SignPath Foundation's conditions, lists the reputation steps
with a check for each (its section 4), and plans the signing of releases on GitHub with the owner's approval of each one. The owner applies
when those checks pass; until then releases stay unsigned ([code signing policy](code-signing-policy.md)).

### Remove security by obscurity

Owner, 2026-11-28: "General security rule: remove security by obscurity. Openpms doesn't do this today, but we want to move towards
it." Security may rest only on what holds when an attacker knows exactly how the program works: authentication, authorization checked
where the user cannot reach it (the server, the database), encryption whose keys are in a key store (DPAPI, the Windows certificate
store, a secret the office supplies), and database permissions. Inventory of 2026-11-28, from the code.

**Stored credentials and secrets (items 1 to 6) are deferred** (owner, 2026-11-28: "for 3p credentials and secrets, leave it as is"):
they stay as they are until the server keeps them. Since version 1.0 a computer reads its lists through the OpenPMS API, which gives a secret only to a person or a window that needs it ([how](port-notes/READS-L1.md)); the program's own keys below are still there. Items 7
to 10 and 12 are planned, each with a design before it is built (item 10 is the OpenPMS API itself); item 9 is done; item 11 is accepted. Nothing new relies on
obscurity meanwhile.

| # | What | Where | Today | To do | Size |
|---|---|---|---|---|---|
| 1 | Stored secrets (`osd1$`): bridge, SFTP and clearinghouse passwords, QuickBooks Online and PDMP tokens, the `*MySqlPassHash` preferences, service configs | `CodeBase/Crypto/SecretBox.cs`, through `Secrets` (65 calls) | AES and HMAC with every key derived from a constant in the source ("public by design", `CodeBase/Crypto/README.md`) | A key in a key store: DPAPI per machine for local files, a key the office keeps for values in the database; re-encrypt on upgrade | L |
| 2 | E-mail account and X-Charge passwords, the old e-mail refresh token | `MiscUtils.Encrypt`/`Decrypt` (18 calls) | AES with a literal key and a zero IV | As item 1, re-encrypting the stored values | M |
| 3 | Three more copies of item 2's key | `ConvertDatabases3.cs`, `FormEhrEncryption.cs`, `FormEcwDiagAdv.cs` | The same literal key | Removed with item 2; the conversion only decrypts | S |
| 4 | Central Manager's stored database passwords | `CentralConnections.Encrypt`/`Decrypt` | **Done:** gone with the Central Manager ([central-manager-removal.md](specs/central-manager-removal.md)) | | S |
| 5 | The eCW diagnostic's database login | `FormEcwDiag.cs`, `FormEcwDiagAdv.cs` | A vendor user and an encrypted password in the source | The office enters it; kept in DPAPI | S |
| 6 | Another program starting this one signed in (the Central Manager did, which is gone) | `FormOpenDental.cs` (`OdPassObfuscated`, `MySqlPassObfuscated`) | Passwords on the command line, under item 1's fixed key, visible in the process list | A one-time handoff instead of the passwords | M |
| 7 | Signatures on treatment plans, payment plans, procedures, notes, eForms, sheets and chart letters (about 15 places) | `SigBox.EncryptSigString` | The signature's points encrypted with an unkeyed MD5 of the signed data; "valid" means it decrypts, so anyone who can change the row can re-sign it | A real signature (a per-user certificate in the Windows store) or a keyed check where the user cannot reach the key | L |
| 8 | The security log's hash | `SecurityLogHashes` | Unkeyed SHA-256 shown as tamper protection | Done in 0.2 ([SECLOGHASH](port-notes/SECLOGHASH.md)): no hash is written or checked; the protection is that only the program's administration may change or delete entries | M |
| 9 | Permissions "only used at OD HQ" (`ChanSpy` and 17 more) | `GroupPermissions.cs` | Hidden from the Security window, but granted by Set All and checked; only `EditReadOnlyTasks` guards something (task editing) | **Done** (HQPERMS, [specs/reserved-hq-permissions.md](specs/reserved-hq-permissions.md)): 17 reserved and refused, the enum values and rows kept; `EditReadOnlyTasks` shown under Tasks (owner, 2026-11-29: "Show it under Tasks") | S |
| 10 | Permissions checked only in the client | 966 `Security.IsAuthorized` calls in the program against 48 in the business layer; the Middle Tier runs any public method, raw SQL included | A modified program skips them | Checked on the server: the OpenPMS API (above) | L |
| 11 | Every workstation holds the shared database account | `DbConnectionConfig.cs` (DPAPI on the machine) | Any Windows user or process on the computer has the account's full rights; the database enforces none of the program's permissions | None: accepted (owner, 2026-11-28: "Every workstation holds the shared database account: this is fine"). It ended with version 1.0, which works only through the OpenPMS API: no computer needs the account any more, and it is [locked on the server](admin/move-to-the-openpms-api.md#the-first-days) | — |
| 12 | Fixed passwords that unlock Database Maintenance tools | `FormDatabaseMaintenance.cs` | The same password in every copy of the program, printed in Open Dental's manual: Family Balance (`ConversionsDepartment`), Special Character Fix, Redundant Indexes and the replication-unsafe fixes, Insurance Plan Type Change | Family Balance's removed in OS-BILLING ([port note](port-notes/OS-BILLING.md)): the Family Balancer runs in the OpenPMS API, which requires Security Admin. Insurance Plan Type Change's, and Check Insurance Plan Fees', removed in RULES-B ([port note](port-notes/RULES-B.md)); the others to be replaced by a permission, each with a design | S |

Still to decide: the imaging capture settings' check (`GatedSettingsHash.cs`) and the chart letters' file hash
(`ChartLetters.LogHashMismatch`), unkeyed hashes kept in the database to notice outside changes, which detect but cannot protect; eCW
mode accepting the stored unsalted MD5 as the password (`Authentication.cs`); the Middle Tier calling any method named `HashPassword`
before the credentials are checked (`DtoProcessor.cs`); and the Middle Tier server's database passwords in plain text in its
configuration file. The row hashes (`SecurityHash`) are gone since 0.1.1, and the security log's hash since 0.2: nothing
computes or checks them.

### Smaller items

- **The consistency fixes** (owner, 2026-12-11: "all recommended"): a claim's delivery state with Send Again (CH-DELIVERY), one alert list
  (ALERTS-ONE), one payer list (PAYERS-ONE), the carrier as the one place for a payer's address and tax ID (CH-PAYERCARRIER, with the API's
  change) and the insurance check at the Scheduled Processes time (INSCHECK-TIME, with the API's change; all five built, released in 0.4)
  ([specs/consistency-fixes.md](specs/consistency-fixes.md)).
- **Scheduled Processes' Recall Sync and Statements rows**: Open Dental ran them in its service, which Open PMS does not ship, so nothing
  runs them; the window says so (INSCHECK-TIME). The OpenPMS API runs both itself, and the API part of Ins Verify Batch's Create
  Adjustments and Change Ins History is written now, all in one design (owner, 2026-12-11 and 2026-12-12;
  [specs/scheduled-processes-api.md](specs/scheduled-processes-api.md)). The HIE export follows the
  same rule: periodic work runs in the API, never on a program computer (owner, 2026-12-12). The statements area, aging and Merge Patients
  go through the API on the program's side: **built**, released in 0.4 (SP-STMT, [port note](port-notes/SP-STMT.md)), with the API's side.
- **The program's other periodic jobs move to the OpenPMS API** (owner, 2026-12-12: "One design, after SP (Recommended)"; "Close gaps
  from open Dental's service"; design: [specs/od-service-jobs-api.md](specs/od-service-jobs-api.md)): one design places each as an API
  job, with an order, built after the Scheduled Processes packages. Today on every program computer: the
  maintenance reminders' alerts, the inventory alerts, the Canadian ITRANS carrier list. On one chosen computer: claim report retrieval
  for other clearinghouses, Podium invitations, CareCredit's results and daily batch, PaySimple's ACH status, the clock check. Set up but
  run by nothing (Open Dental's service did): the HIE export and claim snapshots at a set time (OS-DATA, released in 0.4,
  [port note](port-notes/OS-DATA.md)), aging at a set time, dynamic payment plan
  charges, automated recurring and repeating charges (these go with the billing engine, after statements), Transworld, the e-mail inbox
  check. Kept as they are (owner, 2026-12-12): the ITRANS carrier list and the other clearinghouses' report retrieval. Podium, CareCredit,
  PaySimple's ACH status and Transworld: built, program and API, released in 0.4 (OS-VENDOR, [port note](port-notes/OS-VENDOR.md)).
- **The program's periodic work catches up after downtime** (owner, 2026-12-13, the common rule; CATCHUP-PROG,
  [specs/catch-up-program.md](specs/catch-up-program.md)): claim reports at a time of day, task reminders missed while idle, the
  empty job scheduler's removal and deferred predeterminations at the next sign-in (with the OpenPMS API's
  `listDueWorkflowPredeterminations`) are built, released in 0.4 ([port note](port-notes/CATCHUP-PROG.md)).
- **Performance** (owner, 2026-12-12: "program can be very sluggish"; the [study](reports/2026-12-12-performance-study.md)): API calls that
  do not freeze, a faster start-up and fewer queries: **built**, released in 0.4 (PERF-FIX, [port note](port-notes/PERF-FIX.md), design
  [specs/performance-fixes.md](specs/performance-fixes.md)). Claims to Send's report retrieval as an API job was not chosen.
- **Where UI elements go** (owner, 2026-12-02). Rules for every element the program adds on top of Open Dental (one home per
  feature, setup in the Setup menu, counts only on the main toolbar, shown from local facts), Open Dental's own left as they are; then
  package UI-ORG-1 brought the program's additions so far into line with the owner's answers: **done**, its gallery
  approved (2026-12-02), released in 0.2.1 ([specs/ui-organization.md](specs/ui-organization.md); [port note](port-notes/UI-ORG-1.md)).
- **The program's own other rows in Open Dental's tables** (owner, 2026-11-29: "All as recommended", crm.md 12.15 answer 9). Every setting
  of the program's own has left Open Dental's `preference` table for its settings table `forksetting` (FORKSET, FORKSET-2: done, below);
  the migration bookkeeping rows stay in `preference` for good (the design and the migrations README say why). The program's own
  permission grants in `grouppermission` (every `PermType` from 10000) and the release channel's `documentmisc` rows (types 100 to 103) move
  to fork tables of their own (owner, 2026-12-12: "Do the program's own permission numbers and release rows still in Open Dental's tables";
  package FORK-ROWS, design [specs/fork-rows.md](specs/fork-rows.md), decided 2026-12-12; the release rows are also written where older
  releases look for one release, then removed in FORK-ROWS-2; the API serves both tables' grants as one `/grouppermissions`). FORK-ROWS-1
  is built, released in 0.4 (steps 2026121241 and 2026121242, [port note](port-notes/FORK-ROWS.md)); FORK-ROWS-2 comes in the release after it.
- **Each patient has a different e-mail address** (UNIQUE-EMAIL; owner, 2026-11-25, deferred 2026-11-26, decided 2026-12-05): no two
  patients share an address (Non-patient, Archived and Deleted charts exempt), enforced by the patient portal column's unique key, which a schema step sets (the one
  exception to Open Dental's tables); a save that hits it gets the program's message, "same for family" copies phones only, and the upgrade
  first lists patients who share an address for staff to correct. **Done**, released in 0.3 ([port note](port-notes/UNIQUE-EMAIL.md), design
  [specs/unique-patient-email.md](specs/unique-patient-email.md)); the OpenPMS API keeps the same rule (2026-12-05, specification OpenPMS-Dental-API e150d38 and 9e26920): `createPatient` and `updatePatient` answer `409 email_taken`, the patient registration never sets an address another chart holds, and the new-patient intake reuses the same person's prospective chart or answers `EmailInUse`.
- **Capture settings without hex numbers** (IMG-CAPLABEL; owner, 2026-12-05): the sensor driver names its custom capabilities through
  TWAIN's label messages (twain-contract 1.6, by the source's own project), and Capture settings shows them as lists instead of numbers
  such as `0x8001`. **Done**, released in 0.3.1 ([port note](port-notes/IMG-CAPLABEL.md), design
  [specs/capture-capability-labels.md](specs/capture-capability-labels.md)); the names appear once a 1.6 source is installed.
- **Compressed DICOM decoders**, only if such files turn up: JPEG Extended and Lossless, JPEG 2000 and JPEG-LS, through a thin layer over
  libjpeg-turbo, OpenJPEG and CharLS, plugged into the in-house reader's decoder hook. Today the reader opens uncompressed DICOM, RLE and
  JPEG Baseline, and names the format of any other compressed file
  ([reports/2026-11-02-dicom-codecs-research.md](reports/2026-11-02-dicom-codecs-research.md)).

## Built from these designs

Planned work above that is now built; what each package changed is under "Done in the next version" and the releases below.

### CRM: leads, calls and texts

Owner, 2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with [the office's phone system]) and text".

- **Built on the OpenPMS API** (owner, 2026-11-28: "Same thing: the CRM module uses the communication API; update the OpenPMS roadmap";
  "OpenPMS has native softphone with local config to toggle. communication API is for call log, texting, etc"). The call log, texts,
  voicemail, leads and notes come from the API's communication part ("The OpenPMS API" above; specification in
  [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API)), not from tables of the program's own. Calls are placed and answered by a **native softphone in the
  program**, turned on per workstation in its local settings, with its own SIP device's password protected for the computer (DPAPI), as
  the database password is.
- **Lead tracking.** Prospective patients before they have a chart: source (referral, web, phone, campaign), status through a pipeline
  (new, contacted, scheduled, converted, lost), follow-up tasks and reminders, notes and the history of every contact. A lead becomes a
  patient without typing the data again, and keeps its history. Reports on lead sources and conversion.
- **Calls from the program.** Click to call a patient or lead, see who is calling (the caller's chart or lead on an incoming call), and
  log each call as a communication item, through the office's phone system. The design first settles what a phone system's published
  interfaces allow (call control, call events, call records) and where they run (the phone system on the practice's network, the
  workstation).
- **Texts.** Send and receive texts with patients and leads from the program, threaded with the calls, through the phone system where it
  supports messaging or another provider the office chooses.
- **Rules that apply.** Off until the office turns it on; the program talks to the office's own phone system or provider with the office's
  own account, never through Open Dental's servers; consent and opt-out for texts are recorded; the data is held by the API's
  communication part.
- Design: [specs/crm.md](specs/crm.md) (designed; the owner's answers of 2026-11-29 applied: a new CRM module, one SIP device per
  workstation in a ring group (superseding one shared account, 2026-11-29), incoming calls on every softphone; recordings, 911 and the text
  provider left to the phone system and the API; PJSIP as the softphone's SIP library). Packages, by what each needs: **CRM-3a, the
  softphone core (no API): done** ([port note](port-notes/CRM-3a.md)); **CRM-1, the CRM module: done** (contacts and leads, the timeline,
  notes, the follow-up inbox and its toolbar count, make and link patient, the patient's Communication view, calls and voicemail;
  [port note](port-notes/CRM-1.md), [how-to](how-to/use-the-crm.md)); **CRM-1b, the module's flow and navigation after the practice's
  CRM website** (owner, 2026-11-29: "Make it close to the CRM website. That's what the staff is familiar with."): **done**, its gallery
  approved by the owner on 2026-11-30 ([crm.md](specs/crm.md), section 12; [port note](port-notes/CRM-1b.md)); **CRM-3b, who is calling and placed calls reported: done**, its gallery approved by the owner on 2026-11-30 (section 13; [port note](port-notes/CRM-3b.md), [how-to](how-to/see-who-is-calling.md)); **CRM-3c, click to
  call everywhere: done**, its gallery approved by the owner on 2026-11-30 ([port note](port-notes/CRM-3c.md)); **CRM-2, texts: done**, its gallery approved by the owner on 2026-11-30 (section 14; [port note](port-notes/CRM-2.md)); **CRM-1c, the action strips at the top
  and the inbox count after every action** (owner, 2026-12-02): done, its gallery approved by the owner on 2026-12-02, released in 0.2.1
  (section 12.16; [port note](port-notes/CRM-1c.md)).
- **Click to call everywhere** (owner, 2026-11-29: "Once softphone is in. Should do UI audit so we get click to call everywhere. This is
  enabled when softphine is enabled on the workstation."): package CRM-3c, once the softphone core is in. An audit of every window that
  shows a phone number (patient and family, appointments and the schedule's lists, recall and confirmation lists, referrals, employers,
  insurance carriers and subscribers, providers, pharmacies, labs, clinics, the CRM's contacts) and click to call on each of them, the same
  control everywhere, dialling through the softphone. Shown only on a workstation whose softphone is on; elsewhere the numbers look and
  behave as today. A gallery at 100% and 150% of every window it changes; layouts stay on the grid. Built for every window, the CRM's included
  ([click-to-call.md](specs/click-to-call.md), [how-to](how-to/call-a-number-from-any-window.md)). The dial prefix is the OpenPMS API's
  (owner, 2026-11-30).

### Predeterminations decided by the provider (PREDET)

The provider decides in the Treatment Plan module which procedures get a predetermination; the program makes and sends each one with no
staff step, and the OpenPMS API keeps the decisions, the payer's answers and the follow-up tasks
([specs/predetermination-decision.md](specs/predetermination-decision.md)). Status: PREDET-1 is in the API's specification; PREDET-2
and PREDET-3 built 2026-12-08, PREDET-4 2026-12-09 (released in 0.4).

- **PREDET-2** (done, [port note](port-notes/PREDET-2.md)): the Predet column, Setup > Family / Insurance > Predeterminations, the
  preauthorization made and sent by the program, and the existing flags reading the decision.
- **PREDET-3** (done, [port note](port-notes/PREDET-3.md)): the expected answer date on the Sent cell and Edit Appointment's note while
  the answer is out (booked before the expected date, the payer's figures, the lapse warning).
- **PREDET-4** (done, [port note](port-notes/PREDET-4.md); the owner, 2026-12-09: "API workflow alert"): a predetermination the program
  cannot make or send is reported to the OpenPMS API (`reportWorkflowPredeterminationNotSent`, specification `07393ef`), which raises
  and clears its workflow alert; the program's own alert is no longer raised. The API's service has built the operation
  (OpenPMS-Dental-API-Service `f686266`); until it is deployed the program logs each report and makes it again.

### Scheduling releases (SREL)

A provider decides how a planned visit gets scheduled: the patient books it online from the provider's options, once the treatment plan is
signed, or staff schedule it with the provider's preferences; routine work can be released automatically by procedure code. The OpenPMS
API keeps the releases and sends the messages; the program is where providers and staff make and follow them
([specs/scheduling-releases.md](specs/scheduling-releases.md)). Status: SREL-1 built 2026-12-07, SREL-2 and SREL-3 2026-12-09
(released in 0.4); the API's specification is written, its implementation is built by the API's own repository.

- **SREL-1** (done, [port note](port-notes/SREL-1.md)): the Scheduling tab in a planned appointment's window, the Chart's Scheduling
  column, Treatment Plan's **Plan + Release**, the Planned Appointment Tracker's Released filter, and urgency as the appointment's priority.
- **SREL-2** (done, [port note](port-notes/SREL-2.md)): each provider's defaults in the provider's window, and the Releases tab of the
  online booking rule set window.
- **SREL-3** (done, [port note](port-notes/SREL-3.md); the owner's answers of 2026-12-09): one set of defaults per provider written into
  every covering rule set, a release by hand taking the provider's latest date, and "any time" for one release (specification `a42e536`).
  The API's service has built `AnyTime` (OpenPMS-Dental-API-Service `8ac7f5d`); until it is deployed the choice is not offered.

## In 1.1, not published yet

What it changes since 1.0.5 is in [release-notes/v1.1.md](release-notes/v1.1.md). HL7 messages and claims to Canada's networks go through the practice's server. They are off until the practice turns them on, and tested with made-up messages only so far. X-rays, photos, and a before and after can be shared with the patient, where the practice's own website uses the OpenPMS API: Open PMS brings no page for patients yet. A payment plan says what is paid and left of each installment. A prescription is compared with the patient's allergies, whichever way it is written. An ERA stays open while money of it is on no claim. What needs the newer server says so; the rest works with server 1.0.0 too.

## In 1.0.5, which comes with 1.1

What it changes since 1.0.4 is in [release-notes/v1.0.5.md](release-notes/v1.0.5.md): a prescription is never printed with a part of its directions missing, the built-in prescriptions have more room, and before any other sheet or label is printed with text cut off, Open PMS asks. Predeterminations that a provider ticks go out by themselves, and a start or an update that can't go on says why.

## Released in 1.0.4

Released on January 1, 2027. What it changes since 1.0.2 is in [release-notes/v1.0.4.md](release-notes/v1.0.4.md): a lingual Class V (L5) that is seen on every tooth, a tooth chart that can be turned with the mouse, larger marks in the Perio Chart, plain names for what Open Dental's hosted services were called, and a shorter list of alert types. 1.0.3 was not published and has no notes of its own. It is for practices that begin with Open PMS: the [server](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) is ready for those. An Open Dental database fits too, but the tool that moves one to the server isn't finished yet.

## In 1.0.2, which comes with 1.0.4

What it changes since 1.0.1 is in [release-notes/v1.0.2.md](release-notes/v1.0.2.md): the setup asks the practice's server before it replaces a version that works with the practice's own database, and a computer is connected without typing.

## In 1.0.1, which comes with 1.0.4

What it changes since 1.0 is in [release-notes/v1.0.1.md](release-notes/v1.0.1.md): above all, what a colleague changed meanwhile is kept in many more windows, and saving again after an answer that got lost makes nothing twice.

## In 1.0, which comes with 1.0.4

What it changes is in [release-notes/v1.0.md](release-notes/v1.0.md).

- **Every area is read and saved through the OpenPMS API** (done, [design](specs/api-migration.md), [reading](specs/api-reads.md)), and
  everybody signs in with a Windows account ([port note SIGNIN-1](port-notes/SIGNIN-1.md)). What a practice does for it:
  [move to the OpenPMS API](admin/move-to-the-openpms-api.md).

## Released in 0.5.3

Released on 2026-12-21, with the OpenPMS API as 0.5.2 (OpenPMS-Dental-API-Service `0b923e9`, specification `a120e06`); what each one
changes is in [release-notes/v0.5.3.md](release-notes/v0.5.3.md). It is the last version that works directly with the database, without the server.

- **Send Later and Send Now on a failed claim** (done, [port note CH-SENDNOW](port-notes/CH-SENDNOW.md)): Edit Claim's Send Again is
  Send Later; Send Now saves the changes and sends the claim at once. Its gallery approved.
- **PDF, Word and text files attached to a claim** (done, [port note CLAIM-FILES](port-notes/CLAIM-FILES.md)): Attached Files and Attach
  Files in Edit Claim; a HEIC or WebP photo as a JPEG. Its gallery approved.
- **FB-4i and FB-4j** (done, [port note FB-4](port-notes/FB-4.md)): the tooth chart's resize frame without lag, the Chart's tabs keep its
  layout; previews use a printer Windows can draw pages for.
- **Resizable columns in the CRM's lists** (done, [port note GRID-RESIZE](port-notes/GRID-RESIZE.md), owner, 2026-12-20): drag a column's
  edge to size it, double-click it to fit; the program's WPF grid gains the setting. Its gallery G-GRID-RESIZE approved; every list next
  (owner, 2026-12-20).
- **Resizable columns in every list** (done, [port note GRID-RESIZE-2](port-notes/GRID-RESIZE-2.md), owner, 2026-12-20: "Every list"):
  the same drag and double-click in every WPF list and in the WinForms grids (GridOD, and GridOld of the Chart's progress notes);
  printouts and sheets keep their widths. Its gallery G-GRID-RESIZE-2 is approved (2026-12-21).

## Released in 0.5.2

Released on 2026-12-20, with the OpenPMS API service OpenPMS-Dental-API-Service `0b923e9` (specification `a120e06`); what
each one changes is in [release-notes/v0.5.2.md](release-notes/v0.5.2.md).

- **FB-4f to FB-4h, the staff's reports of 2026-12-19** (done, [port note FB-4](port-notes/FB-4.md)): Print Progress Notes no longer
  closes the program when the printer refuses a page; dragging the tooth chart shows a frame and lays out once; the Chart no longer
  flickers when treatment is added or Progress Notes is refilled; a claims request the OpenPMS API refuses as not valid lists what was not
  valid, in words.
- **The patient number in place of the chart number; the claim number in Account** (done, [port note CHART-PATNUM](port-notes/CHART-PATNUM.md),
  owner, 2026-12-19): wherever staff saw the chart number, the patient number, first in Family's Patient Information; "Claim Number:"
  under a claim in Account with the payment numbers' setting.
- **Prosthetic claims dated on the seat, the program's part** ([port note SEAT-DATE](port-notes/SEAT-DATE.md),
  [SEAT-DATE-3](port-notes/SEAT-DATE-3.md)): a claim waiting for its seat in Edit Claim and Claims to Send, the code groups and carriers
  in Workflow Setup.
- **What Imaging's Camera button opens** (done, [port note IMG-CAMBUTTON](port-notes/IMG-CAMBUTTON.md)): quick photos, the last session
  or a photo mount layout, a setting for the practice.
- **The payer's history and frequency limits before a visit, the program's part** (done, [port note PAYER-FREQ](port-notes/PAYER-FREQ.md),
  owner, 2026-12-20): the Appointments module's "$" and "?" marks, the reason on a Treatment Plan row at $0, Read Payer History in Edit
  Appointment, alerts that open the Treatment Plan; the standing rule "Know before the visit".
- **Names in place of numbers in tasks and messages** (done, [port note NAMES-2](port-notes/NAMES-2.md), owner, 2026-12-20): tasks, the ERA
  and Etrans windows, the CRM's chart line and the program's messages name the records they mention; stored text keeps the record's
  number and is named when shown; the Audit Trail stores ids.
- **No button alone on a toolbar row** (done, [port note TOOLBAR-ROWS](port-notes/TOOLBAR-ROWS.md), owner, 2026-12-20): the CRM module's
  Refresh on its tab strip, the CRM contact window, eForm Defs and the Setup Wizard's printer page; a check in the layout sweeps; a
  standing rule.

## Released in 0.5.1

Released on 2026-12-19, with the OpenPMS API service OpenPMS-Dental-API-Service `302ca0f` (specification `78577c9`); what each one
changes is in [release-notes/v0.5.1.md](release-notes/v0.5.1.md).

- **FB-4e, the staff's follow-up after 0.5** (done, [port note FB-4](port-notes/FB-4.md#fb-4e-the-staffs-follow-up-after-05)): Treatment
  Plan no longer closes the program, no failed OpenPMS API request does, the tooth chart grows as far as the screen allows, and group
  notes' menus ([design](specs/fb4-revisions.md#8-fb-4e-the-staffs-follow-up)).
- **NAMES** (done, [port note](port-notes/NAMES.md)): records named the way staff know them in alerts, the Workflow window and the
  program's messages, the OpenPMS API naming them in its alerts, run items and refusals, and a name withheld shown by its kind
  ([design](specs/record-names.md)).
- **ALERT-OPEN** (done, [port note](port-notes/ALERT-OPEN.md)): the Alerts window's tabs by what to do, alerts that open a setup window,
  an appointment or a patient, and the details' line breaks kept ([design](specs/alert-open-targets.md)).
- **PRIMARY-EOB** (done, [port note](port-notes/PRIMARY-EOB.md)): a secondary claim's primary EOB pages picked in Attach Images from
  Edit Claim's **Primary EOB**, a bulk check's pages one by one, and Send Claims' warning only for an EOB the OpenPMS API cannot send
  ([design](specs/primary-eob-attach.md)).
- **PROC-ATTACH-UX** (done, [port note](port-notes/PROC-ATTACH-UX.md)): Attachments for the Claim with one row for the procedures on one
  tooth done together (one choice and one narrative, separable), a preview of the picture, ticks that show, what the payers need with the
  choice on screen, a line and Refresh when no X-ray is suggested, and the narrative with spell check and Quick Paste
  ([design](specs/procedure-attachments-flow.md)).

## Released in 0.5

Released on 2026-12-19 (tagged on 2026-12-18); what each one changes is in [release-notes/v0.5.md](release-notes/v0.5.md).

- **The claims area through the OpenPMS API** (CLAIMS-MOVE-1 to -13, owner, 2026-12-16: "Can we keep these in the program, call it
  legacy Open Dental? Have a setting to switch it on or off."): making, sending and receiving claims, Edit Claim, payments, ERAs,
  estimates and the claim writers outside the claim windows go through the API once it serves the area; the setting Legacy Open Dental
  claims (Setup > Family / Insurance > Clearinghouses) keeps them in the program with every clearinghouse. Checked step by step against
  the program's code; the differences the owner accepted (2026-12-17) are in the design, section 8
  ([design](specs/claims-move-program.md), [port note CLAIMS-MOVE-13](port-notes/CLAIMS-MOVE-13.md)).

- **The clearinghouse's automation** (CH-AUTO-1 to -5): the API imports its clearinghouse's reports, the Alerts window is the one work
  list, the provider is asked for a procedure's claim attachments when completing it, a printed mailing is marked mailed, and Claims to
  Send says what kind of failure a claim had ([port note CH-AUTO-5](port-notes/CH-AUTO-5.md)).

- **Printed claims' Enclosures and attached radiographs** (CLAIM-ENCLOSURES, -2; owner, 2026-12-16), and a claim retried from Claims to
  Send marked Sent (CH-RETRY fix) ([port note CLAIM-ENCLOSURES-2](port-notes/CLAIM-ENCLOSURES-2.md)).

- **Every message box in the program's theme** (THEMED-MSGBOX, owner, 2026-12-16; [port note](port-notes/THEMED-MSGBOX.md)).

- **Staff feedback FB-4** ([port note FB-4](port-notes/FB-4.md), owner, 2026-12-16): group notes that look the same typed or not, with
  their procedures right above them; a larger tooth chart; claim attachments picked as dated pictures with their tooth numbers, from the
  folders Setup chooses ([how-to](how-to/attach-images-to-a-claim.md)); fixes for Account empty until a restart, a blank right side,
  Enhance's flash and the employer suggestions.

- **Each X-ray in its slot while capturing** ([port note IMG-SLOTPIC](port-notes/IMG-SLOTPIC.md), owner, 2026-12-18): the capture
  session's slots show their X-rays as they are taken, and the extras after a full mount show in a strip under the slots.

- **The image viewer maximised with an enhance bar; a single image dragged into a mount** ([port note IMG-VIEW2](port-notes/IMG-VIEW2.md),
  owner, 2026-12-18): the viewer opens maximised with zoom and the Enhance controls beside the image; an image from the list dropped on a
  mount's slot goes in, the slot's old image to the unmounted area.

- **Any period on every report** ([port note RPT-PERIOD](port-notes/RPT-PERIOD.md), owner, 2026-12-18): every report with a date range
  has the period row (Today, Yesterday, this or last week, month, quarter or year, or any dates), and Reports > Standard gives its period
  to every report it opens.

- **The weekly signal purge runs in the OpenPMS API** (SIGNAL-PURGE; owner, 2026-12-16: "Moving the weekly signal purge to the OpenPMS
  API do this now"): the API's workflow job `SignalPurge` deletes old signals and acknowledged messages once a week, as the program did
  at the first start-up of the week; the program no longer does. The program's part is built
  ([design](specs/signal-purge-api.md), [port note](port-notes/SIGNAL-PURGE.md)); the API service's part is built
  (OpenPMS-Dental-API-Service `08cfb12`, in `a913fb9`, which deploys with 0.5).

## Released in 0.4

Released on 2026-12-13; what each one changes is in [release-notes/v0.4.md](release-notes/v0.4.md).

- **The OpenPMS API's settings from its catalog, and Patient Services Setup** ([API-SET-1](port-notes/API-SET-1.md), owner, 2026-12-07):
  Setup > CRM, Front Desk Devices, the Workflow window's Settings and maintenance's work days read from the API's settings catalog;
  Setup > eForms' **Settings** and **Patient App** tabs; the permission Patient Services Setup; Setup > OpenPMS API > Practice settings
  removed. How-to: [patient forms and the Patient App](how-to/set-up-patient-forms-and-the-patient-app.md); its gallery approved by the
  owner on 2026-12-07.
- **Forms due by rule, and minors in the form** ([API-SET-2](port-notes/API-SET-2.md)): Setup > eForms' **Due Rules** tab, Edit Due Rule
  and the Forms tab's **Due when** column; "Patient is a minor" and "Used as" in the eForm designer; its gallery approved by the owner on
  2026-12-08.
- **Online scheduling's rule sets** ([API-SET-3](port-notes/API-SET-3.md)): Setup > Appointments > Online Scheduling and Edit Rule Set,
  the booking rule sets the OpenPMS API keeps ([how-to](how-to/set-up-online-scheduling.md)); its gallery approved by the owner on
  2026-12-09.
- **Claims, reports and eligibility through the OpenPMS API** ([CH-API](port-notes/CH-API.md)): a clearinghouse can be the practice's
  OpenPMS API, with Send Claims, Get Reports and eligibility as before; its gallery approved by the owner on 2026-12-07.
- **Held claims, each sent by a person** ([HELD-CLAIMS](port-notes/HELD-CLAIMS.md), owner, 2026-12-06): Held Claims in Insurance Claims and
  each payer's Send Claims Automatically; its gallery approved by the owner on 2026-12-07.
- **The claims to mail, printed in the program** ([CH-MAIL](port-notes/CH-MAIL.md), owner, 2026-12-10): Held Claims became Claims to Send,
  with To mail: print the packets in a preview served from memory, mark them printed and mailed, view or cancel one; galleries G-CH-MAIL
  and G-CH-MAIL-2 approved by the owner on 2026-12-10.
- **The payers' settings, and payers the practice adds** ([CH-PAYERS](port-notes/CH-PAYERS.md), owner, 2026-12-10): Clearinghouse
  Payers gains Add and Edit; Edit Payer sets a payer's carriers, claims fax number, mailing address, channel order, tax ID and notes in
  the OpenPMS API; gallery G-CH-PAYERS approved by the owner on 2026-12-10.
- **A payer's site that needs a person** ([CH-INTERVENE](port-notes/CH-INTERVENE.md), owner, 2026-12-10): **Respond...** on the
  workflow alert (since ALERTS-ONE, **Open** in the Alerts window) opens Payer Site Needs a Person: send the code the site asked for, say it was done on the site, or dismiss it; gallery
  G-CH-INTERVENE approved by the owner on 2026-12-10.
- **The API's event stream** ([API-EVENTS](port-notes/API-EVENTS.md), owner, 2026-12-10): one stream per sign-in for every area; claim
  reports picked up as the API has them, Claims to Send, Clearinghouse Payers and Workflow alerts (n) (since ALERTS-ONE, Alerts (n)) read again as the API's events come;
  the timers and Refresh stay as the fallback; a reconnect without the user's input is background (not the session's activity). No
  visual change.
- **The payer's claim number kept on the claim** ([CH-PAYERNUM](port-notes/CH-PAYERNUM.md), owner, 2026-12-10): a matched 277's
  `REF*1K` and an attached ERA claim's `CLP07` fill the claim's empty Original Reference Num; the 277 import's patient names read the
  right way round. No visual change.
- **A patient found by a claim number** ([CH-CLAIMSEARCH](port-notes/CH-CLAIMSEARCH.md), owner, 2026-12-10): Select Patient's
  **Claim Number** finds the patient by the payer's claim number or the claim identifier. Gallery G-CH-CLAIMSEARCH approved.
- **Eligibility in 5010 through the OpenPMS API** ([CH-270](port-notes/CH-270.md), owner, 2026-12-10): the program's 270 in 5010 for
  the API connection; other clearinghouses keep 4010. No visual change.
- **Claim images through the OpenPMS API** ([CH-ATTACH](port-notes/CH-ATTACH.md), owner, 2026-12-10): Edit Claim's Attachments tab sends
  the claim's images with it for the API connection, and Send Claims warns of a payer's required attachments the claim does not show;
  gallery G-CH-ATTACH approved by the owner on 2026-12-10.
- **Initial or Replacement kept on the procedures** ([CLAIM-PROSTH](port-notes/CLAIM-PROSTH.md), owner, 2026-12-11): Edit Claim's
  **Crown, Bridge, or Denture** choice saved on the claim's procedures, one record for the paper and the electronic claim
  ([how-to](how-to/choose-initial-or-replacement-on-a-claim.md)); gallery G-CLAIM-PROSTH approved by the owner on 2026-12-11.
- **Declined treatment options** ([TP-DECLINE](port-notes/TP-DECLINE.md), owner, 2026-12-10 and 2026-12-11): the saved plans a patient
  declined by signing another option, shown in the Treatment Plan module's Declined and Chose columns, with a Resp Party column and a wider
  plan list ([how-to](how-to/see-declined-treatment-options.md)); gallery G-TP-DECLINE approved by the owner on 2026-12-11.
- **Scheduling releases** ([SREL-1](port-notes/SREL-1.md), owner, 2026-12-07): the provider decides in a planned appointment's window
  whether the patient books it online or staff schedule it; the Chart, Treatment Plan and the tracker show and follow the releases; its
  gallery approved by the owner on 2026-12-08.
- **Releases set up, and each provider's defaults** ([SREL-2](port-notes/SREL-2.md)): the online booking rule set's Releases tab with its
  automatic releases, and an Online Scheduling tab in the provider's window for the provider's defaults; its gallery approved by the owner
  on 2026-12-09.
- **One set of defaults per provider, and "any time"** ([SREL-3](port-notes/SREL-3.md), owner, 2026-12-09): the provider's defaults are
  one set written into every rule set that covers the provider; a release made by hand takes the provider's latest date; a release may
  be booked any time in the provider's schedule; its gallery approved by the owner on 2026-12-10.
- **Predeterminations decided by the provider** ([PREDET-2](port-notes/PREDET-2.md), [PREDET-3](port-notes/PREDET-3.md), owner,
  2026-12-06): the Treatment Plan module's Predet column, the preauthorization made and sent by the program, its setup window, and
  Edit Appointment's note while the answer is out; its gallery approved by the owner on 2026-12-09. A preauthorization the program cannot
  send raises the OpenPMS API's workflow alert ([PREDET-4](port-notes/PREDET-4.md)).
- **Rx Setup's import of prescription templates removed** (RX-IMPORT, added in 0.3; owner, 2026-12-07): no importers for a practice's
  reference data; such lists are kept as reviewed SQL and applied outside the product
  ([decision](decisions/owner-questions.md#rx-setups-import-removed-2026-12-07)).
- **Staff feedback FB-3** ([port note FB-3](port-notes/FB-3.md), owner, 2026-12-11): notes typed only in group notes, the tooth chart
  resizable, a narrower Family module, Delete in the Treatment Plan module, visits on procedure buttons and ">" on menu items with a
  submenu; how-to: [notes](how-to/type-notes-in-progress-notes.md), [tooth chart](how-to/resize-the-tooth-chart.md),
  [deleting](how-to/delete-procedures-from-the-treatment-plan.md), [visits](how-to/set-visits-on-procedure-buttons.md). Then FB-3g
  ([port note FB-3g](port-notes/FB-3g.md)): a code's default notes go into the visit's group note, not into each procedure.
- **Fix:** the CRM's contact window no longer stops the program when the mouse rests on its Call button (staff report).

- **Scheduled work in the OpenPMS API** (owner, 2026-12-12: "SP + all OS packages", program and API deployed together): billing runs
  ([OS-BILLING](port-notes/OS-BILLING.md)), statements, aging and Merge Patients ([SP-STMT](port-notes/SP-STMT.md)), recalls and Recall
  Sync ([SP-RECALL](port-notes/SP-RECALL.md)), e-mail ([OS-EMAIL](port-notes/OS-EMAIL.md)), claim snapshots and the HIE export
  ([OS-DATA](port-notes/OS-DATA.md)), the alerts the API raises ([OS-ALERTS](port-notes/OS-ALERTS.md)), Podium, CareCredit, PaySimple's ACH
  checks and Transworld ([OS-VENDOR](port-notes/OS-VENDOR.md)); the insurance check at the practice's times (SP-INS, with INSCHECK-TIME).
- **The consistency fixes** ([CH-DELIVERY](port-notes/CH-DELIVERY.md), [ALERTS-ONE](port-notes/ALERTS-ONE.md),
  [PAYERS-ONE](port-notes/PAYERS-ONE.md), [CH-PAYERCARRIER](port-notes/CH-PAYERCARRIER.md), [INSCHECK-TIME](port-notes/INSCHECK-TIME.md))
  and retrying a failed claim ([CH-RETRY](port-notes/CH-RETRY.md)).
- **Updates that install themselves again, and without an administrator** ([UPDATE-CHECK](port-notes/UPDATE-CHECK.md),
  [UPDATE-SVC](port-notes/UPDATE-SVC.md), [UPDATE-SETUP](port-notes/UPDATE-SETUP.md)); the first release with a GitHub build attestation.
- **The program's own permission grants and release rows in tables of their own** ([FORK-ROWS](port-notes/FORK-ROWS.md), FORK-ROWS-1).
- **The program's periodic work catches up** ([CATCHUP-PROG](port-notes/CATCHUP-PROG.md)), **a dynamic payment plan shows the API's
  schedule** ([PAYPLAN-PROJ](port-notes/PAYPLAN-PROJ.md)), **card answers that say nothing are not approvals**
  ([CARD-DESK](port-notes/CARD-DESK.md)), **no false "Open Dental Service" alarm** ([OD-MONITOR](port-notes/OD-MONITOR.md)), **a faster
  program** ([PERF-FIX](port-notes/PERF-FIX.md)), **the OpenPMS API connection back without a restart** after a time-out
([API-RECONNECT](port-notes/API-RECONNECT.md)) and **every window in the new look** ([design](specs/dash-theme.md)).

## Released in 0.3.1

Released on 2026-12-06; what each one changes is in [release-notes/v0.3.1.md](release-notes/v0.3.1.md).

- **The office CA from Group Policy** by default, no file needed in a Windows domain ([CA-GPO](port-notes/CA-GPO.md)).
- **Eligibility (271) frequency limits in years and months** ([ELIG-HSD](port-notes/ELIG-HSD.md)).
- **Capture settings without hex numbers** ([IMG-CAPLABEL](port-notes/IMG-CAPLABEL.md)).
- **Fix:** Edit Claim closing after a discarded typed payment.

## Released in 0.3

Released on 2026-12-05; what each one changes is in [release-notes/v0.3.md](release-notes/v0.3.md).

- **The fork's own code under the GNU AGPL v3 or later** (owner, 2026-12-05); Open Dental's code keeps the GNU GPL v2 or later
  ([NOTICE](../NOTICE); [owner-questions.md](decisions/owner-questions.md), "AGPL for the fork's code and the API specification").
- **Staff feedback FB-2a:** notes typed in the Chart's Progress Notes (procedure and group notes, Sign Note for several at once) and
  insurance payments typed into Edit Claim ([specs/fb2-chart-notes-and-claims.md](specs/fb2-chart-notes-and-claims.md);
  [port note](port-notes/FB-2a.md); how-to: [notes](how-to/type-notes-in-progress-notes.md), [claim payments](how-to/enter-a-claim-payment.md)).
- **Staff feedback FB-2b:** images out of a mount and into one, and blockouts dragged, resized and opened on the schedule
  ([FB-2b-1](port-notes/FB-2b-1.md), [FB-2b-2](port-notes/FB-2b-2.md); how-to: [mounts](how-to/take-images-out-of-and-into-mounts.md),
  [blockouts](how-to/move-resize-and-edit-blockouts.md)).
- **Staff feedback FB-2c:** two modules at once, in their own window or on the right side of the main window
  ([FB-2c-1](port-notes/FB-2c-1.md), [FB-2c-2](port-notes/FB-2c-2.md), [FB-2c-5](port-notes/FB-2c-5.md);
  [how-to](how-to/see-two-modules-at-once.md)).
- **Staff feedback FB-2d:** the main editing windows beside the program, Edit Claim one person at a time, and an insurance plan or an
  appointment changed elsewhere never saved over ([FB-2d-1](port-notes/FB-2d-1.md), [FB-2d-2](port-notes/FB-2d-2.md),
  [FB-2d-3](port-notes/FB-2d-3.md)).
- **Camera photos to one category and extra X-rays in a layout** (staff requests; [IMG-CAMCAT](port-notes/IMG-CAMCAT.md),
  [IMG-EXTRAS](port-notes/IMG-EXTRAS.md)).
- **Routine maintenance round 2** (step pictures, Yes/No results, corrective actions, work days; [MAINT-2](port-notes/MAINT-2.md)) and
  **through the OpenPMS API on every computer** ([MAINT-API-1](port-notes/MAINT-API-1.md), [MAINT-API-2](port-notes/MAINT-API-2.md)).
- **Prescription templates imported from a file** (RX-IMPORT; removed in 0.4, see "Released in 0.4").
- **Each patient has a different e-mail address** ([UNIQUE-EMAIL](port-notes/UNIQUE-EMAIL.md),
  [how-to](how-to/give-each-patient-their-own-email-address.md)).
- **Fixes:** discount plan years, the main menu's widths, Listen to Call Recordings for the Admin group
  ([API-PERMS](port-notes/API-PERMS.md)), and Merge Patients' ortho placement date.

## Released in 0.2.1

Released on 2026-12-02; what each one changes is in [release-notes/v0.2.1.md](release-notes/v0.2.1.md).

- **UI-ORG-1, where the program's additions go** ([port note](port-notes/UI-ORG-1.md)): Workflow split into the Manage module's daily
  window and Setup > Manage > Workflow; the program's toolbar counts together after the program links; the CRM's communication settings in
  Setup > CRM; the API's entries shown from sign-in with an address, saying why when they cannot work; Setup > OpenPMS API hidden until
  API-SET adds a section; Setup > Manage > Inventory, Setup > Imaging > Camera and Supply Usage in Reports > Standard; the entry points
  checked against the menus and toolbars (`UiEntryPointTests`).
- **The CRM's action strips at the top and the inbox count after every action (CRM-1c)**: each list's buttons directly above it, the
  boxes in place in the strip's own row, the Inbox count read again after every action, and the left bar's signal lights moved down when
  the CRM button appears ([specs/crm.md](specs/crm.md) section 12.16, [CRM-1c](port-notes/CRM-1c.md), [how-to](how-to/use-the-crm.md)).
- **The Workflow window whenever an API address is set (API-2b)**: shown before the capabilities are read, saying why when the API cannot
  serve workflow, with Refresh; the toolbar's first alert check after sign-in at once ([specs/openpms-api-mode.md](specs/openpms-api-mode.md)
  section 3.7.1, [API-2](port-notes/API-2.md), [how-to](how-to/use-the-workflow-window.md)).
- **The sensor software's display image beside the 16-bit original** (owner, 2026-12-02): a second `DAT_EXTIMAGEINFO` call reads the
  source's 8-bit display image of a 16-bit X-ray, checked as untrusted input; with the device's `DisplayItem` and category for originals
  set, the display image is the working image in the slot and the 16-bit DICOM is kept in its own category, linked in the fork table
  `documentpair` (SQL step 2026120201); delete and Move to Patient take both
  ([specs/xray-display-rendering.md](specs/xray-display-rendering.md), [IMG-DISP-1](port-notes/IMG-DISP-1.md),
  [IMG-DISP-2](port-notes/IMG-DISP-2.md)); its gallery approved by the owner on 2026-12-02.

## Released in 0.2

Released on 2026-11-30; what each one changes is in [release-notes/v0.2.md](release-notes/v0.2.md).

- **The softphone (CRM-3a)**: a SIP device of its own on each workstation, turned on in Setup > Softphone, its password kept with DPAPI,
  PJSIP 2.18 built from its pinned commit, and the setup's firewall rule for incoming calls ([specs/crm.md](specs/crm.md) section 4.1,
  [CRM-3a](port-notes/CRM-3a.md), [how-to](how-to/turn-on-the-softphone.md)).
- **The CRM module (CRM-1)**: contacts and leads, the timeline and notes, the follow-up inbox and its toolbar count, make and link
  patient, the patient's Communication window, calls, voicemail and recordings, over the OpenPMS API's communication part
  ([specs/crm.md](specs/crm.md) section 11, [CRM-1](port-notes/CRM-1.md), [how-to](how-to/use-the-crm.md)).
- **Who is calling and placed calls reported (CRM-3b)**: the incoming-call notice and the softphone window name the patient or CRM
  contact, calls placed and answered at the softphone are recorded in the CRM, and the workstation's line comes from the API
  ([specs/crm.md](specs/crm.md) section 13, [CRM-3b](port-notes/CRM-3b.md), [how-to](how-to/see-who-is-calling.md)).
- **Click to call everywhere (CRM-3c)**: every window that shows a phone number calls it on a workstation whose softphone is on, with
  the dial prefix kept by the OpenPMS API ([specs/click-to-call.md](specs/click-to-call.md), [CRM-3c](port-notes/CRM-3c.md),
  [how-to](how-to/call-a-number-from-any-window.md)).
- **SQL fork migration steps (SQL-1 to SQL-3)**: new schema steps are plain `.sql` files in `db/migrations`, run by the program and by
  the MariaDB client alone ([specs/cross-platform-database.md](specs/cross-platform-database.md), [SQL-1](port-notes/SQL-1.md),
  [SQL-2](port-notes/SQL-2.md), [SQL-3](port-notes/SQL-3.md)).
- **Fixes**: Microsoft 365 email (large messages, no lockout for a missing permission), CareCredit's refused token, X-Web's masked
  auth key, and Help > About naming the program's own copyright.
- **The OpenPMS API connection (API-0, API-0b)**: the address set like the database connection, on the setup package's connection page
  (`/APIADDRESS=`) and in the connection settings tool's OpenPMS API section (the certificate's SHA-256, Test API, Save), with no window
  in the program (Help > About shows what the API serves); the synchronous transport over TLS 1.3 with the database's client certificate
  and the office CA, sessions for the signed-in user without a password, capabilities and problem details, types generated from the
  specification at a pinned commit; no area routed yet ([specs/openpms-api-mode.md](specs/openpms-api-mode.md) sections 3.9 and 3.11,
  [API-0](port-notes/API-0.md), [API-0b](port-notes/API-0b.md), [how-to](how-to/set-up-the-openpms-api.md)).

- **Front Desk Devices (API-1)**: Setup > Front Desk Devices (Security Admin): the shared devices (enroll codes, rename, roles, clinic,
  unlock, revoke), the staff PINs (never a PIN; disable; a new PIN for a user), the open device sessions, and the front desk settings kept
  by the API, generated from their schema; File > Get a new PIN for the shared devices for every user, the PIN assigned by the API and
  shown once. The specification's pin moved to its main at `2ef99f91` ([specs/openpms-api-mode.md](specs/openpms-api-mode.md) section 3.8,
  [API-1](port-notes/API-1.md), [how-to](how-to/manage-front-desk-devices.md)).

- **The Workflow window (API-2)**: Setup > Manage > Workflow over the OpenPMS API's workflow part: jobs on or off with settings generated from each
  job type's schema, preview and run now, templates, the alert task, quiet hours and the sending switch, runs, a patient's history (also
  from the Family module) and the alerts, with the Workflow alerts (n) count on the main toolbar, polled at the program's alert interval
  ([specs/openpms-api-mode.md](specs/openpms-api-mode.md) section 3.7.1, [API-2](port-notes/API-2.md),
  [how-to](how-to/use-the-workflow-window.md)).

- **The specification pin before CRM-1b (API-PIN2)**: the pin moved to the specification's main at `229bce5d`, with the communication
  settings (the practice's lead sources and the inbox's wait colours), the contacts' Reached and Booked facts, filters and source sort, and
  the calls going on now; CRM-1's code reads the generated fields, sign-in words the two new refusals, and the four operations CRM-1b calls
  are in its client and the fake API ([specs/openpms-api-mode.md](specs/openpms-api-mode.md) section 3.12, [API-PIN2](port-notes/API-PIN2.md)).

- **The CRM's flow after the practice's CRM website (CRM-1b)**: the module's tabs in the website's order (Inbox with On a call now, Needs
  attention and Recently closed, the action strip and the boxes in place; the status tabs with the website's filters; Calls, Voicemail and
  Sync), the contact window as the website's contact page (header with Status buttons and the patient line, History, Details), Add to Open
  PMS in one window, Setup > OpenPMS API > Practice settings with its Communication section, and the specification pin moved to its main
  at `8488901b` ([specs/crm.md](specs/crm.md) section 12, [CRM-1b](port-notes/CRM-1b.md), [how-to](how-to/use-the-crm.md)).

- **Texts in the CRM (CRM-2)**: Send a text at the top of a contact's History and in the patient's Communication window (the counter,
  templates, a picture made ready on the workstation, quiet hours and Send anyway, every refusal's reason, Asked not to be texted?), the
  texts as conversations in History, their pictures viewed and saved to the chart's images, and the patient's Communication window opened
  with Send a text where Open Dental's own patient text window opened; the specification pin moved to `e6e47bc`
  ([specs/crm.md](specs/crm.md) section 14, [CRM-2](port-notes/CRM-2.md), [how-to](how-to/use-the-crm.md)).

- **The OpenPMS API's permissions**: Communication Contacts, Notes and Inbox, Listen to Call Recordings, Workflow Setup and Analytics Drill
  Down in the security tree, and fork step 2026112801 granting the first, third and fourth to the groups that held their stand-ins
  ([specs/openpms-api-permissions.md](specs/openpms-api-permissions.md), [API-PERMS](port-notes/API-PERMS.md)).
- **A sensor's driver settings saved per device in the database**: a "Shared" tick per driver setting in Capture settings (hardware
  identifiers start unticked), with `Bits`, `ByteOrder16` and `Polarity` shared, saved once for every computer in the fork table
  `imagingdevicesetting` (SQL step 2026112901) and checked against the hash recorded in the security-log entry of their last save
  ([specs/sensor-settings-per-device.md](specs/sensor-settings-per-device.md), [DEVSET](port-notes/DEVSET.md)).
- **The program's own settings table** (owner, 2026-11-29): the fork table `forksetting` for the settings Open Dental does not have, and SQL
  step 2026112911 moving the CRM's refresh interval and idle minutes out of Open Dental's `preference` table into it; Setup > CRM looks the
  same and logs the values it changes ([specs/fork-settings-table.md](specs/fork-settings-table.md), [FORKSET](port-notes/FORKSET.md)).
  FORKSET-2 (SQL step 2026113001) moved the other fifteen settings of the program's own there (the fourteen `Fork*` rows and
  `BillingStatementInserterBarcode`), read through a cache in the preferences' group, each saved with its window's permission and one
  readable security-log entry; the windows look the same ([FORKSET-2](port-notes/FORKSET-2.md)).
- **The security log's hash removed** (owner, 2026-11-28): the program writes no `securityloghash` rows and the Audit Trail shows no entry
  in red; the table stays, with its rows ([specs/remove-security-log-hash.md](specs/remove-security-log-hash.md),
  [SECLOGHASH](port-notes/SECLOGHASH.md)).
- **The BCBS Georgia dial-up path removed** (owner, 2026-11-28: "Cut it"): the BCBSGA comm bridge, its modem terminal
  (`TerminalConnector` on `SerialPort`) and the terminal window; a clearinghouse still set to it loads and saves, and its sends are refused
  with a message. The schema, the enum value and `System.IO.Ports` (for Topaz serial pads) stay
  ([specs/remove-bcbs-georgia-dialup.md](specs/remove-bcbs-georgia-dialup.md), [BCBSGA-CUT](port-notes/BCBSGA-CUT.md)).
- **Open Dental HQ permissions reserved and refused** (security by obscurity, item 9): `ChanSpy` and 16 more of Open Dental's HQ-only
  permissions can no longer be granted (Set All skipped them only partly), every check of one is refused, and rows Open Dental wrote are
  kept and ignored; migration-preview counts them. `EditReadOnlyTasks`, which guards task editing in every office, is shown in the security tree under Tasks instead (owner,
  2026-11-29: "Show it under Tasks")
  ([specs/reserved-hq-permissions.md](specs/reserved-hq-permissions.md), [HQPERMS](port-notes/HQPERMS.md)).

## Released in 0.1.1

Released on 2026-11-26; what each one changes is in [release-notes/v0.1.1.md](release-notes/v0.1.1.md).

- **Adoption**: Open Dental databases whose version labels differ from their schema version (25.3.47.0 / 25.3.54.0 with the 25.3.48
  schema) ([ADOPT-LABELS](port-notes/ADOPT-LABELS.md)); Open Dental 26.2 databases, checked against the published 26.2 schema
  ([ADOPT-262](port-notes/ADOPT-262.md)); a patient portal's unique e-mail column kept as it is
  ([ADOPT-PORTAL-EMAIL](port-notes/ADOPT-PORTAL-EMAIL.md)); `claimpayment`'s table checksum change
  ([ADOPT-CLAIMPAYMENT-CHECKSUM](port-notes/ADOPT-CLAIMPAYMENT-CHECKSUM.md)); the runbook brought up to date with the code
  ([RUNBOOK-R4](port-notes/RUNBOOK-R4.md)).
- **Visuals in their own windows**: the camera, the X-ray preview and the graphical perio chart open in ordinary windows
  ([specs/visuals-in-own-windows.md](specs/visuals-in-own-windows.md)).
- **Camera and sensor settings**: every driver setting shown readably, flexible camera buttons, light and brightness
  ([IMG-SRCSET](port-notes/IMG-SRCSET.md), [FB-1](port-notes/FB-1.md)).
- **Feedback fixes** (FB-1): hover flicker, the tooltip crash, crash reports.
- **The new database file**: no third-party copyrighted content, and program link passwords start blank
  ([INITSQL-COPYRIGHT](port-notes/INITSQL-COPYRIGHT.md)).
- **Tamper detection removed**: the program neither computes nor checks the `SecurityHash` columns (kept, with their values); no warning
  triangles, no Security Hashes tool, no rehash after adoption ([specs/remove-tamper-detection.md](specs/remove-tamper-detection.md),
  [NOHASH](port-notes/NOHASH.md)).
- **Documentation**: how-to guides with screenshots, the docs arranged by reader, the link check, the standing rules in CLAUDE.md, and the
  Open Dental 26.2 design documents ([specs/features-26.2.md](specs/features-26.2.md),
  [specs/schema-changes-26.1-to-26.2.md](specs/schema-changes-26.1-to-26.2.md)) ([DOCS-HOWTO](port-notes/DOCS-HOWTO.md)).

## Released in 0.1

Released on 2026-11-25; what each one changes is in [release-notes/v0.1.md](release-notes/v0.1.md).

1. **.NET 10, 64-bit and self-contained**: the program, its libraries, tools and services on `net10.0-windows` x64 with their own runtime,
   the 32-bit helper on its own x86 runtime, the Middle Tier as an ASP.NET Core server, the 64-bit setup and self-update
   ([specs/net10-plan.md](specs/net10-plan.md), [specs/native64-survey.md](specs/native64-survey.md)). The 32-bit-only vendor components
   (QuickBooks Desktop, Schick CDR, Topaz, Guru) work through 32-bit helpers.
2. **The tooth chart on WPF 3D** with Helix Toolkit, replacing the DirectX 9 and OpenGL engines, with free text, orthodontic hardware, the
   extraction graphic and TextBelow ([specs/wpf-tooth-chart-plan.md](specs/wpf-tooth-chart-plan.md)).
3. **EHR rebuilt as open code**, on the 2027 quality measures ([specs/ehr-rebuild-plan.md](specs/ehr-rebuild-plan.md),
   [specs/ehr-2027-measures-plan.md](specs/ehr-2027-measures-plan.md)).
4. **The UI refresh**: tokens, the window frame, Fluent icons, Segoe UI 9 pt, every window on one layout grid, final review approved on
   2026-11-24 ([specs/ui-refresh-plan.md](specs/ui-refresh-plan.md), [release-notes/ui-refresh.md](release-notes/ui-refresh.md)).
5. **Native intraoral capture**, with the sensor driver's twain-contract 1.3 and 1.4
   ([specs/imaging-capture-design.md](specs/imaging-capture-design.md)).
6. **Open Dental 26.2 features** on its 26.2.0 schema: appointments, billing and statements, claims and insurance, the Perio Chart, tools,
   reports, eForms and recalls, program links, and Glidewell lab cases without a connection to Glidewell yet
   ([specs/features-26.2.md](specs/features-26.2.md)), with Open Dental 25.3's settings read under their own names and its eight options.
7. **Library updates (security)** and client-side database security: SSH.NET, MailKit/MimeKit 4, Newtonsoft.Json 13, MSAL and the Google
   APIs, remembered SSH host keys, and encrypted database connections with the program's own account.
8. **Library updates (maintenance)**: WebView2 in place of Internet Explorer, WeCantSpell.Hunspell, PDFsharp/MigraDoc 6.5 built from
   source, and the in-house DICOM reader in place of fo-dicom.
9. **Routine maintenance** and **inventory tracking** ([specs/routine-maintenance.md](specs/routine-maintenance.md),
   [specs/inventory-tracking.md](specs/inventory-tracking.md)).
10. **Storage rename**: `OpenPmsDentalCloud` became `OpenPmsDentalStorage`.
11. **Fixes from the owner's answers of 2026-11-07**: a declined PayConnect 2 charge is a decline, an edited X-ray attached to a claim is
    saved, the Insurance History step leaves the frequency code groups unchanged, the DentX, Dexis Integrator and Vipersoft links work
    without NDde.dll, capture is on for new installs, and the backup to another server works.
