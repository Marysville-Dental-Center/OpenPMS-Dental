# Port note: BCBSGA-CUT (the BCBS Georgia dial-up path removed)

Why: the owner's decision of 2026-11-28 on the BCBS Georgia dial-up path, "Cut it" ([decisions/owner-questions.md](../decisions/owner-questions.md),
"The OpenPMS API and other answers"): a deliberate removal, in a package of its own, with its tests and a full build.
Design: [specs/remove-bcbs-georgia-dialup.md](../specs/remove-bcbs-georgia-dialup.md).

## What changes

1. **Removed** (`OpenPmsDentalBusiness`): `Eclaims/BCBSGA.cs` (the comm bridge's `Launch` and `Retrieve`), `Eclaims/TerminalConnector.cs`
   (the modem on `System.IO.Ports.SerialPort`), `Eclaims/ITerminalConnector.cs` and the wholly commented-out `Eclaims/Rs232.cs`.
2. **Removed** (`OpenPmsDental`): the terminal window `FormTerminalConnection` (`.cs`, `.designer.cs`, `.resx`) and its project items.
3. **`Eclaims.SendBatch`** takes no terminal any more; `ClaimL` and `FormClaimEdit` call it without one. A clearinghouse whose Comm Bridge
   is still `BCBSGA` is refused before a batch number is taken or a claim file is written: "The claims were not sent." and
   `Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE` ("The BCBS Georgia dial-up connection was removed from Open PMS - Dental. Choose another Comm
   Bridge for this clearinghouse."). The claims stay unsent, as when the dial-up failed.
4. **Report retrieval** (`Clearinghouses`): Get Reports answers "Error retrieving." with the same text, and reports already downloaded
   by hand are still imported; the automatic retrieval stays quiet and no longer dials.
5. **Edit Clearinghouse**: the Comm Bridge list keeps its `BCBSGA` entry (its positions are the stored numbers); picking it shows the
   text. The layout does not change (a message box only), so there is no gallery.
6. **Kept:** `EclaimsCommBridge.BCBSGA` = 2, `clearinghouse.ModemPort` and its field and CRUD, the `BCBS GA` clearinghouse row of Open
   Dental's new database; no fork migration step, no change to `db/init/new-database.sql`. The `System.IO.Ports` package stays (Topaz
   serial pads need it in a .NET process; owner, 2026-11-15); its comments in `Directory.Packages.props` and the business project now say so.
7. **UI records**: the window's rows in `tests/UiRefreshTests/Data` (`grid-windows/9.tsv`, `grid-hand/9.tsv`, `layout-snapshot/9.tsv`,
   `grid-main-sizes.tsv`), its layout script `tools/UiFit/hand/FormTerminalConnection.py` and its lines in `tools/project-baseline`
   (`items.txt`, `resources.txt`; `items.txt` gains the new test file) are removed, and the element inventory
   `docs/port-notes/UI-13-inventory.tsv` is regenerated (`tools/UiFit/element_inventory.py`: 3 labels and 3 text boxes fewer, one message
   box more). `tests/WindowChecksTests/UiApproved/approved.tsv` and `baseline.tsv` keep their rows: they are
   records of the owner's approvals and of the reference set, not lists of windows.

## Tests

- `tests/BINBTests/DialupTerminalRemovedTests.cs` (7 tests, no database) replaces `TerminalConnectorTests.cs`, which tested only the
  removed class: the enum numbers and `ModemPort` stay; the files and types are gone; a guard that no product source (`OpenPmsDental`,
  `OpenPmsDentalBusiness`, `WpfControlsOD`, `CodeBase`) names `TerminalConnector`, `FormTerminalConnection` (whole word: the kiosk
  `FormTerminal` stays) or `SerialPort`; the send refusal before `CanMakeSender` and the batch number; Get Reports' message and the
  quiet automatic mode; Edit Clearinghouse's message; `System.IO.Ports` still referenced, with its Topaz comment.
- The review (one read-only reviewer) found: the element inventory test, the two baseline files, the automatic mode of `RetrieveReports`,
  the refusal's place before the sender check (added since the 2026-11-08 precedent `e4a2bebb5`), the BINBTests project comment, three
  more doc places, and that the package needs a test because nothing compiled uses it any more. All applied.

## Open points

- `OpenPmsDentalHelper32` (the x86 helper that hosts an old x86-only SigPlusNET) has no `System.IO.Ports` reference, so a serial Topaz
  pad in the helper may fail. Older than this package; for the Topaz track (reviewer's note).

## Build and gate

- Inner loop: lane builds of `OpenPmsDental` and `BINBTests`, then `UiRefreshTests` and `VEDSTests`: 0 errors.
- Targeted (`-Include BINBTests,UiRefreshTests,VEDSTests`): BINBTests 100 passed of 107 (7 skipped, as before), VEDSTests 83/83,
  NoHqTests 140/140, UiRefreshTests 383 passed of 439 (56 skipped), 0 failed.
- Gate (both packages, HQPERMS on top of BCBSGA-CUT): a full lane build of `OpenDental.Local.slnf`, 0 errors; then
  `tools/run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests`:
  127 assemblies, 11662 tests, 11544 passed, 0 failed, 118 skipped (among them BINBTests 100/107, RegistryTests 49/49, EhrTests
  328/330, NoHqTests 140/140, ForkMigrationTests 70/72, AdoptionValidation.Tests 71/71, UnitTests 1728/1731, UiRefreshTests 412/439).
- No gallery: neither package changes a window's layout (BCBSGA-CUT adds a message box; the security tree never showed the reserved
  permissions).
