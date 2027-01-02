# PUBLIC-INSTALL: what the program does so that any practice can install it

The program works only through the practice's own OpenPMS API server. The server gets an installer of its own, in its own repository. This is the program's side of it: the setup, three scripts, and one switch.
The first public version that works this way is 1.0.4, for practices that begin with it.
"Version 1.0 or later" below means every version that works through the server, whatever number is the first public one. The scripts and `/check-start` need a program of version 1.0.2 or later.

| | For | File |
|---|---|---|
| 1 | The setup doesn't replace a version that works with the practice's database, unless the practice's server is ready | `installer/OpenPmsDental.iss`, `OpenPmsDentalDbSettings.exe /replaces=` |
| 2 | The first administrator: what the Windows domain says of one account, in a file for the server | `tools/WindowsAccount/Read-WindowsAccount.ps1` |
| 3 | A computer is connected with the server without anybody typing anything | `tools/workstation/connect.cmd`, `tools/workstation/Connect-Workstation.ps1` |
| 4 | Whether the program itself would start here | `OpenPmsDental.exe /check-start` |

## 1. The setup, where an earlier version is installed

**Why.** A version before 1.0 works with the practice's database. This one can't, and once a server has brought the database up to it, the earlier version no longer opens it. Somebody who starts the setup by hand, out of curiosity, would be left with a program that does nothing.

**When it asks.** After the last page, before a component of Microsoft is installed and before any file is changed:

| In the program folder | Then |
|---|---|
| no program | the setup goes on; the address may stay blank, as before |
| version 1.0 or later | the setup goes on and asks nobody. That is a repair, or an update by hand, and the server may be away |
| a version before 1.0, or one that can't be read | the practice's server is asked. The setup goes on only when all of the next table is so |

The version is read from the installed program itself. Windows' list of programs is no help: it names the last version that came by a setup, not the one that came by an update.
An update from the practice's own server doesn't run the setup at all, so it never meets this question.

**Who asks.** The setup unpacks its own files into its temporary folder and runs the new connection settings tool there: `/replaces=<program folder> /level=<database step>`, with what was typed. So the question goes the program's own way to the server, with the same checks of both certificates. It takes about a minute, and only where a program is installed.
The tool changes nothing. Its exit code is 0 or 7, and the text for the person is in its log.

**What the server has to say.** One question, `getProgramStatus`, which a server answers to a computer's certificate alone, also while its database is not yet at this version. Nothing new is needed in the API.

