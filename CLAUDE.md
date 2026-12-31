# Standing rules: OpenPMS-Dental

Rules for every session in this repository. They override defaults. Owner decisions behind them are in
[docs/decisions/owner-questions.md](docs/decisions/owner-questions.md); add a rule here only when the owner makes one, keep each to one or two lines.

## Product

- **Practice-neutral.** No practice, person, server, host or developer-path names in tracked files (a test checks). Office material goes
  to the private OpenPMS-Dental-Office repository.
- **No office progress.** Tracked files never describe a particular office's status or plans (its switch-over, its Open Dental version, its
  devices, what it uses or has tested); describe what the product does for any office. That material goes to OpenPMS-Dental-Office.
- **Synthetic data only** in tests, screenshots and docs: fictional patients, 555-01xx phones, example.com addresses; scratch databases are dropped.
- **Nothing phones home.** No calls to Open Dental's servers (`NoHqTests`); integrations stay off until the office turns them on.
- **Know before the visit** (owner, 2026-12-20): the program and the OpenPMS API learn all they can before a patient's visit (coverage,
  the payer's history and limits, what the patient will owe) and put it in front of staff ready to act on, so the practice can tell
  patients and parents up front and prevent write-offs.
- **Nothing is cut.** Every feature and test is kept and ported unless the owner deliberately removes it.
- **Open all the way down.** Every shipped file has published source; nothing is decompiled.
- **The fork's own code is AGPL-3.0-or-later** (owner, 2026-12-05): a new file's header says "Licensed under the GNU Affero General Public
  License, version 3 or later"; Open Dental's code keeps its GPL v2 or later notice and copyright lines, wherever it is ([NOTICE](NOTICE)).
- **Current and native.** .NET 10 x64; newest stable libraries from official sources; a vendor's native 64-bit interface first.
- **Declare dependencies, never copy their source** (owner, 2026-11-29): .NET packages from NuGet, locked by version and content hash;
  native libraries the program builds as GitHub dependencies, the project's official repository at a release tag pinned by its commit SHA,
  fetched into the offline package folder at build time. The libraries already built from source (PDFsharp, WeCantSpell.Hunspell) stay
  git submodules of their GitHub repositories. No third-party source is committed.
- **New areas take the API path; additions follow their area** (owner, 2026-11-30 and 2026-12-10; the common rule below): a whole new
  area reads and writes through the OpenPMS API; an addition to an existing area stays on its path (claims: the database) until it moves whole.
- **A new feature's API part is written from here** (owner, 2026-12-04): its operations go into the specification repository
  (OpenPMS-Dental-API, by its own rules), and a design for building them into the API's implementation repository; that repository's own
  session builds it (no Rust toolchain here).
- **Few API operations, well organized** (owner, 2026-12-29): a small question never gets an operation of its own. In this order: the plain
  table operations (one pattern for every table), a part or filter of an operation that exists, one read for a whole screen, one action for a
  whole save; a new operation only when none of these can do it, with the reason in the design.
- **Every area goes through the OpenPMS API** (owner, 2026-12-05 and 2026-12-31), on every computer: no setting, no switch, no direct
  database mode. The program never asks whether an API is there; what still does, and the old database paths behind it, is removed area by
  area, each compared before it goes. Claims alone have
  one setting, Legacy Open Dental claims (owner, 2026-12-16 and 2026-12-22): on, the program sends claims through its own connections; all
  other claims work, and every other area, is the API's whatever the setting ([legacy-claims-sending.md](docs/specs/legacy-claims-sending.md)).
- **Periodic work runs in the OpenPMS API** (owner, 2026-12-12): a task that runs on a schedule (a sync, a batch, statements, an export) is a
  job of the API's workflow, never run by the program on a practice computer; this replaces the one-workstation runner (O-11, net10-plan).
- **Native UI.** A visual opens in an ordinary standalone window (minimise, maximise, close); no special modes or flows unless the owner asks.

## Database schema

- **`main` tracks the database schema of the current stable Open Dental release** (now 26.2; move to 26.3 when Open Dental marks it
  stable). Re-implement its features from Open Dental's public documents; never merge Open Dental code after 24.3.63.
- **Fork schema changes compose with Open Dental's.** New data goes in fork-only tables (`ForkTableSet`); never add, change or drop
  columns, keys or rows of Open Dental's tables. Open Dental's next schema must apply on top, and a migrated database must still match
  Open Dental's reference schema (`SchemaVerifier`).
- Every schema change is a fork migration step ([README](OpenPmsDentalBusiness/Misc/ForkMigrations/README.md)); regenerate
  `db/init/new-database.sql` with it.
