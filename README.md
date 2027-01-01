<img src="branding/logo-256.png" alt="Open PMS - Dental logo" width="96">

# Open PMS - Dental

**Free, open-source practice management software for dental offices, for Windows: derived from Open Dental, heavily extended.** Open PMS - Dental started from the [Open Dental](https://www.opendental.com) source code (v24.3.63) and keeps what an office works with every day: scheduling, charting, billing, insurance, imaging and reports, on Open Dental's database schema. Around that code it adds the Open Dental features through 26.2 written again from public documents, .NET 10 64-bit, a new look, a new 3D tooth chart, native imaging capture, new tools and its own test suites. It is written for one dental practice and published for anyone to use. **Today it is ready for a practice that begins with it. The tool that moves an Open Dental practice over isn't finished yet** ([for whom](#is-it-for-your-practice)).

Licensed under the GNU AGPL v3 or later ([LICENSE](LICENSE)); the Open Dental code it started from keeps the GNU GPL v2 or later ([LICENSE-GPL-2.0.txt](LICENSE-GPL-2.0.txt)). The copyright notices and the attribution are in [NOTICE](NOTICE).

**Project site:** the website link in this repository's About panel (GitHub Pages, built from [`site/`](site/)).

## Is it for your practice?

| Your practice | |
|---|---|
| **begins with Open PMS** | Yes, with what stands below. Start with [Set up a new practice](docs/how-to/set-up-a-new-database.md) |
| **has Open Dental** | Not yet. Open PMS uses Open Dental's database, so yours fits. The tool that moves an existing database to the new server isn't finished yet: please wait for it, and don't try it with your practice's data. [What you can look at meanwhile](docs/how-to/move-from-open-dental.md) |
| **has Open PMS 0.5.3** or an earlier version | Not yet, for the same reason: your database fits, and the tool that moves it to the new server isn't finished. Please wait for it, and go on with the version that you have |
| **is in Canada, or exchanges HL7 messages** with other programs or a medical lab | No, not with this version |

**It needs:**

- **A server with Linux** in the practice, for the [OpenPMS API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service), which brings the database along. It can be a virtual computer.
- **A Windows domain.** Everybody signs in with a Windows account of their own; without a domain nobody can.
- **Windows 11, 64-bit,** on every computer.

**It doesn't do yet:**

- **Send claims through a clearinghouse of the server's.** Claims go on paper, or [through a clearinghouse that the practice has a contract with](docs/how-to/send-claims-through-your-own-clearinghouse.md).
- **Keep the phone system's calls and voicemails in the CRM.** The softphone places and takes calls; texts need an account at the service that the server's README names.
- **Calculate the EHR quality measures.**
- **Show the texts of the procedure codes (CDT).** They belong to the American Dental Association; you type in those that you have a license for.

The server's own README has its list.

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
- **Open code for Open Dental's closed parts:** the EHR features of Open Dental's closed `EHR.dll` rebuilt from public specifications (the calculation of the quality measures isn't available yet), `ODCrypt` rebuilt, the `Bridges.dll` vendor links and the `Sparks3D` and `ImagingDeviceManager` engines replaced by source in this repository; nothing decompiled ([details](docs/differences.md)).
- **Open Dental features through 26.2, re-implemented** from Open Dental's public documents, on the Open Dental 26.2.0 schema (all of 24.4 to 26.1, and the 26.2 changes chosen for the office).
- **.NET 10, 64-bit, self-contained**, in place of .NET Framework 4.8, 32-bit.
- **A new look:** Segoe UI, Fluent icons, colour tokens, every window on one spacing grid, new calendars, a progress ring, every message box in the program's theme.
- **A new 3D tooth chart** in WPF, in place of the DirectX and OpenGL engines.
- **Native imaging capture:** 64-bit TWAIN, sensor capture with 16-bit X-rays after a test capture verifies the device, camera and video capture.
- **Two modules at once:** a second module beside the first, or a module in a window of its own beside the program.
- **Inventory and routine maintenance tracking**, new in this project.
- **Calls and texts**, new in this project: a CRM for leads and callers with its follow-up inbox and texts; a softphone at each workstation, with click to call from every window and the caller's chart on an incoming call.
- **The practice's own OpenPMS API server**, new in this project: scheduled work (statements and aging, billing charges, recalls, e-mail, vendor jobs) runs there, not on a workstation; claims go out through the program's own connections to the practice's clearinghouse (the setting Legacy Open Dental claims), or through a connector that is added to the server; the Alerts window is one work list, each alert opening the record or setting to fix; the shared front desk devices.
- **Know before the visit** (where the server can ask the payers): the payer's history and frequency limits read before a visit, the appointment marked where the patient will owe and the reason on a $0 Treatment Plan row; predeterminations the provider decides; crown, bridge and denture claims that wait for the seat.
- **Updates the practice controls:** Help > Update installs a release from the practice's own update server without an administrator, signed with the practice's release key; every setup carries GitHub's build attestation.
- **Security:** each computer talks only to the practice's server, over TLS 1.3, with a certificate of the practice's own authority on both sides; no computer has a connection to the database or a password of it.
- **Tests:** about 13,700 test methods (Open Dental's public source had about 2,000), 134 new test projects, about 339,000 lines; see [docs/develop/testing.md](docs/develop/testing.md).

## Philosophy

- **Open, all the way down.** Every file the setup installs has published source. Closed libraries are rebuilt in the open or removed. Nothing is decompiled.
- **Nothing phones home.** The program talks to no vendor server of its own. Patient data, images and the program's services stay on the office network. Integrations talk directly to their vendor, stay off until the office turns them on, and carry no advertising or recommended vendors.
- **Nothing is cut.** Every feature and every test is kept and ported, also ones a given office does not use, unless the owner deliberately removes one. What a version doesn't have, [its notes](docs/release-notes/v1.0.md#what-ends) say.
- **Familiar to staff.** The database follows Open Dental's schema, and the workflows stay where staff expect them. So an Open Dental practice's database fits; the tool that moves it to the new server [isn't finished yet](#is-it-for-your-practice).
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
- **Insurance:** plans and benefits, estimates, printed and electronic claims (X12), electronic remittances; frequency limits, with the payer's history where the server can ask for it.
- **Reports:** standard reports for any period, and dashboards.
- **Running the practice:** multiple clinics, users and permissions with an audit trail, task lists, email.
- **New in this fork:** inventory tracking and routine maintenance tracking; a CRM for leads and callers with calls and texts, a softphone with click to call; through the OpenPMS API, the practice's scheduled work, claims, workflow and alerts, and the shared front desk devices; updates from the practice's own update server.
- **Under the hood:** .NET 10, 64-bit and self-contained (the program carries its own runtime); MariaDB; everything through the practice's own OpenPMS API server, which knows the practice's computers by a certificate of the office's own CA; no computer holds a password of the database.

## Status and roadmap

January 2027, on `main`:

- **Independent of Open Dental Software, Inc.:** no eServices, registration keys, update servers or help browser; `NoHqTests` checks on every run that nothing calls Open Dental's servers.
- **Open Dental features through 26.2** (the 26.2 changes chosen with the owner) on Open Dental's 26.2.0 schema. A database of Open Dental 24.3.63, 25.3.48 or 26.2 fits; the tool that moves one to the new server isn't finished yet.
- **Version 1.0.4 is the current release** (January 1, 2027; [download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v1.0.4), [release notes](docs/release-notes/v1.0.4.md)): the program works through the practice's own OpenPMS API server, you sign in with your Windows account, and what a colleague saved meanwhile is not replaced without a word.
  **It is for new practices, and needs that server, on Linux, and a Windows domain** ([set up a new practice](docs/how-to/set-up-a-new-database.md)).
- **Version 0.5.3, the one before,** works directly with the practice's database, without the server. It stays there for a practice that has it or has no such server. Its limit: the tool that moves its database to the server of 1.0.4 isn't finished yet ([download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v0.5.3), [release notes](docs/release-notes/v0.5.3.md)): Send Later and Send Now on a failed claim; PDF, Word and text files attached to a claim; previews that no longer close the program over a printer; the tooth chart's resize frame without lag; and resizable columns in every list.
- **Not code-signed yet:** releases are unsigned, so Windows SmartScreen may warn about them and Smart App Control may block them. How to
  check a download: the [code signing policy](docs/code-signing-policy.md); what the program sends and when: the
  [privacy statement](docs/privacy.md); how to report a security problem: the [security policy](SECURITY.md).
- **The UI refresh is done** ([docs/specs/ui-refresh-plan.md](docs/specs/ui-refresh-plan.md)), approved by the owner on 2026-11-24: new colours, controls, window frame, Fluent icons, Segoe UI 9 pt, every window laid out on one spacing grid, calendars in the new style and a progress ring.

What `main` has since 1.0.4 is in [the next version's release notes](docs/release-notes/next.md). The full roadmap with the owner's decisions is [docs/roadmap.md](docs/roadmap.md).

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

Create a development database (the seed's fictional demo practice; log on as `Admin` with an empty box, and choose a password) and point the program at it:

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-DevDatabase.ps1 -WithSampleData -WriteConfig
```

The full reference, with the solution layout, version numbers and every option, is [docs/develop/building.md](docs/develop/building.md). The release build and the setup are in [docs/develop/release-process.md](docs/develop/release-process.md).

## More

- [All documentation](docs/README.md): every document, by who reads it.
- [How-to guides](docs/how-to/README.md): setting up a new practice, X-rays, photos, inventory, maintenance, the OpenPMS API, claims, the payer's history before a visit, the CRM, the softphone.
- [Set up a new practice](docs/how-to/set-up-a-new-database.md): from the server to the first sign-in.
- [Installing in an office](docs/admin/installing.md): the reference for the setup, the workstations and updates.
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
