<img src="branding/logo-256.png" alt="Open PMS - Dental logo" width="96">

# Open PMS - Dental

**Free, open-source practice management software for dental offices, for Windows: derived from Open Dental, heavily extended.** Open PMS - Dental started from the [Open Dental](https://www.opendental.com) source code (v24.3.63) and keeps everything an office relies on: scheduling, charting, billing, insurance, imaging and reports, on Open Dental's database schema. Around that code it adds the Open Dental features through 26.2 written again from public documents, .NET 10 64-bit, a new look, a new 3D tooth chart, native imaging capture, new tools and its own test suites. It is written for one dental practice and published for anyone to use.

Licensed under the GNU AGPL v3 or later ([LICENSE](LICENSE)); the Open Dental code it started from keeps the GNU GPL v2 or later ([LICENSE-GPL-2.0.txt](LICENSE-GPL-2.0.txt)). The copyright notices and the attribution are in [NOTICE](NOTICE).

**Project site:** the website link in this repository's About panel (GitHub Pages, built from [`site/`](site/)).

## Screenshots

The program's own windows, with fictional patients and data only ([how they are made](docs/screenshots/README.md)).

![The Appointments module: a day of appointments in three operatories, the module bar on the left and the main toolbar on top](docs/screenshots/appointments.png)

| | |
|---|---|
| ![The Family module: a family of three with recall and a dental plan](docs/screenshots/family.png) | ![The Treatment Plan module: four planned procedures with insurance estimates](docs/screenshots/treatment-plan.png) |
| ![The Account module: charges, insurance portions and payments with their running balance, and the family's balances](docs/screenshots/account.png) | ![The Edit Appointment window: the appointment's settings, its procedures with their fees and the communications log](docs/screenshots/dialog-appointment-edit.png) |
| ![The 3D tooth chart with a crown, a filling, a sealant, an extraction and a root canal](docs/screenshots/tooth-chart.png) | ![Intraoral camera capture: five photos taken into a template, with a synthetic camera picture](docs/screenshots/camera-capture.png) |

## How it differs from Open Dental

Derived from Open Dental, heavily extended. In the program itself (`OpenPmsDental`, `OpenPmsDentalBusiness`, `WpfControlsOD`) about 73% of the lines are still Open Dental's and about 246,000 are new or rewritten; the tests, tools and native imaging, about 438,000 lines, are almost entirely new (measured on 2026-12-20). The full list, the numbers and how to measure them again are in [docs/differences.md](docs/differences.md).

- **No Open Dental HQ dependencies:** no eServices, registration keys, update servers or help browser, checked by `NoHqTests` on every run.
- **No limits and no licence fees:** no cap on the number of providers, users, clinics or workstations, and nothing to pay per provider; there are no registration keys.
- **Open code for Open Dental's closed parts:** the EHR features of Open Dental's closed `EHR.dll` rebuilt from public specifications (quality measures on CMS's 2027 catalog), `ODCrypt` rebuilt, the `Bridges.dll` vendor links and the `Sparks3D` and `ImagingDeviceManager` engines replaced by source in this repository; nothing decompiled ([details](docs/differences.md)).
- **Open Dental features through 26.2, re-implemented** from Open Dental's public documents, on the Open Dental 26.2.0 schema (all of 24.4 to 26.1, and the 26.2 changes chosen for the office).
- **.NET 10, 64-bit, self-contained**, in place of .NET Framework 4.8, 32-bit.
- **A new look:** Segoe UI, Fluent icons, colour tokens, every window on one spacing grid, new calendars, a progress ring, every message box in the program's theme.
- **A new 3D tooth chart** in WPF, in place of the DirectX and OpenGL engines.
- **Native imaging capture:** 64-bit TWAIN, sensor capture with 16-bit X-rays after a test capture verifies the device, camera and video capture.
- **The staff's own requests:** notes typed in place in Progress Notes, a tooth chart dragged larger, two modules side by side or in windows of their own, any period on every report, each X-ray in its slot while capturing, an image viewer with an enhance bar, a Chart that no longer flickers.
- **Records named the way staff know them:** alerts, the Workflow window, tasks and messages name the patient, claim or appointment, not its number; the patient number in place of the chart number.
- **Inventory and routine maintenance tracking**, new in this project.
- **Calls and texts**, new in this project: a CRM for leads and callers with its follow-up inbox, voicemail and texts; a softphone at each workstation, with click to call from every window and the caller's chart on an incoming call.
- **The practice's own OpenPMS API server**, new in this project: scheduled work (statements and aging, billing charges, recalls, e-mail, vendor jobs) runs there, not on a workstation; the API is the practice's clearinghouse and makes, sends and follows up its claims (or the setting Legacy Open Dental claims keeps the program's own); the Alerts window is one work list; the shared front desk devices.
- **Know before the visit:** the payer's history and frequency limits read before a visit, the appointment marked where the patient will owe and the reason on a $0 Treatment Plan row; predeterminations the provider decides; crown, bridge and denture claims that wait for the seat.
- **Updates the practice controls:** Help > Update installs a release from the practice's own update server without an administrator, signed with the practice's release key; every setup carries GitHub's build attestation.
- **Client-side security:** encrypted database connections verified against the office's own CA.
- **Tests:** about 13,700 test methods (Open Dental's public source had about 2,000), 134 new test projects, about 339,000 lines; see [docs/develop/testing.md](docs/develop/testing.md).

## Philosophy

- **Open, all the way down.** Every file the setup installs has published source. Closed libraries are rebuilt in the open or removed. Nothing is decompiled.
- **Nothing phones home.** The program talks to no vendor server of its own. Patient data, images and the program's services stay on the office network. Integrations talk directly to their vendor, stay off until the office turns them on, and carry no advertising or recommended vendors.
- **Nothing is cut.** Every feature and every test is kept and ported, also ones a given office does not use, unless the owner deliberately removes one.
- **Familiar to staff.** The database follows Open Dental's schema, so an office can move over from Open Dental, and the workflows stay where staff expect them.
- **Current and native.** .NET 10, 64-bit, the newest stable version of every library from official sources, and each vendor's native 64-bit interface first.

## How we work

- **Re-implemented, not merged.** Open Dental's public source stops at 24.3.63. Features of later versions, through 26.2, are written again from Open Dental's public manual, release notes and database documents; the schema follows Open Dental 26.2.
- **Small packages.** Every change is a package with a plan, a port note in [docs/port-notes/](docs/port-notes/) and its own tests. It gets an independent review and reaches `main` only after a full build and the test suites pass.
- **Practice-neutral and synthetic.** No practice names, server names or developer paths in tracked files; tests use synthetic data on scratch databases that they drop afterwards. A test checks every tracked file for the names.

## Features

- **Scheduling:** the appointment book with operatories and providers, recall, the ASAP and unscheduled lists, confirmations.
- **Patients:** families and guarantors, demographics, medical history, sheets and patient forms.
- **Clinical:** a 3D tooth chart (rebuilt in WPF), the perio chart, procedures and progress notes, treatment plans, prescriptions.
- **Imaging:** the Imaging module with open-source TWAIN scanning, native sensor capture and an in-house DICOM reader.
- **Billing:** accounts, payments, payment plans, adjustments and statements.
- **Insurance:** plans and benefits, estimates, printed and electronic claims (X12), electronic remittances; claims through the practice's OpenPMS API, and the payer's history and frequency limits before a visit.
- **Reports:** standard reports, custom RDL reports and dashboards.
- **Running the practice:** multiple clinics, users and permissions with an audit trail, task lists, a wiki, email, HL7 interfaces, a Middle Tier server.
- **New in this fork:** inventory tracking and routine maintenance tracking; a CRM for leads and callers with calls and texts, a softphone with click to call; through the OpenPMS API, the practice's scheduled work, claims, workflow and alerts, and the shared front desk devices; updates from the practice's own update server.
- **Under the hood:** .NET 10, 64-bit and self-contained (the program carries its own runtime); MariaDB; encrypted database connections with the office's own CA; the database password kept with Windows DPAPI.

## Status and roadmap

December 2026, on `main`:

- **Independent of Open Dental Software, Inc.:** no eServices, registration keys, update servers or help browser; `NoHqTests` checks on every run that nothing calls Open Dental's servers.
- **Open Dental features through 26.2** (the 26.2 changes chosen with the owner) on Open Dental's 26.2.0 schema. An Open Dental 24.3.63, 25.3.48 or 26.2 database can be adopted (rehearsed on synthetic data).
- **Version 0.5.1 is the current release** ([download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v0.5.1), [release notes](docs/release-notes/v0.5.1.md)): records named the way staff know them in alerts, the Workflow window and the program's messages; tabs in the Alerts window, and alerts that open the setting or record to fix; a secondary claim's primary EOB picked page by page in Edit Claim; one choice of pictures and narrative per tooth in Attachments for the Claim; and fixes from the staff's report after 0.5 (Treatment Plan, a failed OpenPMS API request, the tooth chart). Before updating, follow the release notes' "Before you install this version": the OpenPMS API is deployed the same evening. Version 0.5 ([release notes](docs/release-notes/v0.5.md)) moved the claims area to the OpenPMS API, with the setting Legacy Open Dental claims to keep it in the program.
- **Not code-signed yet:** releases are unsigned, so Windows SmartScreen may warn about them and Smart App Control may block them. How to
  check a download: the [code signing policy](docs/code-signing-policy.md); what the program sends and when: the
  [privacy statement](docs/privacy.md); how to report a security problem: the [security policy](SECURITY.md).
- **The UI refresh is done** ([docs/specs/ui-refresh-plan.md](docs/specs/ui-refresh-plan.md)), approved by the owner on 2026-11-24: new colours, controls, window frame, Fluent icons, Segoe UI 9 pt, every window laid out on one spacing grid, calendars in the new style and a progress ring.

Next: version 0.5.2, with the payer's history before a visit, crown, bridge and denture claims dated on the seat, the patient number in place of the chart number and names in place of numbers in tasks and messages (collected in the [release notes so far](docs/release-notes/next.md)); then scribing with a local speech-to-text model, and more of the program's data through the OpenPMS API. The full roadmap with the owner's decisions is [docs/roadmap.md](docs/roadmap.md).

## Building

You need Windows 11 64-bit and:

- **Build Tools for Visual Studio 2026** (or Visual Studio 2026), with the .NET desktop, C++ (MSVC v143) and testing tools; one command installs them, see [docs/develop/building.md](docs/develop/building.md#prerequisites).
- **The .NET SDK that `global.json` pins** (10.0.115), machine-wide or per user.
- **The offline package folder.** The build downloads nothing: `nuget.config` restores from the folder that `OPMS_NUGET_OFFLINE` names, with the packages of `Directory.Packages.props`.

Get the source with its submodules (PDFsharp/MigraDoc, WeCantSpell.Hunspell and the Direct Project are built from their upstream source):

```bash
git clone --recurse-submodules https://github.com/Marysville-Dental-Center/OpenPMS-Dental.git
```

Build `OpenDental.Local.slnf` (the program, its libraries, services and tools, and every test project under `tests/`) in Visual Studio as `Debug | x64`, or from PowerShell at the repository root:

```powershell
. .\tools\Initialize-BuildEnvironment.ps1; Initialize-BuildEnvironment -RepoRoot (Get-Location).Path
& "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\MSBuild.exe" OpenDental.Local.slnf -restore -p:RestoreLockedMode=true -p:Configuration=Debug -p:Platform=x64 -m -nodeReuse:false
```

The program is `OpenPmsDental\bin\Debug\OpenPmsDental.exe`. Run the tests (they need MariaDB 10.11 on `127.0.0.1:3306`, user `root`, blank password):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput
```

Create a development database (the seed's fictional demo practice; log in as `Admin`, blank password) and point the program at it:

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-DevDatabase.ps1 -WithSampleData -WriteConfig
```

The full reference, with the solution layout, version numbers and every option, is [docs/develop/building.md](docs/develop/building.md). The release build and the setup are in [docs/develop/release-process.md](docs/develop/release-process.md).

## More

- [All documentation](docs/README.md): every document, by who reads it.
- [How-to guides](docs/how-to/README.md): setting up a new database, moving from Open Dental, X-rays, photos, inventory, maintenance, the OpenPMS API, claims, the payer's history before a visit, the CRM, the softphone.
- [Installing in an office](docs/admin/installing.md): the database server, the workstations and updates.
- [How Open PMS - Dental differs from Open Dental](docs/differences.md): the changes, what stayed, what was removed, and the numbers.
- [Code signing policy](docs/code-signing-policy.md) and [privacy statement](docs/privacy.md): how to check a download, and what the
  program sends (nothing, unless the practice asks for it).
- [Testing](docs/develop/testing.md): what the tests cover and how to run them.
- [Repository layout](docs/develop/repository-layout.md): what each folder holds, the branches, Open Dental's own resources.
- [Owner decisions and questions](docs/decisions/owner-questions.md) and the [port notes](docs/port-notes/) of every package.

## License

Everything this fork adds or changes is licensed under the **GNU AGPL v3 or later** (since 2026-12-05); [LICENSE](LICENSE) holds the AGPL version 3 text. Open Dental's own code keeps the license its files give, "either version 2 of the License, or (at your option) any later version" (**GNU GPL v2 or later**; [LICENSE-GPL-2.0.txt](LICENSE-GPL-2.0.txt)), wherever it is. [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) lists the third-party components the program ships.

The AGPL combines with GPL version 3 but not with version 2, so in the program Open Dental's code is conveyed under the **GNU GPL v3** (which its "or later" allows), and the fork's code and PDFsharp and MigraDoc 6.5 keep the AGPL's terms. By section 13 of both licenses, the AGPL's requirements on interaction through a network apply to the combination as a whole: whoever lets users reach a modified version of the program over a network, such as a hosted service or Middle Tier, must prominently offer those users the Corresponding Source of the whole program. The PDFsharp built here is itself a modified version (one file replaced, see below), so this covers the program as released too, even without local changes: a link to the release's `OpenPmsDental-<version>-source.zip` does it. [LICENSE-GPL-3.0.txt](LICENSE-GPL-3.0.txt) holds the GPL version 3 text; [NOTICE](NOTICE) explains it.

PDFsharp and MigraDoc 6.5.0 (empira's AGPL source, tag v6.5.0) and WeCantSpell.Hunspell 7.0.1 are built here from their source, git submodules under `third-party/`. The PDFsharp built here replaces one file, empira's wrapper around its closed `PdfSharp.License.dll`, with an open one (a modified version under AGPL section 5a), so every file the setup installs has published source. Each release publishes its complete source as `OpenPmsDental-<version>-source.zip` next to the setup ([docs/develop/third-party-source-builds.md](docs/develop/third-party-source-builds.md)).

Names that existing installations and databases depend on keep Open Dental's spelling: the database, `FreeDentalConfig.xml`, the Middle Tier's service names, and internal type names. The program's own assemblies carry the code name `OpenPmsDental` ([docs/port-notes/RENAME.md](docs/port-notes/RENAME.md)).