- **Only the OpenPMS API applies the schema steps** (owner, 2026-12-05 and 2026-12-31), at deploy and from a pinned commit; the program
  never does at a practice (its runner serves tests and development). Every SQL step runs in a plain client and is safe to run twice.
- **One exception to Open Dental's tables** (owner, 2026-12-05): `patient._portal_active_email` and its unique key
  `portal_active_email_uniq` (no two patients share an e-mail address; Non-patient, Archived and Deleted charts exempt), set by a fork step
  ([unique-patient-email.md](docs/specs/unique-patient-email.md)).

## Git

- **Releases:** tag the release commit on `main` `v<version>` and build it from the tag; no release branch. Only a fix for an older
  release after `main` has moved on gets `release/<version>`, made from its tag then ([docs/develop/release-process.md](docs/develop/release-process.md)).
- Keep line endings and BOMs as the file has them (most C# files are CRLF with a BOM); never run `sed -i` on them.

## Every change

- **Design before code.** Every new feature or package starts with a design document, written and reviewed before implementation, in its
  folder: a feature or plan in [docs/specs/](docs/specs/) (Open Dental parity in `features-<version>.md`, schema in `schema-changes-*.md`),
  listed in [docs/README.md](docs/README.md); its port note links it.
- A package: a plan, a port note in [docs/port-notes/](docs/port-notes/), its own tests, a full build and the suites passing.
- **A new user-facing feature gets a how-to guide with screenshots** in [docs/how-to/](docs/how-to/README.md), linked from its index.
- **Fix bugs as you find them** (owner, 2026-12-22), Open Dental's own included: each with a test that fails without the fix and a line in
  the release notes. Fix each once: a minor bug only in saving code that the OpenPMS API is about to replace is written into that area's design
  and fixed there, with its test, never dropped. What is a choice rather than a bug (who may do something, how a rule should work) is still asked first.
- Record owner decisions in [docs/decisions/owner-questions.md](docs/decisions/owner-questions.md) with the date and the owner's words.

## Fast iterations

- **Inner loop: build only what you touched.** Restore once, then build the edited project or its test project with
  `-restore:false -m` (its references come along); build the whole `OpenDental.Local.slnf` only at the gate. See
  [docs/develop/building.md](docs/develop/building.md), "Fast inner loop".
- **Test what the change affects:** `tools\run-tests.ps1 -Mode Targeted -Include <the suites that cover it>` while iterating; the gate is a
  full build plus the main suites; run `-Mode Full` after any wide change (UI, layout, schema, formats) and before every release
  (with parallel tracks, once for the batch, below).
- **One gate run per worktree at a time.** Parallel work goes in separate worktrees, with its own scratch-database prefix.
- **Parallel tracks run as subagents, and their builds never meet** (owner, 2026-12-07). The lead session manages the tracks and gives
  each one to a subagent in its own worktree. Each track builds only in its own tree, with `-nodeReuse:false`. Tests on
  MariaDB: up to three runs at once (owner, 2026-12-28), up to seven on a computer that has the resources for them (owner, 2026-12-29),
  never the same test project twice, each extra one only while memory, processor and disk have room; a gate or `run-tests.ps1` run has the database to itself; a test that fails beside others is repeated alone
  before it counts. Builds stay one at a time. The generated API client (`tools/api-client/`, `ApiModels.g.cs`) is changed
  by one track at a time; the next one rebases first.
- **A parallel track tests only what it touches; one full run for the batch** (owner, 2026-12-12): each track's gate is its build and
  the suites its change affects (`-Mode Targeted`), never `-Mode Full`; the lead runs one `-Mode Full` over `main` after all the
  batch's tracks have landed, and fixes what it finds before the release.
- **Large batches, tested once** (owner, 2026-12-29): tracks write and hand over; the lead joins as much as fits, compiles it, runs the
  main suites once over the whole as soon as it compiles, at any hour, and gives each red test to its author. A nightly run holds only what that leaves out.
- **Measure before tuning the build:** a binary log (`-bl`) and `-clp:PerformanceSummary`; never change a build default on a guess.
- **Keep shared signatures stable while iterating:** CodeBase and OpenPmsDentalBusiness expose internals to other projects, so a changed
  signature there rebuilds most of the solution; edits inside method bodies do not.
- **Skipping analyzers is allowed in the inner loop** (`-p:RunAnalyzersDuringBuild=false`), never at the gate.
- **Size the process to the change:** a small fix or follow-up is one person or agent, one build, one targeted run; only a new package gets
  a separate review. No release builds or setup packages unless the owner asks (the owner asked for the nightly build, `nightly.yml`).
- **New test assemblies declare their parallelism:** `[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]` when they use no
  database or shared files, `[assembly: DoNotParallelize]` when they do.

## UI

- **Where a UI element goes follows [docs/specs/ui-organization.md](docs/specs/ui-organization.md)** (owner, 2026-12-02): every new
  element, and the program's own additions so far, has one home by its rules. Open Dental's own menus, modules and windows change only
  with a design the owner approves: on a staff request (owner, 2026-12-02) or to consolidate (below).
- **One program, designed as a whole** (owner, 2026-12-07): the UX is never an add-on beside Open Dental's. A feature's design looks for
  the existing place, Open Dental's or the program's, it belongs with, and consolidates where that makes sense (one window for one job, not
  an Open Dental window and a fork window beside it); `ui-organization.md` U12.
- **Fonts and colours come from `UiTheme` and its tokens,** never literals (`element_inventory.py --check`, `colour_literals.py --check`).
- **Every window is on the layout grid** ([docs/port-notes/UI-12.md](docs/port-notes/UI-12.md); `GridRulesTests`, `FinalSweepTests`): a
  window never shrinks, nothing is cut at 100% or 150%, grid columns hold their values (`GridColumnFit`).
- **No button alone on a toolbar row** (owner, 2026-12-20): a button that would have a row of actions to itself joins the nearest row
  it belongs with ([toolbar-rows.md](docs/specs/toolbar-rows.md); the sweep's `lone-toolbar-button`); dialogs' bottom rows are not toolbars.
- **User-visible text says "Open PMS" / "Open PMS - Dental",** never OD or Open Dental, except the GPL attribution and vendor identifiers (`BrandTests`).
- **A visual change ships with a before/after gallery at 100% and 150%,** audited and fixed before the owner sees it; owner approvals go to
  [tests/WindowChecksTests/UiApproved/approved.tsv](tests/WindowChecksTests/UiApproved/approved.tsv). A test that pins a size or picture
  names the approved change that set it.

## C# (new code; leave legacy Open Dental code in its style unless you are changing it anyway)

- Never block on a task on the UI thread (`.Result`, `.Wait()`); `async void` only for event handlers, with a try/catch inside.
- `ConfigureAwait(false)` in library code (CodeBase, Business, DataConnectionBase), not in UI code.
- Touch controls only on their UI thread (`Control.BeginInvoke`/`InvokeAsync`, WPF `Dispatcher.InvokeAsync`).
- `using` every Font, Brush, Pen, Bitmap, Graphics, stream, DbConnection, DbCommand and DataReader you create; never dispose shared
  brushes or the theme's fonts.
- No hard-coded pixel sizes: scale with the control's DPI and the program's layout scaling (PerMonitorV2).
- Machine-readable text (files, SQL literals, HL7, XML, vendor bridges) is formatted and parsed invariantly, numbers through
  `ToStringNetFx` (`FormatParityTests`); only what a person reads uses the current culture. Compare identifiers and paths ordinally.
- SQL values go in as parameters in new code; in legacy SQL strings, every value goes through `POut`. Never concatenate raw input.
- **Device, vendor, file and HL7 input is untrusted:** bound sizes and lengths, allow only known types and characters, read XML with
  `DtdProcessing.Prohibit`, keep paths inside their base folder; refuse a bad input as a whole, with a reason in the log.
- Catch specific exceptions, rethrow with `throw;`, never leave a catch empty, and log with context.
- No new static mutable state; keep logic out of form code-behind so it is testable without a window or database; take time from a
  `TimeProvider` where a test needs to control it.
- `#nullable enable` in new files only (the project needs C# 8 or later); no project-wide switch in legacy projects.
- No BinaryFormatter (removed in .NET 9).

## Docs and the project site

- **Links must be valid.** Never link a file, heading or page that does not exist. `python -I tools/check_doc_links.py` must pass
  (the Docs workflow runs it on every push).
- Keep the docs tree by reader ([docs/README.md](docs/README.md)): `how-to/`, `admin/`, `develop/`, `specs/`, `decisions/`, `reports/`,
  `release-notes/`, `port-notes/`. A new document goes in its folder and in the index.
- **The project site (`site/`, GitHub Pages) stays current:** update it when a feature, release or doc it links changes.
- How-to guides are concise: the goal, the steps, a screenshot, links to the reference. Screenshots follow [docs/screenshots/README.md](docs/screenshots/README.md).

## Build and test

- Offline packages: set `OPMS_NUGET_OFFLINE` to the package folder; build `Debug | x64` ([docs/develop/building.md](docs/develop/building.md)).
- **Database work is plain SQL, on any system; .NET is never run on Linux** (owner, 2026-11-28): new fork steps are `.sql` files, and
  `new-database.sql` and the database checks are made with MariaDB and small scripts ([specs/cross-platform-database.md](docs/specs/cross-platform-database.md)).
- Tests need MariaDB 10.11 on `127.0.0.1:3306` (root, blank password): `tools\run-tests.ps1` ([docs/develop/testing.md](docs/develop/testing.md)).
- If the tree does not build because of another session's uncommitted edits, build a clean copy (`git archive HEAD` plus your files and
  the `third-party/` submodules) instead of touching their files.

<!-- BEGIN common rules: shared by every repository of the organization and maintained centrally; do not edit between these markers -->

## Common rules (every repository)

These are the organization's standing rules, the same in every repository; this repository's own rules are
above. Where the two differ, the repository's own rule wins.

### Working
- **Read first:** this file, the README and the design documents the README points to. A standing rule is
  added only when the owner makes one.
- **Ask the owner about what is theirs to decide** (owner, 2026-12-13): a product or design choice the
  documents leave open, a release, anything that publishes, deletes or reaches production. For routine,
  reversible steps, make the reasonable choice and say what you assumed.
- **Automate as much as possible; minimize staff tasks.** Software finishes its own work; a staff task is
  created only where a person must decide or act.
- **Know before the visit** (owner, 2026-12-20). Learn all that can be known before a patient's visit (coverage, the
  payer's history and limits, what the patient will owe) and put it in front of staff, ready to act on, so the
  practice can tell patients and parents up front and prevent write-offs.
- **Names where staff look, IDs where Claude reads** (owner, 2026-12-20). Text staff see directly (screens, tasks,
  alerts, Workflow, messages, printouts for staff) names a record as they know it (patient, date, code and tooth,
  carrier, amount), or carries a record reference that is named when read; IDs are too opaque for staff, and a number
  stays only where staff type or search it. Records read mostly by Claude or by tools (the audit trail, logs) store IDs
  and may show them; they need not be named on display, and never store a patient's name. Working text already stored
  was rewritten once; records of what happened stay as written.
- **Everything local.** Systems run on the practice's own servers and network and depend on no vendor's
  servers to work; nothing phones home; every outside integration is off until the practice turns it on.
- **One authoritative home for each kind of data**, and one writer per table; other systems go through it.
- **Each component has one function** (owner, 2026-11-29): keep the separation of concerns. A program, site or
  service does its own job only; a feature goes into the component whose job it is, not the one that is handy.
- **New areas go through the OpenPMS API; existing areas move to it whole** (owner, 2026-11-30 and 2026-12-10). A
  whole new area of the business (equipment maintenance, for example) reads and writes through the API from the start.
  An addition to an existing area follows that area's path: an area still served from the practice database (claims
  today) keeps its additions there, so no area is ever split between the two, and it moves to the API as a whole, in
  one release.
- **A move keeps the program's logic** (owner, 2026-12-12). When logic moves from the Open PMS program into the API
  (or another component), it behaves exactly as the program did. The only differences allowed are bugs in the program
  that the move fixes, each recorded as a deviation in the area's design document. Before such a move is released,
  it is reviewed against the program's code, step by step; every difference found is either fixed or documented
  as a bug fix the owner accepts.
- **Behaviour values are settings, edited in Open PMS** (owner, 2026-11-29): a value that shapes how the practice runs
  (hours, quiet hours, windows, delays, thresholds, limits staff may want to change) is never a constant in code. It
  becomes a setting, with today's value as its default, changed in the Open PMS program's setup and kept by the
  component that owns it (a service's own setting through that service's API; the program's in its preferences).
- **Decisions** are recorded with the date and the owner's words; one that supersedes another updates the
  older document in the same piece of work.
- **A standing rule the owner gives goes into the repositories** (owner, 2026-11-28): into this common section
  (Architecture `claude-common/`, synced to every CLAUDE.md) when it holds everywhere, else into the repository's
  own CLAUDE.md; an assistant's memory may point to it but is never the only record. CLAUDE.md states rules in
  its own words with the date; the owner's words go in the repository's decision record, not here.
- **Spend tokens carefully** (owner, 2026-11-28). Subagents are fine for work that is large and splits into
  independent pieces; plan the split first so each agent gets a substantial piece (a repository, a subsystem).
  Never one agent per file or per finding, and no panels of verifiers repeating the same check.
- **Tests clean up after themselves** (owner, 2026-12-12). Whatever a test makes (a database, a database account, a
  file, a process) is removed when that test ends, whether it passed or failed, by the test's own harness. A sweep
  after the run, or an hourly one, only catches what a killed run left; it is never the cleanup.
- **Periodic work catches up after downtime** (owner, 2026-12-13). A scheduled or periodic task whose time came while
  its server or service was down does what it missed when it is back: every missed run's work is done (once each,
  never twice), not skipped until the next scheduled time. Work tied to a date (a period's charge, a day's report)
  is done for each missed date; work whose moment has passed and no longer means anything (a reminder for a visit
  already over) is recorded as missed, not sent late.

### Identity and permissions
- **People sign in to their client, never to the API**, and no password ever reaches the API. A client
  the practice registered to authenticate its users tells the API whom it signed in; the API trusts the
  client's certificate. One thing made from a password may be sent (owner, 2026-12-23): the salted hash of an
  Open PMS user's new password, only for the API to store it; the API accepts it from nobody as a sign-in.
  Signing in with a domain (Active Directory) account stays, beside the program's own password.
- **Permissions are Open PMS's own model**, kept only in the practice database and granted in the program by
  its administrator. The API checks them on every request; a client only hides what a user cannot do.

### Security
- **No security by obscurity** (owner, 2026-11-28). Security rests only on what
  still holds when an attacker knows exactly how the system works: authentication, authorization checked on the
  server, encryption and signatures whose keys are kept in the key store, and database permissions. Never on a
  secret algorithm or format, a key, salt or password in the source code, an unkeyed hash presented as tamper
  protection, an address or port nobody is told about, or a control that is only hidden. A random credential
  kept secret (a token, a key in the key store) is not obscurity. Code that relies on obscurity today is listed
  and removed over time; none is added.

### Git
- **Work directly on the default branch.** No feature branches and no pull requests, however long the work
  takes. Release branches and tags follow the repository's own release rules.
- **When a piece of work is finished, commit and push it**, after its build and tests pass. Commit only your
  own files: other sessions may have uncommitted work in the same tree; never touch theirs to make a build
  pass (build a clean copy instead).
- A change that spans repositories names the related commits in each commit message.
- Keep each file's line endings and byte-order mark as they are; never run `sed -i` on tracked files that
  have CRLF or a BOM.

### Docs
- **Docs always reflect the current state.** A change that alters behaviour, setup, versions, paths or status
  updates every document that describes it in the same commit; no document describes something that is no
  longer true.
- **Links must be valid**; where the repository has a link checker, it must pass.

### Secrets and patient data
- **No secrets in any repository:** no passwords, keys, tokens, private keys or certificates' keys. Point to
  where they are kept. A secret found in a repository is changed, not just deleted: it stays in git history.
- **Never read production secrets files, and never ask for credentials in chat.** Steps that need secrets
  are scripts the owner runs.
- **Patient data never goes into a repository, a log, a URL or chat.** Logs, URL paths and error messages
  carry IDs only, never names, phone numbers, birth dates, message bodies or notes. Database error messages
  can quote values: never pass them through. An API answer's record names (`RecordReference.Name` on alerts,
  run items and refusals; owner, 2026-12-19) are answer data beside the message, not part of it: the message
  text keeps IDs only, and a name is never logged or stored with the text.
- **Synthetic data only** in tests, examples and screenshots: fictional patients, 555-01xx phone numbers,
  example.com addresses.

## Common rules (public repositories)

This repository is **public**. These rules are the same in every public repository of the organization.

- **Practice-neutral.** No practice, person, server, host, address or developer-path names in tracked files,
  and nothing about a particular office: its status or plans, and what it runs, even unnamed (its other
  programs, devices, vendors, payers, integrations). Write for any practice. Office material belongs in the
  organization's private repositories.
- **Check before every push:** search the change for office names, hosts and office systems.
- **Open all the way down:** every shipped file has published source, every dependency's licence is
  compatible with this repository's licence, and nothing is decompiled.
- **GitHub Actions may run** this repository's checks (public repositories only).
- Decisions recorded here are written for any practice; the office's own reasons stay in its private
  repositories.
- **No importers for a practice's reference data** (owner, 2026-12-07). Lists a practice loads into its database
  (procedure codes, fee schedules, carriers, medications, prescription templates, forms, task lists) are kept by the
  practice as reviewed SQL and applied as data steps, outside the product. No feature imports them from a file, a
  download or a list built into the code; features read them from the database. Importers inherited from Open
  Dental are not extended, and an added one is removed.

<!-- END common rules -->
