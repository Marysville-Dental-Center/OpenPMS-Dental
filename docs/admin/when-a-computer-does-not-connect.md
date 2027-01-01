# When a computer doesn't connect

For whoever looks after the computers. Open PMS works through the practice's OpenPMS API server, and a computer needs three things for it: the server's **address**, a **client certificate** by which the server knows the computer, and the **office CA**, by which the computer knows the server. It needs no database. This page says what the program says when one is missing, and the one line that puts it right.

## First

1. Does it say the same on the **other computers**? Then it is the server, not this computer: [when the server is away](../how-to/when-the-server-is-away.md).
2. Open `OpenPmsDentalDbSettings.exe` in the program folder as an administrator and click **Test API**. It says what is wrong in words, also when the program itself only says that the server isn't available ([the window](../how-to/set-up-the-openpms-api.md#later-or-to-test-it)).

**Have the server make the folder for the workstations again,** and run its `connect.cmd` as an administrator: that puts the address, the certificate and the office CA right in one go, where the server has its own package ([how](../how-to/set-up-the-openpms-api.md#with-the-folder-that-the-server-makes)).

Without a window, in a command prompt that was started **as an administrator**, in the program folder:

```bat
start "" /wait OpenPmsDentalDbSettings.exe /check /log=C:\Temp\check.log
echo %ERRORLEVEL%
type C:\Temp\check.log
```

0: the address, the certificate and the office CA are all there. 5: the log names each one that is missing. This looks only at the computer; **Test API** also asks the server.

## What connect.cmd says

It says each result in a sentence; the exit code is for scripts. It can be run again at any time.

| It says | Exit code | What to do |
|---|---|---|
| **CONNECTED** | 0 | nothing. Take the folder away again |
| **This needs an administrator** | 1 | right-click `connect.cmd`, **Run as administrator** |
| **The folder is not complete,** or a file in it is too large or not what it should be | 2 | have the server make the folder again |
| **Open PMS is not installed on this computer,** or **The setup did not finish** | 3 | put one setup, `OpenPmsDental-<version>-Setup.exe`, into the folder; or run the setup by hand to see why |
| a version is installed that **cannot be connected** this way | 4 | update Open PMS first |
| **NOT CONNECTED,** with the server's answer | 5 | the sentence below it says what: the server is off, the address is wrong, a certificate was refused ([below](#what-the-program-says-and-the-line-that-cures-it)) |
| **NOT READY** | 6 | the line below it is the program's own ([below](#what-the-program-says-and-the-line-that-cures-it)). **For everybody:** ordinary users can't read the certificate's key; the line says why |
| **this computer is connected with another server** | 7 | nothing was changed. Only if it is to change over: `connect.cmd /other` |
| **Open PMS needs Microsoft Visual C++ 2015-2022 Redistributable (x64), version 14.44 or later** | 8 | no internet, or Microsoft's installer failed: download [its file](https://aka.ms/vs/17/release/vc_redist.x64.exe) on another computer, put it into the folder and run `connect.cmd` again |
| **This could not be finished** | 9 | read the reason, and run it again |

## What the program says, and the line that cures it

The words in brackets are where the setting stands in `FreeDentalConfig.xml`. Write your server's name and port for `pms.example.com:8090`, and close Open PMS before; it reads the settings when it starts.

| It says | What is missing | The line |
|---|---|---|
| **This computer has no address of the OpenPMS API,** or **No OpenPMS API address is set on this computer** | the address | `OpenPmsDentalDbSettings.exe /silent /apiaddress=pms.example.com:8090` |
| **This computer has no client certificate (ClientCertThumbprint)** | the certificate was never set up here | from a file: `OpenPmsDentalDbSettings.exe /silent /pfx=<file>.pfx /secretsfile=<file>`<br>one that is in the computer's store already: `OpenPmsDentalDbSettings.exe /silent /thumbprint=<thumbprint>` |
| **The client certificate ... is not in this computer's certificate store (Local Computer, Personal) with its private key** | the setting names a certificate that somebody deleted, or that was imported without its key or for one user only | import the `.pfx` again, with the line above |
| **This computer has no office CA: no CA file is set (SslCa), and Group Policy has put no root certificate in its Trusted Root Certification Authorities** | the office CA | in a domain whose Group Policy gives it: run `gpupdate /force`, and nothing else<br>with a file: `OpenPmsDentalDbSettings.exe /silent /ca=<file>.pem` |
| **The office CA certificate file ... does not exist** | the file that the setting names is gone | the line with `/ca=<file>.pem`, or `/ca=grouppolicy` |
| **The OpenPMS API has not registered this computer's certificate** | the computer is right, and the server doesn't know its certificate | nothing here. The server's administrator registers the certificate's **SHA-256 fingerprint**, which the tool shows under **This computer's certificate** |
| **The OpenPMS API server's certificate was refused:** ... | the computer doesn't trust what answered. The words after it say why: another office CA, another name than the one you typed, expired | the address as the server's certificate has it, or the right office CA. When it speaks of **this computer's clock**, set the clock right |
| **... does not offer TLS 1.3** | Windows is older than Windows 11 or Windows Server 2022, or something between the computer and the server is | no setting helps: this computer needs a newer Windows |
| **The name ... of the OpenPMS API is not found on the network** | the address is mistyped, or the network's name server doesn't know it | `/apiaddress=` with the right name; or the network's administrator |
| **The OpenPMS API at ... is not answering,** or **The OpenPMS API is not available right now** | the server is off, a firewall is between, or the address has no port or a wrong one (without a port it is 443; the server's package uses 8090) | nothing here, when other computers say the same |

- **The password of a `.pfx`** never goes on the command line. It stands alone in a text file, `PfxPassword=...`, which `/secretsfile=` names. Delete the file right after.
- **The certificate and the office CA belong together:** when both are missing, give both in one line (`/pfx=` with `/secretsfile=`, and `/ca=`). The address can be set by itself.
- **With `/test`** in the line the address is saved only when the server answers there (exit code 4: it didn't, and nothing was changed).
- **`/log=<file>`** in any of these lines writes the answer into a file. The [exit codes](db-connection-security.md#6-the-workstations).

The program offers **Retry** beside such a message. After a change of the settings close it and start it again.

## Nothing is asked, or too much

- **The log-on window comes although you are signed in to Windows.** The program signs you in by itself only when your Windows account is active in the practice's domain and [linked to a user](../how-to/link-users-to-windows-accounts.md). From version 1.0.1 on the log says in one line why it didn't ("RD-9: the start signs nobody in without asking: ...").
- **The message is about your name, your password or your account,** not about the server: [when signing in doesn't work](../how-to/sign-in.md#when-it-doesnt-work).

## Where the program writes things down

Both are plain text files on the computer. Nothing sends them anywhere, but for the copies of crash reports in a folder that the practice names itself.

| | Folder | What is in it |
|---|---|---|
| **The log of the connection to the server** | `C:\ProgramData\OpenPMS-Dental\Logger\OpenPmsApi`, for everybody on this computer. Where the program may not write there: `%LOCALAPPDATA%\OpenPMS-Dental\Logger\OpenPmsApi` of the person | One line with the time for each thing that went wrong with the server, and for the start: the name of the operation, the server's status and code, and the **request ID**. No patient's name, no password. Old files are deleted by themselves |
| **Crash reports** | `%LOCALAPPDATA%\OpenPMS-Dental\CrashReports` **of the person who was working,** not of the administrator who looks later | One file for each error that the program didn't expect, `crash-<date>-<time>-...txt`, the newest 50. The version, Windows, the computer's and the Windows user's name, which windows were open, the last things that were done, and where in the program it happened. No patient's name and no password; a patient's **number** can be in it |

- **The request ID** is what the server's administrator needs: the server's own log has a line with the same ID.
- **The crash reports of all computers in one folder:** [name one in Data Paths](../how-to/collect-crash-reports.md), and each computer puts a copy there, without what could name a patient.
- **For somebody else's crash report** open `C:\Users\<name>\AppData\Local\OpenPMS-Dental\CrashReports`, as an administrator.
- **Before you give a file to anybody outside the practice,** read it. It names your computer and the Windows user, and the text of an error is written by many hands.
- The connection settings tool, the setup and the updater have logs of their own: `/log=` and `/LOG=` name the first two; the updater writes `C:\ProgramData\OpenPMS-Dental\Logger\Updater\updater.log`.

More: [set up the OpenPMS API](../how-to/set-up-the-openpms-api.md), [installing](installing.md), [the certificates](db-connection-security.md).
