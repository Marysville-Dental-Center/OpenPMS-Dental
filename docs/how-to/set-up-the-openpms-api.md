# Set up the OpenPMS API on a computer

Tell a computer where the practice's OpenPMS API server is, give it its certificates, and check that the two can talk. The program reads and saves only through this server. A computer needs no connection to the database.

**The quickest way is the folder that the server makes** ([below](#with-the-folder-that-the-server-makes)): nothing is typed. The rest of this page is for one computer by hand, or for a script.

![The connection settings tool after a successful Test API](../screenshots/howto-openpms-api-connection-settings.png)

> **The program works only with the practice's own OpenPMS API server:** [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service), whose guide is `packaging/INSTALL.md` there. Today it is ready for practices that begin with Open PMS ([set up a new practice](set-up-a-new-database.md)).

## Before you start

- You have the **client certificate** of the workstations (a `.pfx` file and its password) and the **office CA** (a file, or in a Windows domain the one that Group Policy puts on the computer). With the server's package both are in the folder for the workstations: `workstation.pfx`, with its password in `secrets.txt`, and `office-ca.pem`. Without it: [how they are made](../admin/db-connection-security.md#1-the-office-ca).
- That certificate is registered with the server. One registration covers every computer that shares it. The server's package does it when it writes the folder.
- The API server's own certificate is issued by the office CA and names the server as you will type it.
- Windows 11 or Windows Server 2022 or later: the API connection uses TLS 1.3 only.
- You are a Windows administrator on the computer (the setup package and the connection settings tool need one).

## When you install

1. On the page **OpenPMS API**, type the server's name and port in **OpenPMS API address**, for example `pms.example.com:8090` (no `https://`). Give the port: without one it is 443, and the server's package uses 8090.
2. On the page **Certificates**, choose the office CA certificate file, or leave it blank to use the one from Group Policy. Choose this computer's certificate (`.pfx`).
3. The connection settings tool opens and asks for the password of the certificate file. Click **Test API**, then **Save**.

Both pages can stay blank; do it with the tool later. An upgrade asks only for what the computer doesn't have.

**An upgrade by setup takes an old connection to the database out of the computer's settings,** with its password. An update that the program does by itself leaves it there; nothing reads it any more.

Without questions (a script):

```bat
OpenPmsDental-<version>-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /LOG=C:\Temp\setup.log /APIADDRESS=pms.example.com:8090 /PREREQS=download ^
  /DBCA=E:\openpms\office-ca.pem /DBPFX=E:\openpms\workstation.pfx /DBSECRETSFILE=E:\openpms\secrets.txt
```

`E:\openpms` stands for the server's folder on a stick.

| Switch | What |
|---|---|
| `/APIADDRESS=` | the server's name, or name:port |
| `/DBCA=` | the office CA certificate file. Leave it out where Group Policy gives it |
| `/DBPFX=` or `/DBTHUMBPRINT=` | the certificate file to import, or a certificate that is in the computer's store already |
| `/DBSECRETSFILE=` | a file with the line `PfxPassword=...`. Don't leave it on the computer |
| `/PREREQS=download` | Microsoft's Visual C++ runtime is downloaded and installed when it is missing or too old. A silent setup without it leaves it out |
| `/DBSERVER=`, `/DBNAME=`, `/DBUSER=` | ignored; setup's log says so |

Exit code 10 means that the files are installed and something of the settings is missing or failed. Run the tool then.

**Where a version before 1.0 is installed,** the setup stops before it changes anything, unless the practice's server is named, knows this computer and has brought the practice's database to this version. It says what is missing. A script then gets exit code 7, and the log has the reason
([what it asks](../specs/public-install.md#1-the-setup-where-an-earlier-version-is-installed)). Stay with the earlier version until the server is ready.

## With the folder that the server makes

The server's command `openpms-api-setup workstations <folder>` writes it. Put the setup, `OpenPmsDental-<version>-Setup.exe`, into it: then Open PMS is installed too where it is missing. So is Microsoft's Visual C++ runtime where it is missing or too old: it is downloaded from Microsoft. For computers without internet put [its file](https://aka.ms/vs/17/release/vc_redist.x64.exe) into the folder too.

Right-click `connect.cmd` in the folder and choose **Run as administrator** ([what it does](../specs/public-install.md#3-a-computer-is-connected)). **The folder is a master key:** whoever has it can speak to the server as Open PMS does. Keep it on no share, take it away afterwards, and delete it when all computers are connected.
It has to say CONNECTED. If it says that the computer is connected with another server, and it is meant to change over, run `connect.cmd /other`. Carry it on a USB stick or copy it to the computer: an administrator's window doesn't have your drive letters.

## Later, or to test it

1. Run `OpenPmsDentalDbSettings.exe` in the program folder as an administrator.
2. In **OpenPMS API**, type the address.
3. Check **Office CA certificate** and **This computer's certificate**. **Import .pfx** takes a new certificate. The box shows its fingerprint, by which the API's administrator registers it; you can copy it.
4. Click **Test API**. It connects with TLS 1.3 and both certificates and asks the API for its health; nobody needs to be signed in. The
   status line shows that the API answers, or what failed: no certificate set or found, the server's certificate refused and why, the server
   not answering, this computer's certificate not accepted or not registered with the API, or a part the API needs that is down.
5. Click **Save**. It needs all three, and says what is missing. It also takes an old connection to the database out of the settings. Start Open PMS again for it to take effect.

A computer that used a database password before has no certificate yet: the tool says "Now: none. The OpenPMS API needs one."

Without the window (a script): `OpenPmsDentalDbSettings.exe /silent /apiaddress=pms.example.com:8090`, also together with `/ca=`, `/pfx=` or `/thumbprint=`, and `/secretsfile=`. With `/test` the address is saved only when the server answers. `/check` says whether everything is there.

Once a user has signed in and the program has an API session, **Help** > **About** shows what the server serves, read-only.

## Update the server first

Before you update the computers to a new release, update the OpenPMS API server to the version that the release notes name. It applies the release's steps to the database. A computer that is still on an earlier release can't open the database until it
is updated, so it never writes the data in the old way.

While the server does not answer, windows say so and nothing is saved: [when the server is away](when-the-server-is-away.md).

A signed-in user's API session lasts at most 12 hours, and ends sooner when nobody uses the computer for the practice's
log-off-after-inactivity. Then the program says "The connection to the OpenPMS API timed out; it reconnects when you use the program."
and opens a new session for the same user at their next key press or mouse move; nobody needs to restart. A session an administrator
ended stays ended until the user logs off and signs in again.

Reference: [the program's API mode](../specs/openpms-api-mode.md), sections 3.4, 3.9, 3.13 and 3.14.
