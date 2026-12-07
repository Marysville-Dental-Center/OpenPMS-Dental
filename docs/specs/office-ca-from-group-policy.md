# The office CA from Group Policy (CA-GPO)

Status (2026-12-06): built, package CA-GPO ([port note](../port-notes/CA-GPO.md)); the settings window's gallery G-CA-GPO approved by the owner (2026-12-06). Owner decision: [owner-questions.md](../decisions/owner-questions.md), "The office CA from
Group Policy by default (2026-12-06)".

## Why

Today every computer needs the office CA certificate file before the program connects to a database server over the network or to the
OpenPMS API: the installer's second page or the settings tool's `/ca=` copies it to `<program folder>\ConnectionSettings\office-ca.pem`,
and `SslCa` in `FreeDentalConfig.xml` points there ([db-connection-security.md](db-connection-security.md), sections 2.2 and 4.4). An
office with a Windows domain can already put its CA on every computer with one Group Policy object (Computer Configuration > Windows
Settings > Security Settings > Public Key Policies > Trusted Root Certification Authorities). The owner asked that the program use that by
default, with the file as an option, so a computer of such an office needs no CA step at all.

## The change

### 1. Where the office CA comes from

- **A CA file is set** (`SslCa`, as today): that file, and only it. Nothing changes for a computer set up with a file, and a computer
  outside the domain keeps working as it does.
- **No CA file is set:** the root certificates that Group Policy put in this computer's Trusted Root Certification Authorities. Windows
  keeps them in the Group Policy store of the computer's root store (from the registry key
  `HKLM\SOFTWARE\Policies\Microsoft\SystemCertificates\Root`), apart from the roots Windows ships and those added by hand. The program
  opens that store alone (`CertOpenStore` with `CERT_SYSTEM_STORE_LOCAL_MACHINE_GROUP_POLICY`, read-only), never the merged root store.
- **Neither:** the connection is refused before it is made, as a missing file is today, saying: "This computer has no office CA: no CA
  file is set (SslCa), and Group Policy has put no root certificate in its Trusted Root Certification Authorities."

Only the Group Policy roots, never every root Windows trusts. A public CA (one of the hundreds Windows ships) must never be able to vouch
for the database server or the API, as it never could with the file. A Group Policy root is set by the domain's administrators, who
already control every computer of the domain, so trusting it is no wider than trusting the file an administrator copied in.

Everything else of the check stays: the chain is built with these certificates as its only trusted roots (`OfficeCaServerVerifier`'s
exclusive root store, `ApiServerCertificateCheck`'s custom trust), its root must be one of them byte for byte, the server's certificate
must be for server authentication and name the host, and a revocation status that cannot be found is not a refusal.

The Group Policy roots are read each time a check needs them: each database connection's server check, each OpenPMS API client the
program creates, each settings tool and connection test run. A root that Group Policy adds, renews or removes counts from the next
connection, with no restart and no setting to change.

### 2. The database connection rule

- `DbConnectionSecurity.GetMissing`: a string for a server over the network without `SslCa` lacks "the office CA" only when Group Policy
  has no root either (the message above). With `SslCa`, as today: the file must exist and be this computer's office CA.
- `DbConnectionSecurity.GetDriverConnectionString`: a string over the network with `SslMode=VerifyFull` and no `SslCa` goes to the driver
  as `SslMode=Required` with `OfficeCaServerVerifier` on the Group Policy roots, exactly as one with `SslCa` goes with the file. The driver
  never applies its own Windows-trust check (which would trust every Windows root and fail on a server certificate without a revocation
  list). The driver pool's check key names the source: `VerifyFull|grouppolicy`.
- `DataConnection.BuildSimpleConnectionString` is unchanged: without an office CA it writes no `SslCa`, which now means Group Policy.
- Loopback servers and the read-only and reporting servers (with their own CA preference) are unchanged.

### 3. The OpenPMS API

`ApiTls.LoadOfficeCa` and `ApiCertificates` read the Group Policy roots when `SslCa` is empty, with the message above when there are none.
`ApiConnectionTest` says which source it used.

### 4. The settings tool and the installer

- The CA file becomes optional for a server over the network when Group Policy has a root.
- **Window:** the line under the CA file says where the CA comes from now:
  - "Now: the file <path>.";
  - "Now: from Group Policy: <subject> (<thumbprint>)."; for more than one root, the first and "and N more";
  - "Now: none. Choose the office CA file, or have Group Policy add it to this computer's trusted roots."
- **Using Group Policy instead of a file:** a new button, **Use Group Policy**, next to Browse. It is enabled when a file is set and
  Group Policy has a root. The save then removes `SslCa` from `FreeDentalConfig.xml`; the tool's copy (`office-ca.pem`) stays, unused,
  and a later file overwrites it. The switch `/ca=grouppolicy` does the same without the window.
- **Save:** with no file and no Group Policy root, it is refused (exit code 5), as a missing CA file is now.
- **Installer:** the second page's CA field becomes optional: "Leave it blank to use the office CA that Group Policy puts on this
  computer." A silent install with no `/DBCA=` passes no `/ca=`. `tools/Test-Installer.ps1`'s case "a server over the network and no
  office CA" stays a refusal on a computer without a Group Policy root.

## Tests

The Group Policy store is read through a function the tests replace (no test writes a policy key or a computer store):

- **The rule:** no `SslCa` passes with a Group Policy root and fails without one, with the new message. With `SslCa`, as before.
- **The driver string:** VerifyFull without `SslCa` over the network gets `Required` and a verifier on the Group Policy roots, and the pool
  key `grouppolicy`.
- **The verifier:** with a synthetic CA as the only Group Policy root, a server certificate it issued passes. One from another synthetic CA
  is refused, even when that CA is in the computer's other roots.
- **The API:** `LoadOfficeCa("")` returns the Group Policy roots, or the message when there are none.
- **The settings tool:** a save with no file passes with a root and fails without one; `/ca=grouppolicy` removes `SslCa`; the window's
  line in its three states.
- **One read of the real Group Policy store:** it opens and closes without error. Its content is not checked, since it depends on the
  computer.
- **The settings window's gallery** at 100% and 150%: a file set, Group Policy, and none.

## Documents to update

[db-connection-security.md](db-connection-security.md) (the spec), [admin/db-connection-security.md](../admin/db-connection-security.md),
[admin/installing.md](../admin/installing.md), [how-to/set-up-the-openpms-api.md](../how-to/set-up-the-openpms-api.md),
[how-to/set-up-a-new-database.md](../how-to/set-up-a-new-database.md), the release notes, and the port note.
