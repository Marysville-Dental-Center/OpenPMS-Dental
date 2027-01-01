<img src="branding/logo-256.png" alt="Open PMS - Dental logo" width="96">

# Open PMS - Dental

**Free, open-source practice management software for dental offices:** scheduling, charting, billing, insurance, imaging and reports, for Windows, working through a server of the practice's own. It started from the [Open Dental](https://www.opendental.com) source code (v24.3.63) and is heavily extended; it has no licence fees, and nothing phones home.

**Version 1.0.4 is the current release** (January 1, 2027): [download](https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases/tag/v1.0.4), [release notes](docs/release-notes/v1.0.4.md). The project site is the website link in this repository's About panel. Licensed under the GNU AGPL v3 or later ([LICENSE](LICENSE)); copyright and attribution are in [NOTICE](NOTICE).

![The Appointments module: a day of appointments in three operatories, the module bar on the left and the main toolbar on top](docs/screenshots/appointments.png)

[What it does, with more pictures](docs/features.md), and [how it differs from Open Dental](docs/differences.md).

## Is it for your practice?

| Your practice | |
|---|---|
| **begins with Open PMS** | Yes, with what stands below. It begins empty: there is no tool that brings the patients of another program over. Start with [Set up a new practice](docs/how-to/set-up-a-new-database.md) |
| **has Open Dental** | Not yet. Open PMS uses Open Dental's database, so yours fits. The tool that moves an existing database to the new server isn't finished yet: please wait for it, and don't try it with your practice's data. [What you can look at meanwhile](docs/how-to/move-from-open-dental.md) |
| **is in Canada, or exchanges HL7 messages** with other programs or a medical lab | No, not with this version |

**It needs** a server of its own in the practice, with Ubuntu Server 26.04 or Debian 13, for [the OpenPMS API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service); it can be a virtual computer. It needs a Windows domain, because everybody signs in with a Windows account of their own; and Windows 11, 64-bit, on every computer. **Somebody has to look after it:** the practice, or its computer company, runs the server, and takes a copy of the nightly backup out of the building.

**Electronic claims** go out through the clearinghouse connections that Open PMS took over from Open Dental, such as EDS and Vyne Dental. You need an account of your own there; ask before you sign up whether they take claims from Open PMS. Then set it up as the guide says. DentalXChange is built in too, but it needs an ID that DentalXChange gives to the programs it works with: ask them first whether your practice can have one. Without it nothing is sent ([which clearinghouses, and how](docs/how-to/send-claims-through-your-own-clearinghouse.md#which-clearinghouses)). Try it with a few claims first. Or print them.

**It doesn't do yet:** send claims from the server, without the program, through a clearinghouse of our own; keep the phone system's calls and voicemails in the CRM (the softphone places and takes calls; texts need an account at the service that the server's README names); calculate the EHR quality measures; show the texts of the procedure codes (CDT), which belong to the American Dental Association: you type in those that you have a license for. The server's own README has its list.

**Releases aren't code-signed yet,** so Windows may warn about them: [how to check a download](docs/code-signing-policy.md).

## How it runs

<picture>
  <source media="(max-width: 600px)" srcset="docs/screenshots/architecture-phone.svg">
  <img src="docs/screenshots/architecture.svg" alt="In the practice: Windows 11 computers run Open PMS - Dental. People sign in with their Windows account at the practice's Active Directory; the password goes no further. The program reads and saves everything through the OpenPMS API on the practice's own Linux server, over TLS 1.3 with a certificate on both sides. Only the API reaches the MariaDB databases and the files with images and documents. Every night both databases and the files are backed up. Shared folders of a Windows server are used by the computers and the API where a practice wants them: recordings to transcribe, files to import, exports. A web app with its own web server is being built; it asks the same API. Outside: clearinghouse, texts, faxes, e-mail and other services, each off until the practice turns it on with its own account. Releases are downloaded from GitHub, with a proof that GitHub built them. Nothing goes to the makers of Open PMS.">
</picture>

Each computer reads and saves everything through one server in the practice. No computer has the address of the database, or a password for it, and without the internet the practice goes on; what needs somebody outside waits. [What each part does, and what a practice does to run it](docs/how-it-runs.md).

## The four repositories

| | |
|---|---|
| [OpenPMS-Dental](https://github.com/Marysville-Dental-Center/OpenPMS-Dental) | The program for Windows, and the database's tables. You are here |
| [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) | The practice's server: the one way to the database |
| [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) | The specification that both follow, and anybody can build on |
| [OpenPMS-Dental-Web](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web) | The web app, being built; not for a practice yet |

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
- [Roadmap and where it stands](docs/roadmap.md), and [what comes next](docs/release-notes/next.md).
- [Privacy statement](docs/privacy.md) and [how to report a security problem](SECURITY.md).
- [All documents](docs/README.md), by who reads them.

## License

What this project adds or changes is under the **GNU AGPL v3 or later**. Open Dental's own code keeps the license its files give, "either version 2 of the License, or (at your option) any later version" (**GNU GPL v2 or later**, [LICENSE-GPL-2.0.txt](LICENSE-GPL-2.0.txt)). What that means for the program as a whole, and for whoever offers it over a network: [licenses](docs/licensing.md). Third-party components: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
