# Remove the BCBS Georgia dial-up path

Owner decision of 2026-11-28 ([decisions/owner-questions.md](../decisions/owner-questions.md), "The OpenPMS API and other answers"), on
the BCBS Georgia dial-up path: "Cut it". A deliberate removal: the BCBS Georgia clearinghouse bridge and its dial-up terminal
(`TerminalConnector`, the `SerialPort` use for it) go, in a package of their own, with its tests and a full build. Package **BCBSGA-CUT**. The
reason (owner, 2026-11-29): "it requires a modem. Modem is obsolete".

## What the program does today

A clearinghouse whose Comm Bridge is `BCBSGA` (`EclaimsCommBridge`, number 2) sends and fetches through a modem:

- **Send** (`Eclaims.SendBatch`, called by `ClaimL` and `FormClaimEdit`): after the X12 file is written, `BCBSGA.Launch` opens the
  terminal window (`FormTerminalConnection`, which implements `ITerminalConnector` over `TerminalConnector`), dials a fixed Georgia
  number on the clearinghouse's `ModemPort`, logs in with the clearinghouse's login and password, and uploads the file by XMODEM. A failure
  rolls the batch back.
- **Get Reports** (`Clearinghouses.RetrieveReports`) and the automatic retrieval (`Clearinghouses.RetrieveReportsAutomaticHelper`): `BCBSGA.Retrieve`
  dials the same number and downloads each waiting report by XMODEM into the response folder.
- `TerminalConnector` is the modem on `System.IO.Ports.SerialPort` (it replaced `RS232.dll` in BIN-B); `Eclaims/Rs232.cs` is an older,
  wholly commented-out port of that library.
- **Edit Clearinghouse** lists every `EclaimsCommBridge` name in its Comm Bridge list; the list position is the stored number.

Nothing was ever tested with a modem (BIN-B), and the number dialled is Open Dental's old hard-coded one.

## The change

**Removed:**

| Part | Where |
|---|---|
| The comm bridge | `OpenPmsDentalBusiness/Eclaims/BCBSGA.cs` (`Launch`, `Retrieve`) |
| The modem | `OpenPmsDentalBusiness/Eclaims/TerminalConnector.cs`, `ITerminalConnector.cs`, and the commented-out `Rs232.cs` |
| The terminal window | `OpenPmsDental/Forms/FormTerminalConnection.cs`, `.designer.cs`, `.resx`, and their project items |
| The terminal parameter | `Eclaims.SendBatch` no longer takes an `ITerminalConnector`; `ClaimL` and `FormClaimEdit` call it without one |
| The dial-up in report retrieval | the `BCBSGA.Retrieve` calls in `Clearinghouses` |
| Its tests | `tests/BINBTests/TerminalConnectorTests.cs` (port settings, received bytes, `WaitFor`, a port that does not exist): they test only the removed class |
| Its UI records | the window's rows in `tests/UiRefreshTests/Data` (`grid-windows/9.tsv`, `grid-hand/9.tsv`, `layout-snapshot/9.tsv`, `grid-main-sizes.tsv`), its layout script `tools/UiFit/hand/FormTerminalConnection.py`, the element inventory `docs/port-notes/UI-13-inventory.tsv` (regenerated with `tools/UiFit/element_inventory.py`; `ElementInventoryTests` counts the designer files), and its lines in `tools/project-baseline/items.txt` and `resources.txt` (both compared by `Get-ProjectBaseline.ps1`) |
| Project comment | `tests/BINBTests/BINBTests.csproj` no longer names the serial terminal |

**Kept:**

- **The schema and Open Dental's rows** (CLAUDE.md, "Database schema"): `EclaimsCommBridge.BCBSGA` keeps its name and number 2, because
  `clearinghouse.CommBridge` and `electid.CommBridge` store it; the `clearinghouse.ModemPort` column, the `Clearinghouse.ModemPort` field
  and its CRUD stay; the `BCBS GA` clearinghouse row that Open Dental's own database ships (`db/init/new-database.sql`, row 3, Comm Bridge 2)
  stays as it is. No fork migration step: nothing in the database changes.
- **The `System.IO.Ports` package** stays referenced by `OpenPmsDentalBusiness` and shipped: Topaz signature pads on a serial port need it in
  a .NET process (owner, 2026-11-15, "System.IO.Ports: approve"; [port-notes/S3a-14.md](../port-notes/S3a-14.md)). Only its comments in
  `Directory.Packages.props` and the project file change, from the dial-up terminal to the Topaz serial pads. The release file lists
  (`tools/Build-Release.ps1`, `ReleaseIdentityTests`, `RequiredDllsTests`, `PackageFilesTests`) are unchanged.
