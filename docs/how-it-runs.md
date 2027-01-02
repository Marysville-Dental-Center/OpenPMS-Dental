# How Open PMS runs in a practice

The program on each computer reads and saves everything through one server in the practice, the **OpenPMS API**. The database and the images are there too.

<picture>
  <source media="(max-width: 600px)" srcset="screenshots/architecture-phone.svg">
  <img src="screenshots/architecture.svg" alt="In the practice: Windows 11 computers run Open PMS - Dental. People sign in with their Windows account at the practice's Active Directory; the password goes no further. The program reads and saves everything through the OpenPMS API on the practice's own Linux server, over TLS 1.3 with a certificate on both sides. Only the API reaches the MariaDB databases and the files with images and documents. Every night both databases and the files are backed up. Shared folders of a Windows server are used by the computers and the API where a practice wants them: recordings to transcribe, files to import, exports. A web app with its own web server is built, and being tested now; it isn't released yet. It asks the same API. Outside: clearinghouse, texts, faxes, e-mail and other services, each off until the practice turns it on with its own account. Releases are downloaded from GitHub, with a proof that GitHub built them. Nothing goes to the makers of Open PMS.">
</picture>

- **At each computer: Open PMS on Windows 11.** Everybody signs in with their own Windows account, which the computer checks with the practice's Windows domain (Active Directory). The server gets no password. No computer has the address of the database, or a password for it.
- **In between: an encrypted connection,** TLS 1.3. The server shows a certificate of the practice's own authority, and so does each computer. A computer without one gets no answer.
- **In the practice: one Linux server.** It checks for every request whether this person may do it. It does the work that comes by the clock: statements, recalls, billing charges, e-mail. No workstation has to be on for that.
- **Shared folders, if the practice wants them.** Images and documents come through the server. A computer opens a folder itself only for what the practice sets up that way: dictations that wait to be written out, files to import, letters made with Word, copies of crash reports.
- **Outside: only what the practice turns on,** such as payers, e-mail, texts or card payments. Nothing from the internet has to reach the server. Without the internet the practice goes on: what needs somebody outside waits. [When the server itself is away](how-to/when-the-server-is-away.md).

**What a practice does to run it:**

| | |
|---|---|
| Install the server | One package for Ubuntu 26.04 or Debian 13, which brings MariaDB along, and one command, `openpms-api-setup new`. It asks for the practice's name, address and network, and makes an empty practice |
| Connect the computers | One folder that the server writes. Its `connect.cmd` installs the program and connects the computer |
| Backups | Every night by itself: the database, the images and the settings. The program shows when the last good one was. Somebody takes a copy out of the building |
| Updates | The server checks that the new package was built by this project, makes a backup, and changes over; if the new version doesn't start, the one before comes back. The computers then take the program from the practice's own update server; where the practice signs it with a key of its own, no administrator has to go to each one |

The steps: [Set up a new practice](how-to/set-up-a-new-database.md). About the server: [its README](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) and [its installation guide](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service/blob/main/packaging/INSTALL.md).

## The four repositories

| Repository | What it is | For whom |
|---|---|---|
| [OpenPMS-Dental](https://github.com/Marysville-Dental-Center/OpenPMS-Dental) | The program for Windows that staff work with. It also has the steps that build the database's tables | Practices, to download it; developers in C# |
| [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service) | The server in the practice. It alone reaches the database, checks every request and does the scheduled work | Whoever looks after the practice's server; developers in Rust |
| [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) | The specification: every operation, field and rule of the API, as OpenAPI 3.1. No program, only the description | Whoever wants to connect a program of their own |
| [OpenPMS-Dental-Web](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-Web) | The web app: the same work in a browser. Built, and being tested now. Not released yet: a practice can't use it yet (January 1, 2027) | Whoever wants to follow or help |

The specification says what can be asked. The server answers it, from the practice's database. The Windows program, and later the web app, ask it, and so can a program of your own.
