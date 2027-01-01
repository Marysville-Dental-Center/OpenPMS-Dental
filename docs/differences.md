# How Open PMS - Dental differs from Open Dental

Open PMS - Dental is **derived from Open Dental, heavily extended**. It started from Open Dental's public source code at version
24.3.63 (commit `d804c1954`, the last commit of that source) and keeps its database schema, its modules and the way staff work in them.
Most of the program's code is still Open Dental's; what this project adds is a large body of new and rewritten code around it: the
features of later Open Dental versions written again from public documents, a new platform, a new look, new imaging and new tools, and the
tests for all of it. Open PMS - Dental is not affiliated with or endorsed by Open Dental Software, Inc.

![The Appointments module with a fictional day of appointments](screenshots/appointments.png)

## What is different

- **No limits and no licence fees.** The program puts no cap on the number of providers, users, clinics or workstations, and there is
  nothing to pay per provider: there are no registration keys or support-plan checks.
- **No Open Dental HQ dependencies.** No eServices, registration keys, update servers or help browser; nothing calls Open Dental
  Software's servers, and `NoHqTests` checks that on every test run ([decoupling-plan.md](specs/decoupling-plan.md), [NoHqTests/](../NoHqTests/)).
- **Open code for Open Dental's closed parts.** Open Dental shipped several parts of the program only as closed DLLs, without source.
  Each is rebuilt as open code or removed on purpose: the EHR features of `EHR.dll`, rebuilt from public specifications ([ehr-rebuild-plan.md](specs/ehr-rebuild-plan.md));
  the clinical quality measures are on CMS's 2027 catalog, but their calculation is not available in this version; `ODCrypt.dll`, rebuilt as the open
  `ODCrypt` project; the vendor links of `Bridges.dll` (QuickBooks Online, Microsoft 365, USPS, CareCredit, PostcardMania), now source in
  the business layer; the `Sparks3D` tooth chart engine, replaced by the new WPF chart; `ImagingDeviceManager.dll`, replaced by the native
  capture projects; the needed parts of `CDT.dll` moved into open code. Removed with their features: the help browser
  (`OpenDentalHelp.dll`), the cloud edition (`VirtualWeb.dll`) and the local REST API (`ODApi.dll`); the five launches of `VBbridges.dll`
  say the link is not available, and Suni sensors capture through Suni's TWAIN driver
  ([third-party-binaries-audit.md](reports/third-party-binaries-audit.md)). Nothing was decompiled.
- **Open Dental features through 26.2, re-implemented.** Open Dental's public source stops at 24.3.63. The features of 24.4 to 26.1 and the
  chosen 26.2 changes are written again from Open Dental's public manual, release notes and database documents, on the Open Dental 26.2.0
  schema ([features-24.4.md](specs/features-24.4.md) to [features-26.2.md](specs/features-26.2.md),
  [schema-changes-24.3-to-26.1.md](specs/schema-changes-24.3-to-26.1.md), [schema-changes-26.1-to-26.2.md](specs/schema-changes-26.1-to-26.2.md)).
- **.NET 10, 64-bit, self-contained.** The program, its libraries, tools and services moved from .NET Framework 4.8 (32-bit) to .NET 10
  x64, with the runtime in the program folder ([net10-plan.md](specs/net10-plan.md)).
- **A new look.** Segoe UI 9 pt everywhere, Fluent icons for every button picture, colour tokens, the program's own window frame, every
  window laid out again on one spacing grid, calendars in the new style, a vector progress ring and keyboard focus without flicker
  ([ui-refresh-plan.md](specs/ui-refresh-plan.md); [UI-CAL](port-notes/UI-CAL.md), [UI-LOAD](port-notes/UI-LOAD.md),
  [UI-FOCUS](port-notes/UI-FOCUS.md)). Since 0.5 every message box of the program and its tools is in the same look
  ([themed-message-box.md](specs/themed-message-box.md)), and no toolbar row holds a single button
  ([toolbar-rows.md](specs/toolbar-rows.md)).
- **A new 3D tooth chart.** The tooth chart is drawn in WPF with Helix Toolkit, in place of the DirectX 9 and OpenGL engines, with free
  text and orthodontic hardware ([wpf-tooth-chart-plan.md](specs/wpf-tooth-chart-plan.md)).
- **Native imaging capture.** Open-source TWAIN scanning with the 64-bit data source manager, native sensor capture with 16-bit X-rays once
  a test capture has verified the device, intraoral camera and video capture, and an in-house DICOM reader
  ([imaging-capture-design.md](specs/imaging-capture-design.md), [CAP](port-notes/CAP.md), [IMG-TESTCAP](port-notes/IMG-TESTCAP.md),
  [intraoral-capture-setup.md](admin/intraoral-capture-setup.md), [dicom-reader.md](specs/dicom-reader.md)).
- **Two modules at once.** A second module beside the first in the main window, or a module in a window of its own beside the program
  ([fb2-modules-side-by-side.md](specs/fb2-modules-side-by-side.md), [fb2d-windows-beside-the-program.md](specs/fb2d-windows-beside-the-program.md)).