- **The approval records** `tests/WindowChecksTests/UiApproved/approved.tsv` and `baseline.tsv` keep their `FormTerminalConnection.png`
  rows: they record the owner's approvals and the reference set of their commit, not a list of windows (`UiApprovalCheck` checks only the
  pictures a run produces).
- **Every other comm bridge** and the X12 file a BCBSGA clearinghouse's format writes: the format (`Eformat`) is independent of the bridge.
- The textual `ISA08` example "BCBSGA" in `Clearinghouse.ISA08`'s summary and the `InsVerifiesIntegrationTests` fixtures: a receiver ID,
  not the dial-up.

## A clearinghouse that still has Comm Bridge BCBSGA

It loads, shows and saves as before; only the dial-up is gone.

- **Send:** refused first, right after the Canadian check and before the X12 sender check (`CanMakeSender`, which may ask the user to
  fix the sender), before a batch number is taken or a claim file is written, with "The claims were not sent." and
  `Eclaims.BCBSGA_NOT_AVAILABLE_MESSAGE`: "The BCBS Georgia dial-up connection was removed from Open PMS - Dental. Choose another Comm
  Bridge for this clearinghouse." The claims stay in the send list, unsent, as when the dial-up failed.
- **Get Reports:** "Error retrieving." with the same text; reports already downloaded by hand into the clearinghouse's report folder are
  still imported (`RetrieveAndImport` imports after a retrieval error, as for every bridge).
- **Automatic retrieval:** quiet. `RetrieveReports`' BCBSGA branch returns no message in automatic mode (Claim Reports opened from
  Send Claims shows any message), and `RetrieveReportsAutomaticHelper`'s BCBSGA branch no longer dials. As before, a BCBSGA clearinghouse
  that is the default dental clearinghouse or has format None goes through `RetrieveAndImport` and imports what is in its report folder;
  otherwise the automatic retrieval imports nothing for it.
- **Edit Clearinghouse:** the Comm Bridge list keeps the `BCBSGA` entry (its positions are the stored numbers, and a stored row must show
  its value); picking it shows the same text in a message box. A row that has it can still be saved, so an office can edit the other
  fields before it chooses another bridge. The window's layout does not change, so it needs no gallery (a message box only).

## Tests

`tests/BINBTests/DialupTerminalRemovedTests.cs` (no database, device or network):

- the enum keeps `BCBSGA` = 2 and its neighbours' numbers;
- the removed files are gone from the tree and the project files, and the types `TerminalConnector`, `ITerminalConnector` and `BCBSGA` are
  gone from the business assembly; no source file of the product projects names `TerminalConnector`, `ITerminalConnector`,
  `FormTerminalConnection` (exactly; the kiosk `FormTerminal` is unrelated) or `SerialPort` (a guard against the path coming back);
- `Eclaims.SendBatch` takes no terminal, and refuses a BCBSGA clearinghouse with the message before `CanMakeSender` and the batch
  number; the callers pass none;
- the report retrieval no longer dials; `RetrieveReports` returns the message in manual mode and nothing in automatic mode;
- Edit Clearinghouse shows the message when the entry is picked;
- `System.IO.Ports` is still a `PackageReference` of the business project (for Topaz), and the comment says why: with no compiled
  user left, nothing else in the build would notice its removal.

The suites that read the UI records (UiRefreshTests' `GridRulesTests`, `LayoutSnapshotTests`, `FinalSweepTests`) run with the window's
rows removed. Everything else is kept.

## Docs

- Port note [port-notes/BCBSGA-CUT.md](../port-notes/BCBSGA-CUT.md); roadmap "Done in the next version"; release notes (removed, and what an
  office using it sees).
- Documents that describe the dial-up as current are corrected: [specs/net10-plan.md](net10-plan.md) (the kept list and the packages
  list), [specs/native64-survey.md](native64-survey.md), the decision record (decision 10, the System.IO.Ports approval of 2026-11-15 and the
  2026-11-28 entry), and the package comments. Port notes
  and dated reports of earlier packages (BIN-B, S3b-3, the binaries audit, the release-readiness report) are records of their time and
  stay; S3b-3 and BIN-B get a one-line pointer to this package where they say the terminal is kept.
