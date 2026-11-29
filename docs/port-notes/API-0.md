# Port note: API-0 (the OpenPMS API connection, no area routed)

Why: package API-0 of [the program's API mode](../specs/openpms-api-mode.md) (section 8), the plumbing every later API package needs, on
the owner's answers of 2026-11-29 (section 9). Design: sections 3.2 to 3.5, 3.9 and 3.11; reviewed once by a read-only reviewer (26
findings, applied before the code; the list is at the end of section 9).

## What it does

- **Generated types at a pinned commit.** The specification has no tagged release yet: `tools/api-client/spec-pin.txt` pins commit
  `48f76936caa949ee5c3ddcdc576346e1a1c28498` (version `1.0.0-draft`) and its bundle's SHA-256. `tools/api-client/generate_api_client.py`
  (Python with PyYAML) fetches that bundle by commit, refuses it unless the hash matches, and writes
  `OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs` for the operations of `tools/api-client/operations.txt` (`getHealth`,
  `getCapabilities`, `createAuthSession`, `refreshAuthSession`, `signOutAuthSession`, `revokeAuthSession`) and the `Problem` schema: plain C#
  8 classes for `System.Text.Json`, enums as strings, and the operation table (token, `Idempotency-Key`, `If-Match`, `x-since`,
  `x-permission`). The specification itself is not committed. The generated file is GPL-3.0-only, as the specification is (NOTICE).
  Regenerate with `python -I tools/api-client/generate_api_client.py`; `--check` compares.
- **The transport** (`ApiTransport`): synchronous `HttpClient.Send` over HTTP/1.1, TLS 1.3, the database's client certificate, the server
  certificate checked against the office CA alone and the host name (`ApiServerCertificateValidator`), no proxy, redirects, cookies or
  decompression; a bearer token, an `Idempotency-Key` per `POST` kept for its one retry, `If-Match` where the table requires it (refused
  before sending without one), answers of at most 16 MB; problem details to `ApiException` (`ApiUnavailableException`,
  `ApiPreconditionFailedException`, `ApiForbiddenException`, `ApiConfigurationException`) with the request ID. The log has the
  operationId, status, code and request ID only.
- **Sessions** (`ApiSession`): `Method: Client` with the user's `UserNum`, no password; tokens in memory; refresh lazy and single (one
  lock), counted on the workstation's clock; a `401` refreshed once, then "The OpenPMS API session has ended. Log off and sign in again.";
  sign-out at log off and exit (3 seconds, never retried); Test ends its session with `revokeAuthSession`.
- **Routing:** `ApiArea` has no value and `ApiRouting.IsRouted` is false for every area; `ApiRouting.IsServed` checks capabilities.
- **Settings:** the address in `FreeDentalConfig.xml` (`OpenPmsApi/Address`, `ApiConnectionConfig` in DataConnectionBase), read without
  DTDs. The connection settings tool saves it (`/silent /apiaddress=<host[:port]>`, `/silent /apioff`; nothing else with them, no `/log`),
  through its own save path that keeps the rest of the file. The program's own rewrite of the file (Debug's Choose Database, the Middle Tier
  client) keeps the element. `ApiConnection` (the one static of the design) reads the address on first use and ends the session at log off
  and exit (`FormOpenDental`).
- **Setup > OpenPMS API** (`FrmOpenPmsApiSetup`, Security Admin): the address, the certificate's SHA-256, the areas (none), **Test**
  (`ApiSetupTester`, on a background thread) and **Save** (`ApiAddressSaver`: the tool by its full path, `runas`, on a background thread; a
  Debug build writes the file itself). How-to: [set up the OpenPMS API](../how-to/set-up-the-openpms-api.md).

## Tests

- `tests/OpenPmsApiTests` (new, `[assembly: DoNotParallelize]`): a fake API on Kestrel (127.0.0.1, TLS 1.3, client certificates required)
  with a test CA, server and client certificates made at run time (`TestPki`, through PFX): health and its `503`; capabilities and
  `IsServed`; the session request (no password, no credential in any request, only the configured host); lazy refresh with rotation and a
  skewed clock; four threads refreshing once; `401` refreshed once; an ended session; sign-out (refreshing an expired token first), revoke,
  sign-out with the API gone; problem details, `403` from `x-permission`, `client_not_trusted_for_users`, not JSON; `ETag`, `If-Match`,
  `412`, a `PUT` without `If-Match` refused unsent; an answer lost on the wire retried with the same `Idempotency-Key` and replayed; the
  server gone; server certificates of another CA, expired, for another host, and the office CA deciding; no token, body or path in the log;
  Setup's Test; the address rules, the config element (kept file, no DTD); the pin and the operation list; `ETags` bounded; the address
  saver; the Setup window's layout audit in three states. The gallery and the how-to picture are opt-in.
- `tests/DbConnectionSecurityTests/ApiAddressSwitchTests.cs`: `/apiaddress` and `/apioff` and their combinations; the save keeps a
  `ConnectionString` element that a database save would remove.

## The gallery

Drawn on 2026-11-29 on a connected desktop, at 100% and 150%, three states (no address; tested and working; tested and refused,
with no certificate found), `openpms-api-setup-<state>-<100|150>.png`, kept outside the repository for the owner's review. The window is new,
so there is no "before". The audit of the first drawing found a band of empty space above Save and Close (the window 20 px shorter
now) and the address hint in the body colour (now the secondary text colour); the second drawing has neither. The how-to picture
`docs/screenshots/howto-openpms-api-setup.png` is the working state at 100%. The layout audit
(`LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut`) runs everywhere, a drawing needs a connected desktop:

```powershell
$env:OPMS_API0_GALLERY = "$env:TEMP\api0-gallery"           # openpms-api-setup-<state>-100.png and -150.png
$env:OPMS_UI_DOC_SCREENSHOTS = "docs\screenshots"            # howto-openpms-api-setup.png
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~ApiSetupWindowGallery"
```

No approval was added to `tests/WindowChecksTests/UiApproved/approved.tsv`: the owner reviews the gallery first.

## Not done here

- No area is routed and nothing opens a session at sign-in; the first area's package adds its `ApiArea`, preference, adapters and the
  sign-in check (section 3.1).
- Owner questions 6 to 9 (section 9), answered on 2026-11-29: the specification stays GPL-3.0-only; the certificate proves the program
  and Active Directory proves the person; the tool keeps the API address; TLS 1.3 only. Questions for the API's session: a practice identity in capabilities, distinct `401` codes, no log-off entry for a `Client` sign-out, service tokens.