- **Inventory and routine maintenance tracking**, new in this project ([inventory-tracking.md](specs/inventory-tracking.md),
  [routine-maintenance.md](specs/routine-maintenance.md)).
- **Calls and texts**, new in this project: a CRM for leads and callers with its follow-up inbox, voicemail and texts; a softphone at each
  workstation, with click to call from every window and the caller's chart on an incoming call ([crm.md](specs/crm.md),
  [click-to-call.md](specs/click-to-call.md)).
- **Dictated chart notes**, new in this project: spoken into a group note, from the screen or with a worn microphone's button, transcribed on the
  practice's own computer and checked before they go into the note ([scribe-1-dictation.md](specs/scribe-1-dictation.md)).
- **The practice's own OpenPMS API server**, new in this project. The program reads and saves everything through an API server on the practice's own network
  ([openpms-api-mode.md](specs/openpms-api-mode.md), [api-reads.md](specs/api-reads.md)):
  - **Scheduled work runs there, not on a workstation** (0.4): statements and aging, billing charges, recalls, e-mail, claim snapshots,
    the HIE export and the outside vendors' jobs ([scheduled-processes-api.md](specs/scheduled-processes-api.md)).
  - **Claims** (0.5): the API is the practice's clearinghouse and makes each day's claims, sends them, imports the reports and posts the
    remittances. With the setting Legacy Open Dental claims, the program sends the claims through the practice's own clearinghouse
    ([clearinghouse-openpms-api.md](specs/clearinghouse-openpms-api.md), [claims-move-program.md](specs/claims-move-program.md)).
  - **One work list:** the Alerts window, in tabs, holds what the API and the program need from a person; each alert names the record it
    is about and opens the setting or record to fix ([alert-open-targets.md](specs/alert-open-targets.md),
    [record-names.md](specs/record-names.md)); the Workflow window shows the practice's jobs and their runs.
  - **The front desk devices** shared by staff, with their PINs, and **planned visits released** for online booking or for staff
    ([scheduling-releases.md](specs/scheduling-releases.md)).
- **Know before the visit.** What can be known before a patient's visit is put in front of staff ready to act on, so the practice can tell
  the patient up front and prevent write-offs: the payer's history and frequency limits read before the visit, a mark on the appointment
  where the patient will owe, and the reason on a Treatment Plan row at $0 ([payer-history-frequencies.md](specs/payer-history-frequencies.md));
  predeterminations the provider decides ([predetermination-decision.md](specs/predetermination-decision.md)); a crown, bridge or denture
  claim that waits for its seat ([seat-date-claims.md](specs/seat-date-claims.md)); a secondary claim's primary EOB and the provider's
  pictures and narrative for each tooth ([primary-eob-attach.md](specs/primary-eob-attach.md),
  [procedure-attachments-flow.md](specs/procedure-attachments-flow.md)).
