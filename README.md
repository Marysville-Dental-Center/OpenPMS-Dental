<img src="branding/logo-256.png" alt="Open PMS - Dental logo" width="96">

# Open PMS - Dental

**Free, open-source practice management software for dental offices:** scheduling, charting, billing, insurance, imaging and reports. A Windows program and a [web app](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web) (in beta) work through one server of the practice's own, and both are built on an [open API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) that a program of your own can use too. It grew from the [Open Dental](https://www.opendental.com) source code (v24.3.63) and keeps its database schema and its way of working, on a new architecture; it has no licence fees, and nothing phones home.

**Version 1.1 is the current release** (January 2, 2027): [download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v1.1), [release notes](docs/release-notes/v1.1.md). The project site is the website link in this repository's About panel. Licensed under the GNU AGPL v3 or later ([LICENSE](LICENSE)); copyright and attribution are in [NOTICE](NOTICE).

**New in 1.1:** a payment plan says what is paid and left of each installment, and an ERA stays open while money of it is on no claim. A prescription is compared with the patient's allergies, whichever way it is written. HL7 messages and claims to Canada's networks go through the practice's server. They are off until the practice turns them on, and tested with made-up messages only so far. X-rays, photos, and a before and after can be shared with the patient, where the practice's own website uses the OpenPMS API: Open PMS brings no page for patients yet.

![The Appointments module: a day of appointments in three operatories, the module bar on the left and the main toolbar on top](docs/screenshots/appointments.png)

[What it does, with more pictures](docs/features.md), and [how it differs from Open Dental](docs/differences.md).

## How it runs

<picture>
  <source media="(max-width: 600px)" srcset="docs/screenshots/architecture-phone.svg">
  <img src="docs/screenshots/architecture.svg" alt="In the practice: Windows 11 computers run Open PMS - Dental. People sign in with their Windows account at the practice's Active Directory; the password goes no further. The program reads and saves everything through the OpenPMS API on the practice's own Linux server, over TLS 1.3 with a certificate on both sides. Only the API reaches the MariaDB databases and the file share with images, X-rays and documents. Every night both databases and the files are backed up. A web app with its own web server is in beta. It asks the same API. Outside: clearinghouse, texts, faxes, e-mail and other services, each off until the practice turns it on with its own account. Releases are downloaded from GitHub, with a proof that GitHub built them. Nothing goes to the makers of Open PMS.">
</picture>

Each computer reads and saves everything through one server in the practice. No computer has the address of the database, or a password for it, and without the internet the practice goes on; what needs somebody outside waits. [What each part does, and what a practice does to run it](docs/how-it-runs.md).

## The web app, in beta

The same work in a browser, on any computer or tablet of the practice, beside the Windows program and on the same data. **It is in beta: you can try it now, at your own risk.** The [setup guide](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web/blob/main/packaging/INSTALL.md) says how. These are its real pages, with invented patients:

| | |
|---|---|
| ![The web app's schedule of one day: six operatories with their visits, the waiting room, the pinboard, and the day in figures](site/screenshots/web-schedule.png) | ![The web app's page of an invented patient: the next visit, the balance, insurance, recent activity and things to do](site/screenshots/web-patient.png) |
| ![The web app's chart of an invented patient: the tooth chart, entering treatment, and the progress notes](site/screenshots/web-chart.png) | ![The web app's account of an invented family: the balances with their aging, and the entries of one patient](site/screenshots/web-account.png) |

Its source is open: [OpenPMS-Dental-Web](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web).

## The four repositories

| | |
|---|---|
| [OpenPMS-Dental](https://github.com/Marysville-Dental-Center/OpenPMS-Dental) | The program for Windows, and the database's tables. You are here |
| [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) | The practice's server: the one way to the database |
| [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) | The specification that both follow, and anybody can build on |
| [OpenPMS-Dental-Web](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web) | The web app. In beta. You can try it now, at your own risk |

## For developers

On Windows 11, with the [Build Tools and the offline package folder](docs/develop/building.md#prerequisites) in place. The solution filter holds the program, its libraries and tools, and every test project under `tests/`; the tests need MariaDB 10.11 on `127.0.0.1:3306`.

```powershell
git clone --recurse-submodules https://github.com/Marysville-Dental-Center/OpenPMS-Dental.git
. .\tools\Initialize-BuildEnvironment.ps1; Initialize-BuildEnvironment -RepoRoot (Get-Location).Path; & "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\MSBuild.exe" OpenDental.Local.slnf -restore -p:RestoreLockedMode=true -p:Configuration=Debug -p:Platform=x64 -m -nodeReuse:false
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput
```

The second and third run in the repository's folder. More: [building](docs/develop/building.md), [testing](docs/develop/testing.md), [repository layout](docs/develop/repository-layout.md), [how we work](docs/how-we-work.md).

## Documents

- [Set up a new practice](docs/how-to/set-up-a-new-database.md), from the server to the first sign-in, and [installing in an office](docs/admin/installing.md), the reference.
- [How-to guides](docs/how-to/README.md) for staff and administrators.
- [Roadmap and where it stands](docs/roadmap.md), and [what `main` has after the release](docs/release-notes/next.md).
- [Privacy statement](docs/privacy.md) and [how to report a security problem](SECURITY.md).
- [All documents](docs/README.md), by who reads them.

## License

What this project adds or changes is under the **GNU AGPL v3 or later**. Open Dental's own code keeps the license its files give, "either version 2 of the License, or (at your option) any later version" (**GNU GPL v2 or later**, [LICENSE-GPL-2.0.txt](LICENSE-GPL-2.0.txt)). What that means for the program as a whole, and for whoever offers it over a network: [licenses](docs/licensing.md). Third-party components: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
