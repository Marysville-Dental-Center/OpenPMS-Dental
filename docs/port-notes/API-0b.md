# Port note: API-0b (the OpenPMS API's address configured like the database connection)

Why: the owner, 2026-11-29: "Setup > OpenPMS API: why not configure API endpoint the same way db is configured." Package API-0b of
[the program's API mode](../specs/openpms-api-mode.md) (section 8); design: section 3.9, rewritten for it. It follows [API-0](API-0.md).

## What moved where

- **The setup package** (`installer/OpenPmsDental.iss`): the connection page has a fourth field, **OpenPMS API address (optional)**, and
  a silent install takes `/APIADDRESS=<host[:port]>` (the page's default, so an upgrade, which skips the page, takes the switch alone).
  The page refuses an address with `CheckApiAddress`, which mirrors `ApiConnectionConfig.GetAddressProblem`'s rules and words (a test
  compares the two message sets); the tool checks it again. When setup opens the tool's window, the address goes to it (`/apiaddress=`,
  shown in its OpenPMS API section and saved by its Save); otherwise (a silent install, a database on this computer without the window, an
  upgrade without security switches) setup runs `/silent /apiaddress=` on its own after the connection step, and a failure is reported like
  the connection step's (exit code 10 when silent). None given: nothing is run and the computer's address is kept.
- **The connection settings tool** (`OpenPmsDentalDbSettings`): an **OpenPMS API** group in its window between the client credential and
  the note: the address with **Test API**, a hint, and this computer's client certificate by its SHA-256 fingerprint in a read-only box
  (so it can be copied; the `.pfx` waiting to be imported once its password is checked; "None" in password mode). Test API runs on a
  background thread and shows its result in the status line and a message. Save checks the address first (nothing is saved when it is
  wrong), saves the database settings, then the address when it changed (`DbSettingsRunner.ApplyApiAddress`: only that element, the
  atomic replace, the file's rights). The logic is in `DbSettingsApi` (no window). `/apiaddress=` and `/apioff` now go with `/log` when
  silent (the program no longer starts the tool elevated), and without `/silent` they fill the window.
- **Test without a user** (`DataConnectionBase/ApiConnectionTest.cs`): the address rules, this computer's certificate and office CA, a
  client of its own (TLS 1.3, both certificates) and `GET /health` only, never a session: a `503` names the parts that are down; a `401`
  or `403` with `client_not_trusted_for_users` says to register the fingerprint; a server that ends the connection after its own
  certificate was accepted did not accept this computer's; the server's certificate refused with the reason; the name not found; not
  answering; the answer bounded (64 KB) and its texts without control characters, cut to a length.
- **Moved to DataConnectionBase, not copied** (the tool references only CodeBase and DataConnectionBase): `ApiTls` (the client
  certificate by thumbprint and its SHA-256, the office CA file, the `SocketsHttpHandler` of 3.3, the texts of a failed connection, the
  cleaning of the server's texts and codes) and `ApiServerCertificateCheck` (the server certificate check of 3.4, now also counting the
  handshakes so a failure before the server's certificate says TLS 1.3 is missing). API-0's `ApiClientCertificate`,
  `ApiServerCertificateValidator`, `ApiHttp`, `ApiAddress` and `ApiTransport` keep their signatures and call them, turning their problems
  into `ApiConfigurationException`. C# 7.3 there, as the rest of the project.
- **Removed from the program:** Setup > OpenPMS API (`FrmOpenPmsApiSetup`, its menu item, its gallery and layout test), and with it
  `ApiSetupTester`, `ApiSetupTestResult`, `ApiAddressSaver` and `ApiCertificateInfo`, which only it used; the how-to picture
  `howto-openpms-api-setup.png`. The messages that named the window now name the connection settings tool.
- **Help > About** (`FormAbout`): when the API is configured and this sign-in's session is open, an **OpenPMS API** box under the
  connection box with the implementation and its version, the specification's version, the practice's time zone and the areas of this
  build the server serves ("none yet"); the window grows by it. `ApiConnection` reads `GET /capabilities` once when the session opens and
  forgets it when the session ends; `ApiAboutSummary` makes the lines (bounded, without control characters) and sends nothing. No area is
  routed, so nothing opens a session at sign-in yet and About shows nothing in this version.

## Tests

- `tests/OpenPmsApiTests/ConnectionTestTests.cs` (new): the tool's Test against the fake API: healthy (only `GET /health`, no
  `Authorization`, the client certificate presented); `503` naming `database (Down)`; the server's certificate from another CA, expired,
  for another host, and the office CA deciding (nothing sent); this computer's certificate refused by the server; `403`
  `client_not_trusted_for_users` and another code; not answering; the address, certificate and CA checked before anything is sent. The fake
  API has two new switches for it (`IsClientCertificateRefused`, `HealthRefuseCode`).
- `tests/OpenPmsApiTests/ApiSettingsTests.cs`: About's summary (nothing without a session; the server's texts cleaned and bounded) and the
  fingerprint (SHA-256, groups of eight, the reason without a certificate); the address saver's test went with it.
- `tests/DbConnectionSecurityTests/DbSettingsApiTests.cs` (new) and `ApiAddressSwitchTests.cs`: the address the window opens with
  (switches, then the file), the certificate text, the check and whether it changed, Save only when changed, a database save keeping the
  address; `/apiaddress=` with `/log`, in the window beside the database switches, and the combinations still refused.
- `tests/ReleaseFlowTests/InstallerTests.cs`: the page field and `/APIADDRESS=`, where setup passes the address, and the page's words equal
  the tool's.

## The gallery

Drawn on 2026-11-29 on the connected desktop with FitGallery (`OPMS_UI_FIT_GALLERY_WINDOWS`, the program's font), at 100% and 150%,
kept outside the repository for the owner's review: before (`FormDbSettings`, `FormAbout` as they were) and after (`FormDbSettings` empty,
and its states `api-none`, `api-ok`, `api-refused`, `api-degraded`; `FormAbout` and `FormAbout#api`; the states are in
`tests/UiRefreshTests/ApiSectionGallery.cs`). The audit of the first drawing found the address in a label column of its own, left
of the window's field column, and a hint that nearly filled the group's width; the second drawing has the address under Server, Database
and User, its label right-aligned in the window's label column, and a shorter hint. About is unchanged without a session (the same
picture as before); with one, its new box sits under the connection box and the window is as much taller. In the harness's 150% pictures
the tool's single-line boxes keep their 100% height and font (the before pictures show the same: the harness does not run the tool's own
per-monitor scaling). The how-to picture
`docs/screenshots/howto-openpms-api-connection-settings.png` is `FormDbSettings-api-ok` at 100%. No approval was added to
`tests/WindowChecksTests/UiApproved/approved.tsv`: the owner reviews the gallery first.

## Not done here

- No area is routed and nothing opens a session at sign-in, so About's box stays empty until the first area's package opens the session
  right after sign-in (section 3.5).
- The setup package was not compiled here (no release builds unless the owner asks); its test reads the script.