- **Updates the practice controls.** Help > Update installs a newer release from the practice's own update server, through a service. An
  administrator is needed only once at each computer, to trust the practice's release key; each release is signed with the practice's release key, and from 0.4 every setup carries
  GitHub's build attestation ([update-check.md](specs/update-check.md), [update-service.md](specs/update-service.md),
  [code-signing-policy.md](code-signing-policy.md#the-build-attestation)).
- **Windows accounts.** Everybody signs in with their Windows account, not with a password of the program ([how-to](how-to/sign-in.md)).
- **No user queries.** User Query, saved queries and report files of a practice's own (RDL) are gone; the built-in reports stay ([why](specs/api-reads.md#91-user-query-and-report-files-end)).
- **Security on the client side.** A workstation has no connection to the database and no account there. It talks to the practice's OpenPMS API server, encrypted (TLS 1.3), with a certificate of its own and the server's verified against the office's own certificate authority
  ([how-to](how-to/set-up-the-openpms-api.md), [the certificates](admin/db-connection-security.md)); updated libraries,
  WebView2 in place of the Internet Explorer control ([roadmap](roadmap.md)).
- **Open all the way down.** Every file the setup installs has published source: PDFsharp/MigraDoc and the spell checker are built from
  their source, closed libraries are rebuilt in the open or removed ([third-party-source-builds.md](develop/third-party-source-builds.md),
  [third-party-binaries-audit.md](reports/third-party-binaries-audit.md)).
- **Tests.** 134 test projects under `tests/`, about 339,000 lines, all new, run on scratch databases with synthetic data; next to Open
  Dental's own `UnitTests` and `UnitTestsCore` (about 2,000 test methods at the fork point), which are kept and run on every full check.
  Together about 13,700 test methods (all counted on 2026-12-20; [testing.md](develop/testing.md)).

## What stayed

- **The database.** The schema follows Open Dental's (26.2.0), and an Open Dental 24.3.63, 25.3.48 or 26.2 database can be adopted
  ([adoption-runbook.md](admin/adoption-runbook.md)). Names that installations depend on keep Open Dental's spelling: the database,
  `FreeDentalConfig.xml`, the Middle Tier's service names and internal type names ([RENAME](port-notes/RENAME.md)).
- **The way staff work.** The same modules (Appointments, Family, Account, Treatment Plan, Chart, Imaging, Manage), the same windows and
  the same workflows, in the new look.
- **The credit and Open Dental's license.** Open Dental's code keeps the GNU GPL v2 or later (conveyed as GPL v3 in the program), with
  every Open Dental copyright line and GPL notice kept ([NOTICE](../NOTICE), [LICENSE-GPL-2.0.txt](../LICENSE-GPL-2.0.txt)). What changed:
  everything the fork adds or changes is under the GNU AGPL v3 or later since 2026-12-05 ([LICENSE](../LICENSE)), so a changed version
  offered as a network service must offer its users the source.

## What was removed

1,240 of Open Dental's code files have no counterpart any more (about 184,000 hand-written lines). Most of them are Open Dental
Software's own services and internal tools: the eServices and web service clients (Web Sched, mass e-mail, e-mail hosting, the mobile web),
registration keys and resellers, the update servers, bug submission, the job manager and the company's internal tools. A file rewritten
so far that less than half of it is left also counts here, with its new version counted as new.

Open Dental's tamper detection ("Database Integrity") is removed too: the program neither computes nor checks the `SecurityHash` columns,
which stay in the schema with their values, and there is no warning triangle or Security Hashes tool
([remove-tamper-detection.md](specs/remove-tamper-detection.md)). So is the security log's hash: the program writes no `securityloghash`
rows (the table stays, with its rows) and the Audit Trail shows no entry in red ([remove-security-log-hash.md](specs/remove-security-log-hash.md)).

**Not in this version**, since the program works through the OpenPMS API: messages with other programs by HL7, eClinicalWorks, Canadian claims (the program does not start in Canada), the calculation of
the EHR quality measures, User Query and report files of a practice's own, claims in the old format 4010, passwords of the program's own, and backups made by the program: the server makes them, and the
program shows them. [What takes their place](admin/move-to-the-openpms-api.md#what-is-gone-and-what-takes-its-place).

## The numbers

Measured at commit `980c33f9f` (December 20, 2026) against the fork point `d804c1954` (Open Dental 24.3.63.0) with
[tools/ForkMeasure/measure_fork.py](../tools/ForkMeasure/measure_fork.py):

| Part | Lines | Unchanged from Open Dental | Strict (lines of 25+ characters) | New or rewritten lines |
|---|---:|---:|---:|---:|
| Hand-written code, all projects | 1,571,973 | 53.9% | 49.5% | 725,421 |
| The program (`OpenPmsDental`, `OpenPmsDentalBusiness`, `WpfControlsOD`) | 902,508 | 72.7% | 69.6% | 246,093 |
| Tests (`tests/`) | 338,654 | 0.6% | 0.6% | 336,609 |
| Tools (`tools/`) | 59,523 | 0% | 0% | 59,523 |
| Native imaging (`ImagingCapture`, `ImagingDeviceManager`, `OpenPmsDentalHelper32`) | 41,950 | 0% | 0% | 41,950 |
| Generated files (designer files, `Crud/`, the init SQL, `AssemblyInfo.cs`) | 357,667 | 79.0% | 76.4% | 75,266 |

- **New files:** 4,112 hand-written code files (4,393 counting generated ones). **Removed:** 1,240 Open Dental code files, 246,485 lines
  (184,091 hand-written).
- **For comparison:** Open Dental at the fork point has 6,187 code files and 1,449,417 lines (1,071,221 hand-written).
- **In short:** about 73% of the program itself is Open Dental's code, unchanged apart from the product name; about 246,000 lines of the
  program are new or rewritten; the tests, tools and native imaging (about 438,000 lines) are almost entirely new.
- **Over time:** on November 24, 2026 (commit `1616a3683`, before 0.1) the program was 80.8% Open Dental's, with about 158,000 lines new
  or rewritten, and the tests, tools and native imaging about 360,000 lines.

**How it is measured.** Code files only (`.cs .xaml .sql .ps1 .psm1 .py .js .cpp .h .vb .cshtml .css .html`). A line counts when it has a
letter or a digit; whitespace is removed and the product rename is folded (`OpenPmsDental*` and `OpenDent*` names become one token), so a
line changed only by the rename still counts as Open Dental's. Each file is paired with its Open Dental file by git's rename and copy
detection (50% similarity) or by its path; a line is unchanged when the paired Open Dental file holds the same line. Generated files are
reported apart. The measure is line based: a moved line counts as unchanged, a line with one changed character as rewritten. Details in
[tools/ForkMeasure/README.md](../tools/ForkMeasure/README.md).

**Run it again** from the repository root (Python 3 and git, about a minute):

```
python tools/ForkMeasure/measure_fork.py d804c1954 980c33f9f
python tools/ForkMeasure/measure_fork.py d804c1954 HEAD
```

## Screenshots

The pictures in [screenshots/](screenshots/) are the program's own windows with fictional data only; how they are made is in
[screenshots/README.md](screenshots/README.md).
