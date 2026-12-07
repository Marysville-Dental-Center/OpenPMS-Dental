# Port note: CA-GPO (the office CA from Group Policy)

Why: every computer needed the office CA certificate file before it connected to a database server over the network or to the OpenPMS
API. In a Windows domain, Group Policy can put the CA on every computer at once. The owner asked that the program use that by default,
with the file as an option (2026-12-06, [owner-questions.md](../decisions/owner-questions.md)). Design:
[specs/office-ca-from-group-policy.md](../specs/office-ca-from-group-policy.md).

## What changes

- `DataConnectionBase/OfficeCaGroupPolicy.cs` (new):
  - It reads the root certificates of the Group Policy store of the computer's Trusted Root Certification Authorities, alone and
    read-only (`CertOpenStore`, `CERT_SYSTEM_STORE_LOCAL_MACHINE_GROUP_POLICY`). It never reads the merged root store.
  - A store that does not exist means no roots.
  - The tests replace the store through an internal hook, `FuncRootsForTests`, like the settings tool's own test hooks.
- `OfficeCaServerVerifier.LoadCaCertificates("")` gives the Group Policy roots, or "This computer has no office CA: ...". The verifier's
  exclusive root store, byte-for-byte root and other checks are unchanged. A refusal names "the root certificates from Group Policy" where
  it named the file.
- `DbConnectionSecurity`:
  - `GetMissing`: a string for a server over the network without `SslCa` passes when Group Policy gives a root. It never passes when this
    computer has a CA file ("SslCa=<file>, now none").
  - `GetDriverConnectionString`: VerifyFull without `SslCa` goes to the driver as `SslMode=Required`, with the verifier on the Group Policy
    roots (pool key `VerifyFull|grouppolicy`). The driver never applies its own Windows-trust check, which would accept every Windows root
    and refuse a server certificate without a revocation list.
- `ApiTls.LoadOfficeCa("")`: the Group Policy roots for the OpenPMS API. `ApiConnectionTest` adds a first line naming them.
- The settings tool:
  - A save without a CA file passes when Group Policy gives a root.
  - `/ca=grouppolicy` (`DbSettingsArgs.IsCaGroupPolicy`) and the window's new **Use Group Policy** button remove `SslCa`. The tool's copy
    stays, unused.
  - The line under the CA field says the file, Group Policy (subject and thumbprint, "and N more") or none.
- The installer: the CA field's label and the connection page say a blank field uses the CA from Group Policy. No code change: a blank
  field already passed no `/ca=`.
- Unchanged: loopback servers, the read-only and reporting servers with their own CA preference, and a computer with a CA file.

## Tests

- `OfficeCaGroupPolicyTests` (DbConnectionSecurityTests, new):
  - the rule with and without a Group Policy root, and the computer's own file winning;
  - the driver string and its verifier;
  - the verifier accepting a server of the Group Policy root and refusing another CA's;
  - `ApiTls.LoadOfficeCa("")`;
  - `/ca=grouppolicy`, a save without a file, and Use Group Policy, with and without a root;
  - `Describe`;
  - one read of the computer's real store, checking only that it can be read.
- Every test of DbConnectionSecurityTests and OpenPmsApiTests starts with no Group Policy roots, whatever the computer has. The suite's own
  `[AssemblyInitialize]` (`TestAssembly`, `ODOwnAssemblyInitialize`) sets that; OpenPmsApiTests' sets it in its existing initializer.
- The tests that pinned the old "the office CA certificate file (SslCa)" wording name the new one.
- `InstallerTests` (ReleaseFlowTests) and `tools/Test-Installer.ps1` scenario D: the tool's refusal without a CA file is the new
  "needs the office CA: ..."; on a computer whose Group Policy gives the office CA, the same setup is refused for the missing client
  certificate instead, with the same exit code 5, and the script accepts either line.
- Gate: full build, then the Core suites; all pass but the three that fail in a worktree on `main` as well (LibSpellTests,
  PdfLibraryTests, ReleaseFlowTests' two source-archive tests: submodules and TWAIN DSM source not in the worktree).
  DbConnectionSecurityTests 265 passed (3 skipped), OpenPmsApiTests 256, NoHqTests 143, UiRefreshTests and WindowChecksTests pass.
  `element_inventory.py` regenerated (one more stock button).
- On a domain computer with the office CA in Group Policy, the same `CertOpenStore` call read one root (the office CA) from the Group
  Policy store, against 48 in the merged root store.

## Gallery (G-CA-GPO)

The settings window gained **Use Group Policy** between the CA field and Browse.

FitGallery drew it at 100% and 150% with the program's font, kept outside the repository for the owner's review:
- before: the window, `api-ok` and `api-none`, as they were;
- after: the same three, and the new states `ca-file`, `ca-grouppolicy` and `ca-none` (`tests/UiRefreshTests/ApiSectionGallery.cs`).

The owner approved the gallery on 2026-12-06 ("Approve gallery"): its twelve after pictures, drawn at 73c02daf9, are in
`tests/WindowChecksTests/UiApproved/approved.tsv` as G-CA-GPO.
