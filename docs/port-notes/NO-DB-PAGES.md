# NO-DB-PAGES: the connection settings tool, setup and Service Manager without a database

Design: [the connection settings of a computer without a database](../specs/connection-settings-without-database.md). In version 1.0, the first that works only through the OpenPMS API: with it a computer can no longer be set up for a database.

## Built

- **The tool** (`OpenPmsDentalDbSettings`): the window has the API's address, the office CA and this computer's certificate. `DbSettingsRequest.IsDatabaseRemoved`, set for every save of the window and of the switches, writes the file without server, database, user, password and connection string; `DbSettingsRunner.HasDatabase` says
  whether it still has them. `DbSettingsApi.Check` is `/check`, `ApplyAll` the silent run of certificates and address. The switches of the database are refused in `Program`, with what takes their place (`GetDatabaseSwitchProblem`).
- **Setup** (`installer/OpenPmsDental.iss`): two pages, for the address and for the certificates, on an upgrade only for what the settings lack. `AskApiAddress` is gone: its two effects are always on. `/DBSERVER=`, `/DBNAME=` and `/DBUSER=` are ignored and named in the log.
- **Service Manager:** the window that wrote the database connection of four services of Open Dental is gone, with its place before Install. Everything else stays.
- `tools/Test-Installer.ps1` and the clean-install scripts expect the new behaviour.

## Kept on purpose

`DbSettingsRunner` can still save, check and test a database connection (`IsDatabaseRemoved` false). Nothing in the tool reaches it. The tests of the certificates' import use it to stop using a certificate; it goes when the program's direct way into the database goes.

## To do when it goes in

1. Compile the setup with Inno Setup and run `tools/Test-Installer.ps1`. Neither was done here.
2. The pictures of the tool's window at 100% and 150% (`FitGallery`, `FormDbSettings` with its states), for approval; `howto-db-settings.png` and `howto-openpms-api-connection-settings.png` anew.
3. The project baseline (`tools/project-baseline`) recorded anew: three files of Service Manager are gone.
4. The guides: [set up the OpenPMS API](../how-to/set-up-the-openpms-api.md), [a new database](../how-to/set-up-a-new-database.md), [installing](../admin/installing.md), [the database connection](../admin/db-connection-security.md), and the release notes.
5. By hand: a new install and an upgrade, with and without a certificate, each interactive and silent; then the way back to the version before.

## Differences

| Before | Now |
|---|---|
| A silent install for a server on the same computer needed nothing more | without values it says in its log that the settings are still to be made, and ends with 0 |
| A silent upgrade whose settings lacked nothing changed nothing | it takes the old database connection out of the file |
| `/apiaddress=` could not go with the certificates in one silent run | it can |

## Tests

`NoDatabaseSettingsTests` (`DbConnectionSecurityTests`), `InstallerTests` and `LaunchCheckScriptTests` (`ReleaseFlowTests`). Not run and not compiled when this was written.