| Asked | Why |
|---|---|
| A server is named: typed, by `/APIADDRESS=`, or in the settings of the installed version | |
| It answers over TLS 1.3, and its certificate comes from the office CA of this computer | not somebody else's server |
| It knows this computer's certificate | an administrator of this practice registered it |
| No update is running or broken off (`UpdateComputerName`, `IsUpdateFailed`) | |
| `SchemaLevel` is at least the last database step of this version (`NeededSchemaLevel` in the setup script; a test compares it with the program's) | the server is updated first |
| `ReleaseVersion`, the release published in the practice's database, is at least the one installed here | a server with a new, empty database has published none. So a practice can't lose sight of its records by setting up a second, empty server beside them |

**What the person reads:** that nothing was changed, which version is here, what is missing, to stay with version 0.5, and where its updates are. In a silent installation the same text is in the log (`/LOG=`), and the exit code is Inno Setup's 7.
When the question itself can't be asked, the setup stops too.

A computer that used a database password has no certificate yet: then the certificate file that is typed on the page counts, and its password is asked for. In a silent installation it comes from `/DBSECRETSFILE=`.

**Not covered**

- A practice before 1.0 that never published a release: its database names none, so it is stopped although its server may be right. It publishes the installed version once (**Help > Update > Publish This Build**), before the server is updated.
- A program folder that somebody chooses beside the installed one (`/DIR=`): nothing is replaced there, and nothing is asked.

## 2. The facts about a Windows account

Nobody can sign in to a new practice's program until one user is linked to a Windows account, and the server has no way to the domain. So `Read-WindowsAccount.ps1` runs on any computer of the domain, as anybody who is signed in there, and writes what the domain says into a small file. The server's `restore-admin` takes it.

- **Format `openpms-windows-account/1`,** defined by the server's guide: `Format`, `ReadAt`, `Path`, `PathName`, `PathGuid`, `AskedFor`, `Account` (`Name`, `DisplayName`, `IsEnabled`, or `null`), and nothing else. It holds no password. The server takes it for one hour.
- It only reads. There is a file only when the domain has answered.
- `-Path` is for a practice that has a login path stored already: the file repeats it letter by letter, also when it was stored without `LDAP://`.

## 3. A computer is connected

The server makes one folder for the workstations. The two files of `tools/workstation` go into it as they are.

| File | |
|---|---|
| `address.txt` | one line, the server's name or name:port, without `https://` |
| `office-ca.pem` | the certificate of the practice's authority |
| `workstation.pfx` | the workstations' certificate with its key |
| `secrets.txt` | one line, `PfxPassword=...`, in UTF-8 |
| `connect.cmd`, `Connect-Workstation.ps1` | from the commit of this repository that the server's package names |
| `OpenPmsDental-<version>-Setup.exe` | may be there: then the program is installed where it is missing, and takes the place of a version before 1.0. One before 1.0 is refused |
| `vc_redist.x64.exe` | may be there, for computers without internet: Microsoft's Visual C++ runtime |

Somebody right-clicks `connect.cmd` and chooses **Run as administrator**:

1. The files are looked at. One missing or not what it should be: nothing is changed.
2. No program here: the setup in the folder installs it, without settings; else the person is told to install it.
   **Microsoft's Visual C++ runtime comes before it,** where it is missing or older than 14.44 (the compiler's own version), and also where the program is there already: from the file in the folder, else from Microsoft. The file is copied to a new folder under Program Files, where only administrators can write; that copy is checked
   (Microsoft's signature, and that it is this installer) and started. When that fails, the script ends with exit code 8 and the reason, and nothing of
   Open PMS is changed. Without the runtime the program starts, and windows that draw with it fail later; a silent setup leaves it out and says so only in its log.
3. **A version before 1.0 here gives way to the setup in the folder.** The setup runs silently with the folder's address and certificates (`/APIADDRESS= /DBCA= /DBPFX= /DBSECRETSFILE=`) and asks the practice's server itself whether it may (section 1). If not, nothing is changed, and the script says why, from the setup's log.
   Without a setup in the folder nothing is changed: that version shows its certificate to the practice's database, and another one would lock the computer out.
   Nothing is changed either for a later version whose settings tool doesn't know the switch of step 4: the script looks for the word in the tool's own file, whatever number the version has.
4. The connection settings tool, `/silent /connect /apiaddress= /ca= /pfx= /secretsfile=`, **asks before it saves**, with the files of the folder: is the server healthy, and does it know this certificate as the program's (`getProgramStatus`)? If not, nothing is changed.
   So an old folder, or the right one while the server is away, doesn't disconnect a computer that works.
5. **The program itself is asked** (section 4). Only when it would start, and says so in a line, does the script say CONNECTED.

**A computer that is connected already** stays with its server when the folder has another authority: it can be another practice's folder. The tool ends with exit code 9 and says with whom the computer is connected. `connect.cmd /other` (`/connectother`) changes it over.
A new certificate or address from the same authority is taken without a question: that is the practice's own renewal.

**When ordinary users may not be able to read the certificate's key,** exit code 8, the script says NOT READY FOR EVERYBODY and why. The check of step 5 runs as an administrator and wouldn't notice.
Any other remark of the tool, for example that it left an earlier key aside, stands under CONNECTED: it changes nothing for the people who work there.

Step 5 is there because the tool and the program are two programs, and each reads the settings for itself.

It says each result in a sentence and never shows a password. It can be run again at any time. `connect.cmd /silent` doesn't wait for a key at its end. The exit codes are at the top of `Connect-Workstation.ps1`.

**Open Dental stays** where it is installed. The script says so, and that nobody should work in it: it is the way back of a practice that has just moved.

**`connect.cmd /look`** changes nothing and needs no administrator. It says what would stand in the way on this computer: Windows, the domain, the runtime, what is installed, X-rays, photos and clock punches that wait on this computer only (of other people's punches an administrator sees more), and whether anything answers at the server's address. It works weeks before, with the two scripts alone in the folder. Exit code 10: something has to be put right first.

**`connect.cmd /back`** puts back the version before 1.0 that was replaced here, and its connection to the practice's old database. It needs the setup of that version in the folder, and no other file. It uninstalls this version, installs that one, puts back its settings file, office CA and certificate, and deletes the copies. Cut off in the middle, it goes on when it is run again. Exit code 11: nothing is kept here.

What it needs is kept since the replacement, in `ConnectionSettings\BeforeTheServer` of the program folder, which only administrators can read: the settings file can hold a password. Setup and the script ask the connection settings tool for it (`/keepold`). It goes after 30 days or with the next release, whichever is first: the updater service has the tool look once a day (`/forgetold`), and the old certificate goes with it. Uninstalling deletes it at once.

**The folder is a master key:** whoever has it can speak to the server as the program does. The script says at its end to take it away and to delete it. A start-up script of the domain may use it only from a share that nobody but the computers' own accounts can read.

## 4. The program checks its own start

`OpenPmsDental.exe /check-start [/log=<file>]`: the program asks what its start asks, in the same way: the address, certificate and office CA that it finds in its own folder, `getProgramStatus`, and then what the log-on window needs (`getSignInScreen`), which can be refused by itself. It shows no window, signs nobody in, fetches no update, and ends.

| Exit code | |
|---|---|
| 0 | it would start, or first fetch the release that the practice has published |
| 1 | a switch it doesn't know |
| 2 | no address of the OpenPMS API |
| 3 | no answer: something in the settings is missing, or the server is away |
| 4 | an update is running |
| 5 | the server's database and this version don't go together |
| 6 | the program itself can't begin on this computer |

The file gets one line, also with 0; so does the log folder `OpenPmsApi`. An exit code 0 without a line is no answer: the script takes it for a failure. A version that doesn't have the switch would open its window, so the script never asks one.

It doesn't tell whether a person can sign in: that depends on who starts the program.

## 5. How the scripts reach a practice

They are published in this repository. They are stored with Windows line ends, which `cmd` needs, and Git converts none (`.gitattributes`), so a file has the same SHA-256 wherever it is checked out. The server's package carries a copy of all three from the commit that it names, so that a practice gets them with the server: it needs the first before any computer has the program, and the other two in the folder that the server makes.

## 6. Tests

`ReplaceCheckTests`: the question, against a stand-in for the server with real certificates. `InstallerTests`: where the setup asks, and the database step. `WindowsAccountFactsTests`, `ConnectWorkstationTests`: the scripts, with a stand-in for the domain and the computer. `ConnectRunTests`: what `/connect` changes, and when it changes nothing.
`StartCheckTests`: the program itself, started with a settings file that names a certificate.

**By hand, before the first public version:** the setup over an earlier version, with and without a server, on the pages and silent; `connect.cmd` on a new computer; the account's script in a real domain.
