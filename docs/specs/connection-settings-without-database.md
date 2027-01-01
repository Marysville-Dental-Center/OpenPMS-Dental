# The connection settings of a computer without a database

For the version that works only through the OpenPMS API. Decided in [api-reads.md, section 9](api-reads.md#9-what-else-needs-the-database): the connection settings are the API's address and the certificate, the tool's database page ends, and the old password leaves the file.
Status: built, in version 1.0 ([port note NO-DB-PAGES](../port-notes/NO-DB-PAGES.md)).

## 1. What a computer has to know

| | Element of `FreeDentalConfig.xml` | From |
|---|---|---|
| Where the practice's OpenPMS API is | `OpenPmsApi`, `Address` | the setup's page, the tool, `/apiaddress=` |
| Which certificate this computer shows there | `DatabaseConnection`, `ClientCertThumbprint` | a `.pfx`, or one that is in the computer's store already |
| Which authority the server's certificate must come from | `DatabaseConnection`, `SslCa`; empty: the root certificates of Group Policy | a file, or Group Policy |

The two certificates keep their old places in the file. The program, the updater and the tool of the version before read them there, so an update changes nothing in the file, and the way back works.
Server, database, user and password are not needed any more. This computer's other settings (zoom, scanner, task list) come from the API after the sign-in.

## 2. The tool

`OpenPmsDentalDbSettings.exe` keeps its name: shortcuts, scripts and guides name it.

| The window has | It no longer has |
|---|---|
| **OpenPMS API:** address, Test API | Server, Database, User |
| **Office CA certificate:** file, or Group Policy | the database password, and the choice between it and the certificate |
| **This computer's certificate:** which one it is, Import .pfx, its fingerprint for the server's administrator | Test connection, the notes on a server on the same computer and on the user root |

- **Save** needs an address, an office CA and a certificate; the message names what is missing. It asks whether to test the API then.
- **Save takes the old database connection out of the file:** server, database, user, the password in each of its three forms, and a connection string. The window says beforehand that the file still has one. A program beside this one that took its connection from this file needs settings of its own before.
- A computer that used a database password has no certificate yet. The window says so: the API needs one.

**Without the window:**

| Switch | Then |
|---|---|
| `/apiaddress=`, `/ca=`, `/pfx=` or `/thumbprint=`, `/secretsfile=` (`PfxPassword`), `/prompt` | as before, now also together in one run |
| `/test` with `/silent` | with the address alone: saved only when the server answers. With a certificate as well: the certificates are saved, then the address, only when the server answers with them |
| `/removedatabase` | new: takes the old database connection out and keeps the rest. Any save of a certificate does the same |
| `/check` | whether the address, the certificate and the office CA are there; nothing is asked over the network |
| `/server=`, `/database=`, `/user=`, `/auth=` | refused (exit code 1), with the switches that take their place. `DbPassword` in the secrets file is ignored |

The exit codes stay.

## 3. Setup

- **A new computer:** one page for the address, one for the two certificates; both can be left blank and done with the tool. `/DBCA=`, `/DBPFX=`, `/DBTHUMBPRINT=`, `/DBSECRETSFILE=` and `/APIADDRESS=` stay, so scripts go on. `/DBSERVER=`, `/DBNAME=` and `/DBUSER=` are ignored, and setup's log says so.
- **An upgrade:** the address page comes where the settings have none, as [update-through-api.md, section 6](update-through-api.md#6-the-release-that-changes-over) says, and the certificate page where they have no certificate. Then setup runs `/check`. All there: it runs `/removedatabase`. Something missing: it opens the tool, or, silent, ends with exit code 10 and leaves the file as it is.
- **The updater changes no settings.** A computer that is updated by it keeps the old connection in its file until somebody runs the setup or the tool. The program doesn't read it. The practice changes the password of the database account when it takes that access away.

## 4. The first start

The program asks for nothing about a connection. Without an address, or with one where nobody answers, it names this tool ([READS-RD9, section 8](../port-notes/READS-RD9.md#8-the-start-without-a-database)).

## 5. The way back

The version before is installed by its own setup, which finds a file without a server: its `/check` refuses it and it opens its tool, where server, database and user are typed again. The certificates are still there.

## 6. Service Manager

It stays: it lists, installs, starts and stops Windows services. The window "Settings" that it opened before installing one of four services of Open Dental, to write their database connection into a file, ends: none of these services belongs to this program, and the OpenPMS API does their work.

## 7. What stays in the code until the program's own way into the database goes

`DbSettingsRunner` can still save, check and test a database connection. No switch and no button reaches it; the tests of the certificates' import use it. It goes with the program's direct way.

## 8. Tests

The old connection leaves the file in all its forms and the certificates stay; a computer with a password only; the refused switches; address and certificate in one run, saved only when the server answers; `/check`; the setup's text; the window at 100% and 150%. By hand: one new install, one upgrade with and one without a certificate, each interactive and silent, and the way back.
