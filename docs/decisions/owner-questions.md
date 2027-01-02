# Owner questions from the 24.4-26.1 port

**2026-11-07:** every other open question is accepted at today's behaviour (owner, 2026-11-07: "skip the rest"). The questions the owner answered that day say so below ("Answered (2026-11-07)").

This list holds every question the 55 package notes on `port/integration` still leave open for you, plus the extra questions in the phase B results. Questions that a later note or integration section already settled are left out; they are listed at the end. Each question names its package and the question number in that package's note (for example "B-ERA 2"), and says what the program does today if you change nothing.

**[ADOPTION]** marks a question that changes a database's data during adoption, or that you should settle before it: one-time conversions, steps that change the office's existing data, and defaults that change billing or claims.

The v0.0 release work added the open questions of its package notes (ORG-CLEANUP, INIT-SQL, BIN-A, BIN-B, TWAIN-W, REL-FILES, REN-PROOF, CLAIM-DCM, RDL-SRC, M16-INTEGRATION and RENAME), each under its area, and the section below: the decisions that were taken by default for v0.0.

---

## Decided by default for v0.0

These are in v0.0 as described. Each one is a default, not a final answer: **change it if you disagree**, and say which.

1. **The rename identifiers** (RENAME, REN-PROOF 1 and 2). The code names are `OpenPmsDental` (`OpenPmsDental.exe`, `OpenPmsDentalBusiness.dll`, `OpenPmsDentalGraph`, `OpenPmsDentalStorage` (`OpenPmsDentalCloud` in v0.0; the storage rename of 2026-11-02), `OpenPmsDentalServer`, `OpenPmsDentalHL7`). The run-time folders are `OpenPMS-Dental`, the temp folder `openpms-dental`, the Event Log source `OpenPMS-Dental`. The solution files keep their names (`OpenDental.sln`, `OpenDental.Local.slnf`), and so do `FreeDentalConfig.xml`, the database and every stored value. Window sizes, Query Monitor filters and the Waiting Room position start fresh; they are not read from the folder that builds before the rename used under `%LOCALAPPDATA%`. Change it if you disagree.
2. **The product name at display time** (REL-FILES D2 and question 6). Where an adopted database still holds Open Dental's default main window title or software name, or one of the two values the Benco switch wrote, the program shows "Open PMS - Dental". An office's own title is shown as stored. The rows are only read, never rewritten. Change it if you disagree.
3. **The Benco branding toggle is removed** (REL-FILES D7). Enabling the Benco program link no longer switches the title and software name; the link itself is unchanged. Change it if you disagree.
4. **Third-party plug-ins built for Open Dental no longer load** (RENAME, D5). The adoption tool lists the program rows that name a plug-in DLL. Change it if you disagree.
5. **Suni direct capture is removed** (BIN-A 1, CAP design 2 (a)). Suni sensors work through Suni's own TWAIN driver. Change it if you disagree.
6. **Four bridges say "not available"** (BIN-A 2 and question 1): Dr. Ceph, eClinicalWorks Rx, Patterson Imaging and Schick CDR 4. Their vendors publish no interface, and they needed Open Dental's closed `VBbridges.dll`. Schick CDR DICOM (version 5) still works. The alternatives: hide or remove the four, or get the vendor's interface so it can be implemented from its documentation. Change it if you disagree. **Superseded for Schick (2026-11-08):** Schick CDR is not used and is removed completely in the clean-up stage of the .NET 10 move.
7. **Sparks3D is removed, with the OpenGL fallback** (BIN-A 3 and 4, question 4). The tooth chart is SparksToothChart: DirectX 9 where Microsoft's DirectX End-User Runtime (`d3dx9_43.dll`) is installed, otherwise OpenGL, otherwise Simple 2D. The setup does not install the DirectX runtime; the graphical perio chart needs it and says so. The alternatives: the setup chains Microsoft's DirectX installer, or new computers default to OpenGL. Change it if you disagree. **Superseded (TC-8, 2026-11-15):** the tooth chart is the WPF 3D chart on every computer stored as DirectX or OpenGL, drawn by the program in software, so no DirectX runtime is needed, and the setup ships or chains none (your answer of 2026-11-15, "we can get rid of Directx after our switch"); a computer stored as Simple 2D stays 2D; the graphical perio chart opens on the 3D chart on every computer and no longer asks for DirectX; File > Graphics offers "3D chart" and "Simple 2D chart" with a "Draw in software" switch ([port-notes/TC-8.md](../port-notes/TC-8.md)). The DirectX and OpenGL charts are deleted by TC-9a and TC-9b. **Revised by TC-8b (your "Match Open Dental 26.2", 2026-11-15; waiting for your gallery approval):** File > Graphics has Open Dental 26.2's layout, the 3D chart is chosen by Open Dental's own DirectX 11 settings (so a computer stored as Simple 2D gets the 3D chart unless set to "Do not use"), the smoothed picture is the default on screen, and the graphical perio chart opens only on a computer that uses the 3D chart ([port-notes/TC-8b.md](../port-notes/TC-8b.md)).
8. **Topaz is loaded only when installed** (BIN-B 1). The program ships no `SigPlusNET.dll` and loads Topaz's from the program folder, a `Topaz Systems` folder or `%windir%\SigPlus`. Without it, a Topaz signature shows "Topaz signature pad software is not installed." Change it if you disagree (the open Topaz questions are under Vendor integrations). **Superseded (2026-11-08):** not used; removed in the clean-up stage of the .NET 10 move.
9. **The Word letter merge uses late binding** (BIN-B 2). No Office interop assembly and no `stdole.dll` ship; the merge needs Word installed, as before. Change it if you disagree.
10. **RS232 and DotNetZip are replaced** (BIN-B 5 and 6): the BCBS Georgia dial-up path uses .NET's `SerialPort`, and every zip (the release channel too) uses `System.IO.Compression`. Change it if you disagree. **Superseded for the dial-up path (2026-11-08):** the BCBS Georgia dial-up terminal is removed in the clean-up stage of the .NET 10 move; the DotNetZip replacement stands. (That cut was corrected to kept the same day; the owner cut the dial-up path on 2026-11-28, and BCBSGA-CUT removed it.)
11. **fo-dicom, NDde and the Google APIs client libraries ship in v0.0, pending the licence question** (REL-FILES 1 to 3; the questions are under "Release v0.0" below). Change it if you disagree. Since then fo-dicom was replaced (2026-11-02) and NDde removed (2026-11-07, REL-FILES 2); the three program links that used NDde came back on an in-house DDE client (2026-11-08, S0-R).
12. **README.md says "GNU GPL v2 or later"** (REL-FILES 6), as the source headers do ("either version 2 of the License, or (at your option) any later version"). Change it if you disagree. **Changed on 2026-12-05:** the fork's own code is under the GNU AGPL v3 or later; Open Dental's code keeps the GPL v2 or later ("AGPL for the fork's code and the API specification", below).
13. **The side programs are not shipped**: the HL7 service, the Middle Tier server, CentralManager, DatabaseIntegrityCheck, MySQLManager and the replication service. The setup installs the program, `ServiceManager.exe` and `UpdateFileCopier.exe` (the program uses both). The Middle Tier comes with a licence condition: the PDFsharp built here is a modified AGPL work (route B, your decision of 2026-11-02: PDFsharp/MigraDoc 6.5 kept under the AGPL and built from empira's GitHub source as a git submodule, with an open `PdfSharpLicense.cs` in place of empira's closed `PdfSharp.License.dll`; LIB-PDF under "Release v0.0" below), so a hosted Middle Tier, even one without local changes, falls under the AGPL's network clause (LIB-PDF, point 3). Before the Middle Tier is ever shipped or hosted, it must prominently offer its remote users the Corresponding Source, such as a link to the release's `OpenPmsDental-<version>-source.zip`; it has no such offer today. **Decided (2026-11-02):** the offer is built when the Middle Tier is first shipped, not before ("only when it's first shipped"). Change it if you disagree.
14. **The installer is not signed** (your decision for v0.0). SmartScreen warns; the release notes tell the office to compare the SHA-256 with `SHA256SUMS.txt`. Change it if you disagree.
15. **Inno Setup builds the installer.** Its author asks commercial users to buy a licence (since 6.5.0); its FAQ says this is not strictly required. Change it if you disagree (the fallback is a PowerShell script in an IExpress or 7-Zip self-extractor).
16. **The public repository's history still contains the old proprietary DLLs** that main no longer has (Open Dental's closed binaries and the commercial and interop files BIN-A and BIN-B deleted). Rewriting the history removes them from every clone's future but changes every commit id; that is your call. **Today:** the history is unchanged.
17. **The installer's own defaults** (this release). The program folder is `C:\Program Files (x86)\Open PMS - Dental`. The setup refuses a folder that holds other files, because uninstalling removes the whole program folder (also files updates added); it keeps a folder inside it that looks like an A to Z folder. The database connection page defaults to `localhost`, `opendental` and, from the version after 0.0, `opmsd` (the program's own account in [db-connection-security.md](../admin/db-connection-security.md), owner decision of 2026-11-02: not `root` any more) and never stores a password. A missing Visual C++ x86 runtime is downloaded from Microsoft's own address only after the user agrees (or with `/PREREQS=download` in a silent install), and runs only with a valid Microsoft signature (kept, your decision of 2026-11-02, LIB-WEB 1); a missing WebView2 Runtime is only reported, with how an administrator installs it (since the WebView2 update, setup never downloads it). Setup never starts the program. Change it if you disagree.
18. **The spell checker ships under the LGPL 2.1 or later** (v0.0: NHunspell and Hunspell; since the library updates: WeCantSpell.Hunspell 7.0.1, the managed port you approved on 2026-11-02, built from its source since your decision of the same day). Its licence is an MPL 1.1 / GPL 2.0 or later / LGPL 2.1 or later tri-licence at the user's choice; `THIRD-PARTY-NOTICES.txt` says the release uses the GPL / LGPL option and distributes it under the LGPL 2.1 or later. The setup installs the full LGPL 2.1 text, `LICENSE-LGPL-2.1.txt`, which also covers the RDL Project (`RdlEngine.dll`, `RdlViewer.dll`, LGPL 2.1 or later) and the en_US word list. No MPL 1.1 text ships: **decided by you on 2026-11-02**, no longer a default.

---

## Release v0.0: licences, packaging and the first start

- (REL-FILES 1, TWAIN-W 1) **fo-dicom** (`Dicom.Core.dll`, `Dicom.Native.dll`) is MS-PL, which is not compatible with the GNU GPL. Keep it, replace it, or drop DICOM? The in-house reader (TWAIN-W) already opens the simple files the capture writes; it could take more (signed grayscale with an offset, the first frame of multi-frame files) so that fewer files need fo-dicom, or some files could stop being read so fo-dicom can go. **Today:** decided on 2026-11-02 (option C): fo-dicom is removed, and the program's own full reader reads the other DICOM files (`docs/specs/dicom-reader.md`). JPEG Extended (12-bit JPEG), JPEG Lossless, JPEG-LS and JPEG 2000 images do not open: decoders for compressed DICOM are deferred (docs/roadmap.md, Later), to be built only if such files turn up.
- (REL-FILES 2) **NDde** (`NDde.dll`) has its own shared source licence in the style of MS-PL. Acceptable next to the GPL? **Answered (2026-11-07):** no; NDde is removed, with the three program links that used it (DentX, Dexis Integrator and Vipersoft). Their rows stay in the database and show as "(removed)" in Program Links; setup deletes `NDde.dll` on an upgrade (`docs/port-notes/REL-FILES.md`, "NDde removed"). **Revisited (2026-11-08):** "Don't make the assumption that if the office doesn't use, we'd cut it. ... DentX, Dexis Integrator and Vipersoft links, and NDde.dll we should keep if we can." The three links are back (S0-R). NDde itself still cannot ship: its licence (clauses 2, 5 and 7: source only under its own licence, a patent termination, export rules) puts restrictions on recipients that GPL v2 section 6 and GPL v3 sections 7 and 10 do not allow, the structure of the MS-PL, which the FSF lists as incompatible with the GPL. So the links send their DDE commands through a small in-house client on Windows' DDEML (`CodeBase/Utilities/ODDdeClient.cs`) that sends what NDde sent; `NDde.dll` stays out of the program, and setup still deletes an old copy (`docs/port-notes/S0-R.md`). **Open:** if counsel ever finds NDde acceptable, it could come back; nothing needs it now.
- (REL-FILES 3) The **Google APIs** client libraries are Apache 2.0: compatible with GPL v3, not v2. The program is "v2 or later", so it can be distributed under v3. Is that the intended reading, or should the Gmail integration go? **Today:** ships.
- (LIB-PDF, your decision of 2026-11-02 to use PDFsharp/MigraDoc 6.5; route B, chosen on 2026-11-02, builds them from empira's source, see the next item) **What the AGPL changes.** PDFsharp and MigraDoc 6.5 are under the GNU AGPL version 3 (the NuGet packages say AGPL-3.0-only; the source's LICENSE says "version 3 or any later version"); 6.2.4 was the last MIT release. The AGPL can be combined only with GPL version 3 (section 13 of each), not with version 2. The program's code is "GPL v2 or later", so the program as distributed with PDFsharp is conveyed under GPL v3, and PDFsharp and MigraDoc keep the AGPL. In practice: (1) whoever distributes the program must offer its complete source under GPL v3 (as today, but v3's terms, including its patent and installation-information clauses, now apply to the whole); (2) the program's own source files keep "v2 or later", so they can still be taken out and used under v2 apart from PDFsharp; (3) the network clause covers the whole program: GPL v3 section 13 says the AGPL's section 13 requirements "concerning interaction through a network will apply to the combination as such". Those requirements apply to a modified version, and since route B the program as this project distributes it already is one: the PDFsharp built here replaces empira's `PdfSharpLicense.cs` with `third-party/build/PdfSharp-gdi/PdfSharpLicense.cs` (AGPL section 5a, see the next item). So whoever lets users interact with **any version** of the program remotely through a network, not only a version someone else has modified, must prominently offer those users the Corresponding Source of the whole program they use (from a network server, at no charge), not only that of PDFsharp and MigraDoc; for a version with further changes, that is the source of the whole modified program. The question open before route B, whether a change to the GPL part alone (say, to a sheet or a report) triggers it, is not settled, but it no longer decides anything for a build of this repository, which always holds the modified PDFsharp. The case is in this repository: the Middle Tier (`OpenPmsDentalServer`; its `DtoProcessor` now calls `PdfSharpSetup.Init`) is left out of the release only by a default (decision 13 above), and an office or vendor that hosted the Middle Tier would be in it, **even with no local changes**: before the Middle Tier is ever shipped or hosted, it must prominently offer its remote users the Corresponding Source, such as a link to the release's `OpenPmsDental-<version>-source.zip`. The workstation program, which each office runs on its own computers, is not offered to users over a network and is not affected; (4) every PDF's Producer and Creator properties say "(AGPL license)"; nothing is drawn on the pages, no key is needed and, by test (`tests/PdfLibraryTests`), no network connection is opened; (5) GPL v3 settles REL-FILES 3: the Apache 2.0 Google APIs libraries are compatible with v3. fo-dicom (MS-PL) and NDde (MS-PL style) stay incompatible under v3 as under v2; the MIT, BSD, public-domain and LGPL 2.1 components are fine with v3 and with the AGPL; no shipped component is GPL-v2-only (the RDL engine's files are LGPL 2.1 or later, and eight of them say GPL v2 or later, which v3 also covers). The release ships `LICENSE-GPL-3.0.txt` and `LICENSE-AGPL-3.0.txt`; README, NOTICE, THIRD-PARTY-NOTICES.txt, the setup's information page and Help > About > View Licenses say so, and the setup's License Agreement page shows the GPL v3 text, after a header that names the AGPL parts and the "v2 or later" of the program's own source files. **empira reads its licence differently.** Its pricing page (https://pdfsharp.com/Pricing) says the AGPL option "Requires your project to be licensed with AGPL, too" and lists "Use in closed-source projects prohibited". This project instead keeps the program under GPL v3 and combines it with the AGPL parts under section 13 of both licences. The licence texts permit that combination, and the program is not closed-source, but empira's own statement does not describe it; if empira ever disputed it, the program could not simply be relicensed under the AGPL (its code is GPL "v2 or later", and the AGPL is not a later version of the GPL), so the ways out would be the commercial licence or 6.2.4. Please weigh that risk before relying on this route. **Answered (2026-11-07): counsel reviewed it; PDFsharp and MigraDoc 6.5 are kept; closed.** (Before that answer:) **This stays open as a dispute risk for counsel** after route B: building PDFsharp from its AGPL source does not change empira's statement, which is about how the program that uses PDFsharp must be licensed, not about where PDFsharp comes from. Route B adds one point for counsel: the program as distributed now contains a modified version of PDFsharp, so the AGPL's network clause applies to any copy of the program that users reach over a network, a hosted Middle Tier without local changes included (point 3); counsel should confirm that the source offer the Middle Tier must carry before it is ever shipped or hosted (decision 13; you decided on 2026-11-02 that it is built when the Middle Tier is first shipped) meets section 13. The alternatives: empira's commercial licence (EUR 750 excluding VAT, for business customers only (B2B), perpetual, no subscription, with all updates of the 6.5.x and 7.0.x lines, and no AGPL terms), or PDFsharp/MigraDoc 6.2.4 under MIT (the code of this package works with it unchanged except for the licence call). **Today:** 6.5 under the AGPL, distributed under GPL v3.
- (LIB-PDF; **resolved on 2026-11-02 by building from source**) **`PdfSharp.License.dll` had no published source.** You chose route B on 2026-11-02, and the question is resolved: PDFsharp and MigraDoc 6.5.0 are built from empira's source, the git submodule `third-party/PDFsharp` at tag v6.5.0 (commit `96d5ef81d304`), by this project's own project files (`third-party/build`), and the one upstream file that needs the closed library, the wrapper `src/foundation/src/PDFsharp/src/PdfSharp/root/PdfSharpLicense.cs`, is replaced by an open file of ours (`third-party/build/PdfSharp-gdi/PdfSharpLicense.cs`, a modified version of empira's wrapper under AGPL section 5a, with empira's copyright and a dated notice). It behaves as the AGPL path did: no key, no network connection, no message, `SetAgplLicense()` allows use and the PDFs' Producer and Creator still say "(AGPL license)"; it never enables anything of the commercial licence. No `PdfSharp.License.dll` is referenced, kept in `Required dlls` or shipped (`tools/Build-Release.ps1` denies it), so the release blocker and `-PdfSharpLicenceResolved` are gone, and every release publishes its Corresponding Source, the submodules included, as `OpenPmsDental-<version>-source.zip` ([third-party-source-builds.md](../develop/third-party-source-builds.md)). The question as it stood: PdfSharp-gdi 6.5 calls it before it creates, reads or writes any PDF (`PdfSharpLicense.CheckLicense`), and refuses to work without it; the program's own code calls it too (`PdfSharpSetup.Init` calls `PdfSharpLicense.SetAgplLicense`). Its source is not in empira's public repository: tag v6.5.0 holds only the wrapper `src/foundation/src/PDFsharp/src/PdfSharp/root/PdfSharpLicense.cs`, which passes every call to a `PdfSharpLicenseImpl` that the repository does not contain, and the build downloads the DLL ready-made (https://assets.pdfsharp.net/license/license.zip, from `dev/download-assets.ps1`). Its product version, 7.0.0-dev-7.0.0-preview-2-review-for-release-285, differs from the rest of the package, and the package has no `.pdb` or `.xml` for it. GPL v3 and AGPL v3 sections 1 and 6 ask whoever conveys the program in object form for the Corresponding Source of the whole, which includes a library the work is specifically designed to require, so this project cannot give its recipients the source of this one file (NOTICE says so). empira, as its copyright holder, is not bound by that, but we are. This is a new licence problem of the PDFsharp 6.5 update, not one inherited from Open Dental like fo-dicom or NDde. Ask empira for its source under the AGPL (or a written permission to convey it as it is), ask counsel, buy the commercial licence, or go back to 6.2.4 (MIT, no licence file)? Nothing in its documentation or behaviour shows a key, a watermark, a message or a network call (the tests check the last three). No release was made with it.
- (REL-FILES 4) `AssemblyCompany`: "Open PMS - Dental contributors" (also the setup's publisher), or the practice's name? **Today:** "Open PMS - Dental contributors".
- (REL-FILES 5) The Hunspell en_US dictionary embedded in `WpfControlsOD` is the OpenOffice.org dictionary (48,245 words); its terms are taken from that dictionary's README (word list LGPL, affix file BSD-style). Please confirm, or replace it with a current SCOWL build.
- (this release; library updates; **decided on 2026-11-02: built from source**) **The source of the spell checker.** v0.0 shipped the prebuilt `NHunspell.dll` (0.9.6) and `Hunspellx86.dll` (Hunspell 1.2); the library updates replace both with `WeCantSpell.Hunspell.dll` 7.0.1 under the LGPL 2.1 or later, which (sections 4 and 6) asks whoever distributes the binary to offer its corresponding source. You decided on 2026-11-02 to build it from source: the git submodule `third-party/WeCantSpell.Hunspell` at tag 7.0.1 (commit `ab5709d95b2d`), the library project only, unmodified, compiled by `third-party/build`; the NuGet file left `Required dlls`. Every release publishes the source with the setup, in `OpenPmsDental-<version>-source.zip` ([third-party-source-builds.md](../develop/third-party-source-builds.md)). The MPL question is decided too: no MPL 1.1 text ships (item 18 above).
- (BIN-B 5) `Required dlls/Windows.winmd` (a Windows SDK file) is in the repository only to compile `PasswordVaultWrapper`; it does not ship. Keep it, or reference the installed Windows SDK's `UnionMetadata\Windows.winmd`?
- (RDL-SRC 4) `Required dlls/RdlDesigner.exe` is the prebuilt report designer; it does not ship, and `RdlDesign/` holds its source outside the solution. Delete it, or build RdlDesign from source? **Answered (2026-11-08):** built from source. Decision 17 of [specs/net10-plan.md](../specs/net10-plan.md) keeps RdlDesign; since S1-1 of the .NET 10 move it is in `OpenDental.sln` and `OpenDental.Local.slnf` and builds against the repository's own `RdlEngine` and `RdlViewer`. It still does not ship, and the prebuilt `RdlDesigner.exe` had already left `Required dlls` (ORG-CLEANUP).
- (this release) **Tag and publish v0.0?** May the developer tag `v0.0` and make the GitHub release with the setup, `SHA256SUMS.txt`, the release notes and the source archive? The release notes name the tag as the source of the release (GPL section 3). **Today:** nothing is tagged or published; the files wait in the developer's release folder.
- (this release) **Issue reports.** The release notes send reports to the repository's GitHub issues. A fork has Issues turned off by default: turn them on, or name another contact?
- (RENAME, stage 3) **The first start after the installer.** The rename's checks that need the running program are still open: start the program from an installed folder and walk through the modules, CentralManager (not shipped), the RDL reports, the cursors, a second instance and the Event Log source. Who does this, and on which PC? **Answered (2026-11-07):** the developer tests an administrator install against a test database; the owner schedules a walk-through on an office PC.

---

## Adoption and data conversions

**1. [ADOPTION] Settings that will not carry over from Open Dental** (B-ACCT 1, B-APPT 1, B-CLAIM 1, B-ERA 1, B-INSH 2, B-PAY 1, B-PERIO 1, B-SERVER 1, B-SHELL 1, B-WIKI 5, V-BRIDGE1 1). **Answered (2026-11-07):** you gave the setting names (names only) of an Open Dental 25.3.48 database and the names of its four program links. Built as [port-notes/SWMAP.md](../port-notes/SWMAP.md) says; no office value was read or used.

Open Dental does not publish the internal names of these settings, so release 0.0 stored each one under a name of its own, and after adoption each was at its default. **Now:** this program reads each setting an adopted database has under Open Dental's own name, so adoption carries its value over as it is, without changing the row; `migration-preview` lists them, with what this program will show, before the day (runbook step 0.2):

| Setting in Open Dental | Package | After adoption now |
|---|---|---|
| Sales-tax procedure code (24.4) | B-ACCT 1 | Carried over: Open Dental's name is `SalesTaxProcCode`, the name this program already used |
| Provider time bars on the operatory background (25.2), and the secondary time-bar color when no provider time is set (25.3) | B-APPT 1 | Carried over: `ApptProvbarShowOnOps`, `ApptUseSecProvTimeIfEmpty` |
| "Prompt for Medical EOB on primary claims" (25.2) | B-CLAIM 1 | Carried over: `ClaimCheckForMedicalEOB` |
| "Auto split ERAs with CARC denial codes listed above" | B-ERA 1 | Carried over: `EraAutoProcessSplitByCarcCodes` |
| Blue Book percentage of the provider fee | B-INSH 2 | Carried over: an Open Dental 25.3.48 database still has `InsBlueBookUcrFeePercent`, the 24.3 name this program reads |
| "Payment plans are not affected by the global lock date" | B-PAY 1 | Carried over, **converted**: Open Dental's `PayPlansIncludeInGlobalLock` says the opposite (1 = payment plans are included in the global lock date), so this program's box is ticked only when it is 0 |
| Perio "Recession" wording (24.4) | B-PERIO 1 | Carried over: `PerioRecessionInsteadOfGM` |
| Incomplete Procedure Notes report "include all procedures with no notes" default, and the two replication delay settings | B-SERVER 1 | The read delay after a write carries over from `ReplicationWriteReadDelayEnabled` and `ReplicationWriteReadDelayMS`. An Open Dental 25.3.48 database has no setting for the report default or for this program's look-back for signals (only `ReportsIncompleteProcsNoNotes`, `...Unsigned` and `...ExcludeCodes`, which carry over as before), so those two start at their defaults, as before |
| Blur the screen when switching modules | B-SHELL 1 | Carried over: `BlurModuleOnLoad` |
| Read-only wiki copy (if Open Dental 25.2 had a setting for it) | B-WIKI 5 | Open Dental 25.3.48 has no setting for it; the program's own setting starts off |
| Program links for Overjet, DTX Studio, DTX Studio Acquire and IAP | V-BRIDGE1 1 | Open Dental 25.3.48's rows are named `Overjet`, `DTXStudio`, `DTXStudioAcquire` and `IAP`, the names this program uses, so it reuses them with their settings and adds no second link |

The settings saved in release 0.0 under its own names move to Open Dental's names in the update (fork migration step 2026110731); an Open Dental database has none of them. Open Dental names for features this program left out (chat, Canadian RAMQ, Open Dental's hosted services, cloud, mass e-mail, Message-to-Pay, the Pearl timestamp and the like) are left alone; SWMAP lists each with the reason. The five settings of this program that Open Dental has no name for stay in runbook step 0.11.

**Answered (2026-11-07):** the owner provides a settings list (setting names, plus a few values) from an Open Dental database. The file stays out of the repository.

**2. [ADOPTION] Which Open Dental versions adoption accepts** (M2-02 1, M2-EF 1, V-BRIDGE2 5)
Adoption was first built and rehearsed for an Open Dental **25.3.48** database. For a database on 25.4 or later, three things would not map without extra conversion work: settings added in 25.4/26.1, eForm links to patient fields, and the Clerri and Clever One program links. **Answered (2026-11-07):** 25.3.48 is the version supported then. Since then 26.2 databases are adopted too (item 13).

**3. [ADOPTION] Blockout permissions** (M2-02 2)
26.1 splits "edit blockouts" into Add, Delete and Edit. **Today:** at adoption, every user group that can edit blockouts also gets Blockout Add and Blockout Delete, so nobody loses access. An administrator can narrow this afterwards. Please confirm.

**4. [ADOPTION] The Insurance History setup moves into code groups** (M2-HIST 3, 5)
**Today:** at adoption, the ten Insurance History code boxes in Preferences are moved into code groups. Each matching code group is marked "Show In History" and gets the codes from those boxes. Where no matching group exists, a new one is created. The old settings are kept, not deleted.
- (M2-HIST 3) Each new group is given the standard category it stands for (for example Exam), so sheet fields such as "date of last exam" start finding it. Confirm, or create the groups without a category?
- (Combined review) The codes from the old boxes are added to the matching **frequency** code group, which also widens that group's frequency limitation in insurance estimates (for example, more codes count toward "2 exams per year"). Keep that, or put them in a separate group that only feeds Insurance History? **Today:** added to the frequency group; the step's log lists the added codes but does not mention the estimate effect.
- (M2-HIST 5) A box that was blank used to show a "Not Set" row. After adoption that category has no row until a group is marked "Show In History". Acceptable?

**Answered (2026-11-07):** the existing frequency-limit code groups stay **unchanged**; the codes of the old Insurance History settings go into a code group used only for Insurance History (Show In History; not in frequency or age limits). Built in the step itself (level 2026110104, which no office database ran): one new group per category with codes ("Bitewing History", "Exam History", ...), with no fixed category and in no benefit grid; no existing group changes; the step's log, the adoption preview and the rehearsal say so (`docs/port-notes/M2-HIST.md`, "Owner decision of 2026-11-07"). That also settles M2-HIST 3 (the new groups carry no category); M2-HIST 5 stays as built.

**5. [ADOPTION] One-time "Do Not Bill to Insurance" fill** (M2-EST, rule 4 and question 5)
**Today:** this step is written and tested but switched off, so it does nothing. If turned on, it would find procedures where staff unchecked "bill insurance" on every estimate (treatment-planned or completed, not yet on a claim) and mark the procedure itself "Do Not Bill to Ins". Without it, if one of those estimates is rebuilt later (for example after a plan change), it goes back to billing insurance.
- Should it run at adoption? Turning it on also needs work in the adoption checking tools.
- (M2-EST 5) If yes: with the setting "exclusions mark Do Not Bill" on, the step skips estimates of plans that have exclusions, because the program already marks those automatically and they cannot be told apart from a staff choice. Acceptable?

**6. [ADOPTION] The DentalXChange Patient Credit Score link** (B-SHELL 5)
This vendor service was discontinued. **Today:** adoption turns the link off and removes its toolbar buttons, even on an adopted Open Dental database (in case Open Dental's own update left them). Acceptable?

**7. [ADOPTION] The new UDS+ report** (M2-UDS 4)
**Today:** adoption adds the UDS+ report to the report list right after "FQHC Dental Sealant Measure". It is visible unless that report is hidden, and the groups that can run the sealant report also get permission for it. Should an office that is not an FQHC see it at all?

**8. [ADOPTION] The Denti-Cal DC217_2019 claim form** (M2-CLAIMFORM 1)
**Today:** the form is not added automatically. Staff can add it from Setup, Claim Forms (internal list, Copy). Should adoption add it to the office's claim forms? This only matters if the office bills Medi-Cal.

**9. [ADOPTION] Payment plan version** (B-PAY 2)
Which payment plan version does an adopted database hold? If Open Dental's 25.1 update forced the newer "Age Credits and Debits" mode, should the program do the same for databases that never had that update? **Answered (2026-11-07, with item 1):** an Open Dental 25.3.48 database has `PayPlansVersion`, the name this program reads, so its payment plan version carries over unchanged. Nothing converts it, on an adopted database or on a database from 24.3.

**10. [ADOPTION] Automatic recurring and repeating charges** (M2-RECUR 5)
The program has no automatic runner for recurring card charges or repeating charges, because the Open Dental background service was removed. The "automated" settings are still shown, but nothing runs them. **Today:** staff must run the charges by hand. With backdating off, the Repeating Charges tool must be run on each billing date (with backdating on, the default, a late run posts the missed dates). Do you want a scheduled runner on an office computer? **Answered (2026-11-07):** not now: nothing to build.

**11. [ADOPTION] Checks of the new database structure** (M2-01 1, 2, 6)
- (M2-01 1) Parts of the 26.1 structure (required fields, defaults, indexes) are worked out from Open Dental's published documents. Is a structure-only copy (no data) of any real Open Dental 26.1 database available to confirm them? **Today:** they stay worked out from the documents.
- (M2-01 2) The claim payment note becomes a long text field. Empty (blank database) notes become blank text, and the field can never be empty in the database sense. Fine, or should empty be allowed? **Today:** never empty.
- (M2-01 6) Fixes Open Dental made after 26.1.0 (26.1.x) have no published document. Should someone check the 26.2 change document for them before adoption? **Today:** not checked.

**12. [ADOPTION] A patient portal column** (ADOPT-PORTAL-EMAIL, 2026-11-25). **Decided (2026-11-25):** adoption **keeps**
`patient._portal_active_email` and its unique key `portal_active_email_uniq` as they are. This replaces the earlier decision (M1, 2026-10-18) to
drop them. A patient portal relies on them for sign-in: one active patient per e-mail address. The schema check allows them only
with the exact expected definitions. Until a proper setting exists, saving a second active patient with an address already in use stops
with MariaDB's duplicate-key error. The setting, "each active patient has a different e-mail address", is on the roadmap ("Not scheduled
yet").

**13. [ADOPTION] Adopting an Open Dental 26.2 database** (ADOPT-262, 2026-11-26). **Decided (2026-11-26):** "you can treat Open Dental's
published documents as the schema. You can just treat it as the real dump". The 26.2.0 reference built from Open Dental's published 26.2
database documents is the schema an Open Dental 26.2 database has; no dump of a real one is needed. Adoption accepts any 26.2.x database
whose schema equals it exactly.

**14. Open Dental's name in the program's own text** (ATTRIB-TRIM, 2026-11-26). **Decided (2026-11-26):** "remove od reference in SharedAssemblyInfo.cs and else where", then "Trim to the minimum" after being told the GPL needs Open Dental's copyright notices kept. Open Dental is credited once in each place its licence needs it: the copyright line of the program's files (the program's copyright first, Open Dental's as "Portions copyright"), `NOTICE` (also on the setup's information page), the About box's attribution, the source files' own headers and the project site's footer. The README and the setup text point to `NOTICE` instead of repeating it, and the About box's second copyright line is the program's own.

**15. Third-party content in the new database file** (INITSQL-COPYRIGHT, 2026-11-26). **Decided (2026-11-26):** "db/init/new-database.sql
shouldn't have any copyright materials." The generator removes what belongs to others: the ICD-9-CM code titles (15,651 rows of `icd9`; the
tables of every medical code system stay, empty), the vendor logos on six program link buttons, and, as before (INIT-SQL), any ADA CDT
descriptor (CDT-style codes are named `Procedure Dxxxx`). Open Dental's own default texts (message templates, definitions, program link notes,
the signal sounds, report and query rows) are GPL-licensed with the program and stay; the open questions of
[INITSQL-COPYRIGHT](../port-notes/INITSQL-COPYRIGHT.md#owner-questions) ask about the ones worth a look. **Answered (2026-11-26):** "1-3, no
rewrite": the signal sounds stay, Open Dental's texts are not rewritten, and there is no ICD-9 import. The CDT-style codes stay (with neutral
names): the owner asked whether they came from the office's database; they come from Open Dental's public seed dump, so "Stop it, keep the
codes". "make the password blank": every program link password property starts empty (3 rows had encrypted defaults from the seed dump).

---

## Insurance and estimates

- (B-INSH 1) Insurance History: when both dates in a category are already completed procedures, should staff still be able to add a newer "existing other" date, for example with an "Add date" button? **Today:** completed dates can't be changed and nothing can be added (Open Dental 25.2 behaviour).
- (B-INSH 3) Edit Benefit: please confirm which boxes each benefit type should allow, especially quantity and qualifier on per-visit copayments, and an amount on copayments. **Today:** both are allowed, as before.
- (M2-HIST 1) Insurance History labels for the four scaling quadrants: "Perio Scaling UL" and so on for the standard scaling group, and the group's own name for any other four-quadrant group. Or always the group name? **Today:** as just described.
- (M2-HIST 2) A hidden code group that is marked "Show In History" keeps its Insurance History row, and a note says so when it is hidden. Confirm? (The spec contradicts itself.)
- (M2-HIST 4) Should eligibility responses that mention FLUORIDE or SEALANTS fill the Fluoride and Sealant history rows? **Today:** they match only by procedure code. (Sealant history without a tooth is of little use.)
- (M2-HIST 6) Eligibility lines that match no history row are only written to a detailed log. Should the eligibility request in Edit Insurance Plan tell the user which lines were skipped? **Today:** no message.
- (M2-HIST 7) A fix: dates in eligibility responses were all read as January. They are now read correctly, so imports write different (correct) dates than before. Confirm.
- (M2-HIST, phase B) Reset Code Groups gives the seven standard history categories their Insurance History rows (first default code as the history code, scaling with four quadrant rows). Keep? **Today:** yes (our choice; Open Dental's defaults are not public).
- (B-PROC 3) Reset Code Groups: groups still used by benefits that match no default are kept as hidden groups, so benefits and estimates keep working, instead of being deleted. Keep? **Today:** kept hidden, and the reset runs only after the user accepts.
- (M2-EST 2) Treatment Plan estimates for scheduled procedures use the patient's age on the appointment date. Should unscheduled procedures follow the plan's date picker too? **Today:** they use today's age.
- (M2-EST 3) Should fees of scheduled procedures also follow the appointment date (dated fee schedules), as their estimates now do? **Today:** no.
- (M2-EST 4) In the Treatment Plan module there is no estimate when coverage ended before the appointment. Should Chart and Appointment estimates do the same? And should a coverage start date after the appointment also mean no estimate? **Today:** Treatment Plan module only, end date only.
- (M2-EST 6) Should the "Estimated as of (date)" line in the treatment plan description stay, or become an optional "Est. Date" column? **Today:** a description line (when Show Max/Deductions is on).
- (M2-CARRIER 1) Carriers that require preauthorization: **today** "[PreAuth]" shows in red on the treatment plan description, and the carrier's appointment color is a highlight behind the appointment tag. Is that the look you want?
- (M2-CARRIER 2) A procedure marked Do Not Bill to Ins for a plan gets no [PreAuth] flag for that plan. Or show it anyway? **Today:** no flag.
- (M2-CARRIER 4) When both primary and secondary want a preauthorization, should each plan get one (primary first), or only the primary? **Today:** one per plan.
- (M2-CARRIER, phase B) Procedures added through the Treatment Plan "Add Procs" window get only the [PreAuth] marker, without the reminder that charting shows. Enough? **Today:** marker only.
- (M2-INSPLAN 1) The redesigned Edit Insurance Plan window fits a 1366x768 screen at 100% scaling. Is that the smallest screen in the office? A 1920x1080 screen at 150% does not fit without scrolling (the old window didn't either).
- (M2-INSPLAN 2) The window's layout is our own design. Please check it on screen.
- (M2-INSPLAN 3) The audit text for deleting a plan now includes the plan number. Confirm.
- (M2-INSPLAN 4) A few plan drops write no audit entry (Trojan import, clone sync, a sheet import replacing a plan). Should they? **Today:** not logged, as before.
- (M2-INSPLAN 5) The empty "Import Benefits" group is hidden when neither Trojan nor IAP is turned on. Confirm.
- (M2-INSV 1) Insurance Verification List: are the "Min/Max days until appointment" labels and their layout (Min above Max) fine?
- (M2-INSV 2) Should setup have a default for Min? **Today:** Min starts at 0 each time; Max comes from the existing setup.
- (M2-INSV 4) Auto-unassign after 30 days counts whole calendar days. Should it be exactly 30x24 hours now that the time is stored? **Today:** whole days.
- (M2-INSV 5) Status Date is blank for rows never assigned (the old program showed 1/1/0001). Keep?
- (M2-TERM 2) Blue Book: the grid row says "Standard provider fee", but the double-click message still says "Provider Fee". Change the message to match? **Today:** they differ.
- (M2-TERM 3) Three preference check boxes now say "(no write-offs)" instead of "(zero out write-offs)" so the text fits. Acceptable, or widen the boxes?

---

## Claims and ERA

- (B-CLAIM 2) Medical EOB prompt (off by default): when a medical claim is received, the program asks about attaching its EOB to the patient's unsent primary dental claims. Is that the right reading? The spec allows two others.
- (B-CLAIM 3) Attaching the medical EOB also ticks the claim's EOB paperwork box. Keep, or leave it to staff? **Today:** ticked automatically.
- (B-CLAIM 4) Audit entries for overrides on received claim procedures are filed under "Claim Procedure Received Edit", which can't be picked in the Audit Trail's filter. Add it to the filter, or file them all under "Proc Edit"? **Today:** as in 24.3.
- (B-CLAIM 5) Should overrides that the program recalculates by itself (ortho cases) also be logged? **Today:** no.
- (B-CLAIM 6, see also the M2-CLAIMRCV integration notes) When later claims are recalculated automatically after a primary claim is received, their saved attachments (X-rays, the medical EOB) can be deleted if the claim was loaded without them. M2-CLAIMRCV made this reach tertiary claims too. **Today:** unchanged from 24.3. The developers see this as a defect with a one-line fix. May they fix it?
- (B-ERA 2) Auto split: a line that has a listed denial code but still carries an insurance payment is never split off. Instead the claim is held back with a reason. Should such lines be split too?
- (B-ERA 3) The claim split off by the auto split is Unsent. Or should it keep the original's status, like a manual split? **Today:** Unsent (as the spec says).
- (B-ERA 4) Are the three extra ERA columns (Subscriber ID, Allowed, Matched Claim) useful, or should only the 24.3 set be offered? **Today:** offered.
- (B-ERA 5) Should the manual Split Claim button also write the audit entry? **Today:** only the automatic split does.
- (M2-ERA 2) When a claim payment is deleted, the link between its claim procedures and the ERA claim is kept (the spec says to clear it). Confirm.
- **[ADOPTION]** (M2-ERA 3) Automatic ERA processing now holds back a claim whose payment came from another ERA with the same trace number and payer (a duplicate import). Keep this, or post such claims as before? **Today:** held back.
- **[ADOPTION]** (M2-CLAIMRCV 1 and the phase B extra) After a claim is received, the prompt offers the claim of "the next insurance that has a claim, not yet received, for those procedures", not strictly the next plan in order. When all plans are still on the patient, plan order decides. For example, with medical first, then dental primary, then secondary: receiving the medical claim (with the medical-to-primary prompt off) now offers the dental primary claim, where 24.3 offered the secondary. Confirm.
- (M2-CLAIMRCV 2) Claims on Hold or In Process are recalculated, but the prompt never changes, sends or prints them. Confirm.
- (M2-CLAIMRCV 3) If a claim the prompt sent is then received automatically, should another prompt follow for the insurance after it? **Today:** no, as in 24.3.
- (M2-CLAIMFORM 2) Please print a test claim on DC-217 (10/19) stock and report any shift. If you can supply the handbook's section 6 PDF (it is public), the positions can be checked against it.
- (M2-CLAIMFORM 3) Denti-Cal form, arch and quadrant: should they print as area codes (01, 10, ...) or as letters (UA/LA, UR/UL/LL/LR)? **Today:** area codes.
- (M2-CLAIMFORM 4) Boxes not printed on the Denti-Cal form: share of cost, other-coverage amount, a separate billing-provider signature date, TAR/NOA control numbers. Are any needed?
- (CLAIM-DCM 1) An existing bug, not changed: in the claim attachment picker (`FormImageSelectClaimAttach.SaveAttachment`), a non-DICOM image with crop, rotation, flip or windowing set, on a local A to Z folder, gets a claim attachment row but no file. The branch looks inverted (it renders only for cloud storage). DICOM does not go through it. Fix it in a follow-up? **Answered (2026-11-07): fixed.** The edited image is always written where the attachment points, for a local images folder and cloud storage alike (`docs/port-notes/CLAIM-DCM.md`, section 6).
- (CLAIM-DCM 2) Edit Claim's copy of an X-ray: JPEG (quality 100) or PNG (lossless, larger)? CDAnet converts it to JPEG anyway. **Today:** JPEG.
- (CLAIM-DCM 3) Should the DentalXChange picker default the image type to X-Rays for a DICOM radiograph? **Today:** the user always picks the type.
- (CLAIM-DCM 4) CDAnet allows DICOM (`DIC`) attachments, but a DICOM file is never sent, so CDAnet gets the JPEG copy. Confirm.
- (CLAIM-DCM 6) Should Edit Claim's DICOM copy include the drawings? **Today:** no Edit Claim copy does.
- (BIN-B 4) BCBS Georgia dial-up claims: does any office still use them? If not, the clearinghouse path and `TerminalConnector` can go. **Today:** kept, on `SerialPort`, not tested with a modem. **Answered (2026-11-08):** cut in the clean-up stage of the .NET 10 move. (Corrected the same day to kept and ported; **cut on 2026-11-28**, see the last section.)

**Clearinghouses**
- (V-EDS 1) Can the office get EDS's documentation and a test login for the checks EDS added for 26.1? **Today:** those checks stay off.
- (V-EDS 2) Should the online check also run when the EDS attachment service is off? **Today:** no.
- (V-EDS 3) Add an "Update EDS payer list" action? **Today:** nothing loads the list, so the payer-list checks rarely have anything to compare with.
- (V-EDS 4) A blank or too-short payer ID: should it be a warning, or an error that stops the claim (and blocks attachments, and can make claim creation refuse the claim)? **Today:** a warning; the claim goes out with the paper-claim ID 06126, as before.
- (V-EDS 5) Should the last check result be kept after the program restarts? **Today:** no.
- (V-EDS 6) In Send Claims, should Close still send the claims without problems (the XConnect rule), or cancel the whole send? **Today:** it sends them.
- (V-EDS 7) Narratives: which procedures need one is not public. Options: the office keeps its own list, or the program remembers EDS's answers per payer and code, or it stays as it is. **Today:** it only repeats EDS's last answer for the claim, and never fires when the attachment service is off.
- (V-DXC2 1) What is DentalXChange's real size limit for PDF attachments? **Today:** 10 MB.
- (V-DXC2 2) Should PDFs that have only an owner password (they open without one) be allowed? **Today:** refused.
- (V-DXC2 3) Is the Send File button in Select Image wanted, or should PDFs from disk go into the patient's images first and be sent from there? **Today:** the button is there.

---

## Billing, payments and statements

- (B-ACCT 3) Ortho Case window: two long instruction texts were removed and the window made smaller. Please check it on screen.
- (B-ACCT 5) Sales tax: should the sales-tax procedure be excluded from discount plans? Should procedures on an ortho case be refused, as the adjustment method refuses them? **Today:** a discount plan can apply to it, and ortho-case procedures are taxed with the procedure method.
- (B-PAY 3) On your current Open Dental 25.3, please check how payment splits attach to payment plans in these cases: a split from another family when the plan's guarantor is in the paying family, plans that include the procedure or adjustment as production, and the confirmation for closed plans. **Today:** all are allowed (our reading).
- (B-PAY 4) Should a "Payment Plan Prepay" split also attach to old-style patient payment plans? **Today:** only to dynamic plans, because only those apply prepayments.
- (B-PRINT 2) Statement inserter barcode: can the office's folding/inserting machine read a Code 39 barcode with sequence, page, page count and end-of-set? Or does it need another format? Is the top-right margin a usable spot for its scanner?
- (B-PRINT 3) Should the statement e-mail subject also carry the patient's last name? **Today:** only the attachment name does.
- (M2-ADJ 1) Percentage adjustments that land on exactly half a cent: round away from zero, or to the nearest even cent? **Today:** away from zero.
- (M2-ADJ 2) Should a type's default percentage also apply when the procedure is attached after an amount was already typed? **Today:** only when the amount is zero.
- (M2-ADJ 3) Show the default percentage as a column in Definitions, Adj Types? **Today:** not shown.
- (M2-ADJ 4) Should Add Multiple Adjustments also limit percentages to 0 to 1000 with two decimals, as Edit Adjustment does? **Today:** no limit there.
- (M2-ADJ 5) Hide the Default % box for discount-plan adjustment types? **Today:** shown.
- (M2-PAYW 1) With the income-transfer limit turned on (off by default): money that older transfers moved from insurance or adjustments into unearned now counts as patient money. Acceptable, or exclude transferred money too (which would block reallocating any transferred payment)?
- (M2-PAYW 2) The Payment window's automatic Transfer button is not limited by that setting. Confirm.
- (M2-PAYW 3) When the Payment window is opened from an invoice, should that invoice be picked already? **Today:** nothing is picked.
- (M2-PAYW 4) The invoice drop-down shows each invoice's full total. Show what is still owed instead? **Today:** the full total.
- (M2-RECUR 1) The failure e-mail for recurring charges (off by default) goes only for card declines, not for office setup problems or no answer from the processor. Should those e-mail the patient too? **Today:** declines only.
- (M2-RECUR, phase B) Please confirm which processor answers count as card declines. **Today:** EdgeExpress/XWeb codes 001, 009 and 010; an X-Charge result containing DECLINE; a PayConnect 4xx answer other than 408, 409 and 429, or a status of Declined.
- (M2-RECUR 2) The same card is not e-mailed again for 7 days. Is that right, or should it follow the office's retry schedule?
- (M2-RECUR 3) Should the failure e-mail have its own on/off and template per clinic? **Today:** one for the office.
- (M2-RECUR 4) The Repeating Charges tool has never checked lock dates. Should it start refusing dates before a lock date? That would change things for offices that keep backdating on. **Today:** no check.
- (M2-RECUR 6, affects payment records) When PayConnect 2 answers a recurring sale with "success" but a status of Declined, the charge is recorded as paid and no failure e-mail goes out. Should the recurring run treat that as a decline? **Answered (2026-11-07): yes; fixed.** A PayConnect 2 sale, authorization or terminal charge answered with any status that is not an approval is a decline everywhere it is recorded: the recurring run marks it declined (with the $0 record payment every decline gets, never a payment of the amount) and e-mails the patient for a Declined status like other declines, and the payment window records it as declined. The other processors' recurring paths were checked: none records a decline as paid.
- (M2-DUN 1) To decide whether a statement e-mail is plain or HTML, the program matches the statement's message to the dunning message it came from. Acceptable? The alternative needs a field 26.1 does not have.
- (M2-DUN 2) Should HTML e-mails (statements and all others) also carry a plain-text version? **Today:** HTML only, as before. This would be its own small change.
- (M2-DUN 3) If an HTML statement body cannot be converted, should that patient be skipped in billing with an error? **Today:** it is sent as plain text.
- (M2-SDV 1) New statements made in the Account module start in whatever view the grid is in. Or should they always start in the regular view unless Statement Options says otherwise? **Today:** the grid's view.
- (M2-SDV 2) Statement lines for credits keep the report wording ("PatPay- Check", "InsPay- ...", "W/O- ..."). Use friendlier wording for patients? **Today:** report wording.
- (M2-SDV 3) The Service Date View has no plain "Balance" (charges less credits) column, only the patient-portion balance. Add one? **Today:** none.
- (M2-SDV 4) Date ranges in the Service Date View filter by date of service, with a balance forward (credits travel with their service). Or should a statement list the transactions dated in the range, as the regular view does? **Today:** by date of service.
- (M2-SDV 6) Should the Billing default for the Service Date View also be kept per clinic, like the other Billing defaults? **Today:** one setting.
- (M2-SDV 7) Electronic statements stay in the regular layout. Acceptable?

---

## Clinical, chart and treatment plans

- (B-TP 1) The Treatment Plan module's Add Procs button needs the Chart Module permission. Or should it need no extra permission, or Edit Treatment Plan instead? **Today:** Chart Module.
- (B-TP 2) Should the Chart's procedure buttons (including the auto-code buttons) also appear in Add Procs? **Today:** only Quick Buttons.
- (B-TP 3) Should the priority default to the one selected in the module's side list? **Today:** no priority.
- (B-TP 4) Add Procs refuses surface letters that don't fit the tooth, instead of silently dropping them as the Chart does. Keep?
- (B-PROC 2) Which licensed CDT file does a practice import (for example the ADA's spreadsheet export)? If its column names differ from the ones the program knows, they can be added. **Answered (2026-11-07):** the ADA's own file; its header row alone is enough to add the names.
- (B-PROC 4) Should the D Codes import keep overwriting descriptions the office edited, as Open Dental does, or update only blank descriptions? **Today:** it overwrites them.
- (B-PERIO 2) With the Recession wording on, the "Ging Marg +" check box reads "Recession +", although it enters overgrown-gum values. Keep, or leave it "Ging Marg +"? **Today:** "Recession +".
- (B-PERIO 3) Is the "auto Att Ging" row in the right place, between Ging Marg and MGJ? Or should it go on the other side of MGJ, next to the probing rows?
- (B-MED 1) Converting a patient-entered "Other" allergy or problem: the "Other" entry is pointed to the chosen definition and set inactive. Or leave it as an inactive "Other" row? **Today:** pointed and set inactive.
- (B-MED 2) In the Medical window's right-click convert, is a Yes/No question about keeping the typed text fine, or should it open the edit window? **Today:** Yes/No question.
- (B-MED 3) Medication search by RxNorm code: should a partial code (the first digits) match, or only the exact code? **Today:** the first digits match.
- (M2-MED 1) A problem merge only counts the sheet and eForm fields that name the discarded problem and asks the office to edit them. Should it rewrite them instead?
- (M2-MED 2) When the discarded problem is the one set as "Problems indicate none", the setting moves to the kept problem. Right, or should the merge refuse?
- (M2-MED 3) Should the allergy merge also ask which allergy to keep, as the problem merge now does? **Today:** no.
- (M2-MED 4) The Database Maintenance check reuses a hidden "UNKNOWN ALLERGY" entry when it is the only one. Should it unhide it?
- (M2-NOTES 1) Procedure notes with two signatures: each signature is tied to its own signer. Or should the second be tied to the first signature exactly (then changing the first box's user would clear the second)? **Today:** each to its own signer.
- (M2-NOTES 2) Who may edit a note signed by two people? **Today:** only a user with Group Note Edit Signed. Should either signer be allowed (which clears the other's signature, with an alert)?
- (M2-NOTES 3) The merge question appears on any save that writes a new note version, not only when the text changed. Keep? Asking only on text changes could put older text back over newer text. Another option: don't save a new version when only line breaks differ, which would also stop the duplicate versions the old program writes.
- (B-SHELL 3) Ortho chart: should the edit lock be released after a period of no activity? **Today:** no.
- (B-SHELL 4) Ortho chart: a forced or automatic log-off saves open ortho charts without asking, as 24.3 did on automatic shutdown. Wanted, or should unsaved edits be thrown away? **Today:** saved.
- (M2-SHELL 3) Family module Gender row: it now shows the same text as the new Chart row (blank instead of "Unknown"). Keep, or bring the old text back?
- (M2-MISC 1) Automation "clinic mismatch" on Procedure Complete also looks at other procedures completed earlier the same day. Should only the procedures just completed be checked (a one-line change in four places)? **Today:** the whole day's procedures.
- (M2-MISC 2) A procedure with no clinic on a patient who has a clinic counts as a mismatch. Right? **Today:** yes.
- (BIN-A 2) The business layer's tooth chart image (the treatment plan and perio PDFs of the API and mobile paths, which v0.0 does not ship) is a plain "Tooth chart image not available" picture since Sparks3D went. Acceptable for v0.0, or draw it another way (for example a 2D renderer in the business layer)? The program's own sheets and printouts draw the chart as before.
- (BIN-A 3) Free text and ortho hardware on the tooth chart: only Sparks3D drew them. Hide the Draw tab's text controls (Add, Move Text) and the ortho hardware drawing, or keep them (saved but not drawn)? **Today:** kept. **Answered by the chart track (TC-5, TC-6; every computer's chart since TC-8):** kept and drawn. The WPF chart draws free text (moved with Move Text, recoloured with Change Color, both saved) and the orthodontic hardware (brackets, wires and elastics, and ortho mode), as Open Dental does; no control is hidden.

---

## Scheduling, staff and time cards

- (B-APPT 2) "Provider time bars on operatory background" (25.2): **today** each operatory column is tinted where the provider is scheduled. Or should the far-left provider bar's time be drawn on the operatory background instead?
- (B-APPT 3) Reopening a completed task while the appointment already has an open task: keep it silent, or warn in Task Edit? **Today:** silent.
- (B-APPT 4) Should the far-left provider columns also use the secondary color setting? **Today:** no.
- (B-APPT 5) Is the toolbar the right place for "Wait Rm", and is remembering its window position per Windows user on each computer right? **Today:** both as described.
- (M2-APPT 1) Right-click Cut of a blockout needs Blockout Delete only. Or Delete and Add? **Today:** Delete only.
- (M2-APPT 2) Should the Family Recall toolbar button also follow "Make Recall automatically searches for openings"? **Today:** only "Recall for Family" in Other Appointments follows it.
- (M2-APPT 3) Replacing overlapping blockouts when pasting or editing now needs Blockout Delete (or Blockouts Flagged) for the replaced ones. Keep?
- (M2-APPT 4) Keep the extra audit entry under Blockout Delete when the Cut-Copy-Paste window pastes with Replace Existing?
- (B-TASK 1) Task filter: Clinic A (or Region 1) still shows tasks with no clinic, as before, so "Unassigned" is only useful on its own. Or should no-clinic tasks show only when Unassigned is picked? That would change what every default filter shows. **Today:** shown.
- (B-TASK 2) With the Region default filter and a clinic that has no region, should the list default to Region: Unassigned? **Today:** no region filter.
- (B-TIME 1) Should the Decimal/Colon choice in the Time Card window also change the time card grid itself? **Today:** totals only.
- (B-TIME 2) Should Reports To also list the supervisor themselves, or people who report to them indirectly? **Today:** direct reports only.
- (B-TIME 4) Should Manage Time Cards get the Reports To filter, and print with the new single-format totals row? **Today:** no.
- (M2-EMP 1) While a clock-out time is in the future, should the status read "Working" instead of "Manual Entry"? **Today:** "Manual Entry".
- (M2-EMP 2) A clock-out on a later day spans two dates, which Calc Daily reports as an error. Acceptable, or limit future clock-outs to later today plus overnight shifts? **Today:** later days are allowed.
- (M2-EMP 3) Should every clock-event edit be logged with old and new times? **Today:** only future clock-outs.
- (M2-EMP 4) Should the Employees list search also match job titles? **Today:** no.
- (M2-EMP 5) Printed time card with clinics: should the Clinic column give up room so a long later-day date always prints in full? **Today:** there, only the time may fit.

---

## Forms, sheets and printing

- (B-EF 1) Forms that eClipboard and Web Forms left in the office data show as "Waiting for patient" and "Submitted online" (not the spec's "In eClipboard" and "Web form", since those services are gone). Acceptable?
- (B-EF 2) Should scanned form documents show under the Sheets filter, or only under Both? **Today:** Sheets.
- (B-EF 3) An eForm with no status: show "None", or a blank cell? **Today:** "None".
- (B-EF 4) Forms imported before adoption (including by Open Dental 25.3) don't show as Imported. If an Open Dental database shows that its import audit entries carry the form's number, they can be counted too (the same database look as Adoption item 1). **Answered (2026-11-07, with Adoption item 1):** setting names do not show audit entries, so adoption converts none: the audit trail is copied as it is. Patient Forms shows an eForm as Imported when an `EFormImport` audit entry carries its number and says "imported", the test it applies to its own entries; an Open Dental entry written that way counts, and an eForm without such an entry shows its status.
- (B-EF 6) When radio button items are renamed, should the conditional fields that depend on them be updated too (the Ins Pick editor already does this)? **Today:** no.
- (M2-EF 2) In the import window, should a blank answer clear a stored patient field by default? **Today:** unchecked (not cleared).
- (M2-EF 3) Should patient fields be allowed as Auto Import fields? **Today:** no.
- (M2-EF 4) The Submitted box shows in Fill Sheet only for patient forms, medical histories and consents. Other sheet types too?
- (M2-SHEETS 1) Right-to-left text (Hebrew, Arabic) in a left-aligned field stays on the left, as designed. Or treat "left" as "start" so it sits at the right edge? **Today:** stays left.
- (M2-SHEETS 2) Right-to-left, Indic and Chinese/Japanese text in sheet PDFs is a picture (it can't be searched or copied) until the PDF library is replaced. Acceptable?
- (M2-SHEETS 3) The duplicate-field warning also covers output fields (patient name, date), which are often placed twice on purpose, so every such add asks. Keep?
- (M2-SHEETS 4) The language list adds the native name for non-Latin languages ("Russian (русский)"). Keep, or English only as before?
- (B-PRINT 4) Kiosk-filled sheets are copied to Imaging when the patient saves them at the kiosk. Acceptable, and can every kiosk computer reach the image folder? A copy that fails is only noted in the audit trail. Waiting for staff review instead would need a new field.
- (B-PRINT 5) Print Options appears when a print situation has Prompt on, and from every print preview's Print button. Should it also appear for prints that go straight to the printer?
- (B-PRINT 6) Should the remembered print choices be cleared at log-off? **Today:** kept until the program closes.
- (M2-MISC 4) Is the Print Options wording right: "From Statements setting", "Last used this session (...)", "Chosen in this window (...)", "Status: Offline"?

---

## Imaging

- (B-IMG 1) Should "Copy without drawings" also be added to the old Images module, if any computer still uses it? **Today:** new module only. **Settled (2026-11-08) by the removal:** the old Images module and its option ("Use old Imaging module interface, pre 2020") are removed in the clean-up stage of the .NET 10 move (S0-6), so every computer uses the current module, which has "Copy without drawings". A database with the option on gets the current module; the setting stays stored but is no longer read.
- (B-IMG 2) Audit text: "... copied to clipboard without drawings". Fine, or should both copy commands log the same text?
- (B-IMG 3) Please read the scanning setup Details message once and say whether the wording fits the office.
- (M2-IMG 1) The "allow PDF JavaScript" setting covers PDFs in the Imaging module only. Should it, or a second setting, also cover PDFs shown in eForms, statements and sheets?
- (M2-IMG 2) True 16-bit X-ray images still open with the full range, without automatic brightness windowing. Should they get the same automatic windowing as 12-bit images? That needs a real 16-bit sensor sample to tune.
- (M2-IMG 3) 12-bit images whose stored windowing is the import fallback (4095) now show the full range instead of an almost black picture. This only changes images that were unreadable before. Confirm.
- (TWAIN-W 2) Should the windowing slider show a legacy stored value above 255 the way the picture now reads it (divided by 16)? That is a change in `ControlImageDisplay`. **Today:** the picture reads 256 to 4094 on the 12-bit scale, while the slider shows any stored value above 255 as 255.
- (TWAIN-W 3) Should the 12-bit import store 255 instead of 4095 when it finds no edge, so new rows are on the 0-255 scale? They look the same either way. **Today:** 4095.
- (TWAIN-W 4) Who runs TWAIN-W's read-only query on the clinic database before the display change ships, and should staff be told about the two groups of images whose display changes?
- (TWAIN-W 5) An unreadable `.dcm` dropped into a patient's folder is now attached without windowing, instead of stopping the folder scan with an error. Confirm.
- (CLAIM-DCM 5) A document whose name ends in `.DCM` (upper case) is imported as DICOM, and claims accept it, but the Imaging module does not show it as DICOM (its display path tests `EndsWith(".dcm")`). Should the display path accept any case too?

---

## Imaging capture (native X-ray and camera capture)

The questions about the new capture work (the capture session, unassigned captures, 16-bit X-rays, the camera, mount templates) are in their own list, [imaging-capture-owner-questions.md](imaging-capture-owner-questions.md). The ones marked [BEFORE PATIENT USE] must be settled before the capture session is turned on for patients. Settled since that list was written: 16-bit is the default once a computer's sensor passes Test capture (until then that computer captures 8-bit), and a 16-bit X-ray that cannot go back into its own slot is filed as an 8-bit copy with the 16-bit original kept. Answered on 2026-11-07 (that list, "Answered on 2026-11-07"): counsel reviewed the capture's regulatory position with no changes; the capture session is on by default for new installs; 16 bits stay the default; patient use waits for the phantom comparison; the sensor is a Twain Radiograph device only.

**First clinic run (OP1, 2026-11-22; test build 1f46c8deâ¦bf31 from main 127cc2bdf, local MariaDB, made-up patient).** The 64-bit route works with the real k-Sensor: KPTwain 1.2 64-bit opened through the setup's TWAINDSM.dll 2.5.1.0, and Test capture passed (16-bit, polarity and byte order right, metadata through). Launch check 6 is not passed yet: no verification record was written, because the run sheet (W:\OpenPMS\INSTRUCTIONS.md) did not say to click **Write verification record**, so Acquire saved 8-bit ("no Test capture record"). The run sheet is corrected; the next visit repeats Test capture with the record, then Acquire, which should save 16-bit. Follow-ups:
  - **Code signing (needs the owner).** Windows 11 Smart App Control, on by default on new PCs, blocks the unsigned build (DataConnectionBase.dll; the connection tool exited -532462766), and turning it off cannot be undone without a reset. Office PCs with it on cannot run an unsigned release. **Question:** get a code-signing certificate or a signing service for the setup and the program's files before a release? Recommended: yes. **Answered 2026-12-13:** SignPath Foundation's free open-source signing, applied for once the project has built the reputation it asks for; until then releases stay unsigned ([Code signing through SignPath Foundation](#code-signing-through-signpath-foundation-design-now-apply-after-reputation-2026-12-13)).
  - The Test capture window makes the record step easy to miss: it should say plainly after a passed test that no record is written until the button is clicked. Small fix, next imaging package.
  - MariaDB 13.0.2 was used (the run sheet said 10.11): the schema loaded and the program ran, but 10.11 stays the supported server; the run sheet now says so.
  - Main is still version 0.0, so a dry run carries v0.0's release notes (.NET Framework 4.8, 32-bit). The next test or release build gets version 0.1 and its own notes; the stale notes are off the share.
  - new-database.sql still has the "eClipboard" image category, a feature the fork excludes: scrub it in the init SQL (InitSqlScrub).

The review that put the capture work on main added these:
- **The capture design document.** The original names the clinic's vendor products and a private driver project, so main has a neutral edition, [imaging-capture-design.md](../specs/imaging-capture-design.md), with those names replaced by their role; the original stays in the private coordination notes. Is the neutral edition fine to keep in the public repository? **Today:** the neutral edition is on main.
- **Deleting an empty session mount.** When the capture session made a mount and saved nothing into it, the mount is deleted and logged under Image Create, as the design says. Log it under Image Delete instead, as the Imaging module does for an empty mount? **Today:** Image Create.
- **Patient names in local capture files.** Unassigned captures and the journal store their notes on the computer with the patient number. Should they also carry the patient's name (easier recovery), or only the number (less patient data on disk)? **Today:** patient number only.
- **Reassign.** Moving an unassigned capture to another patient needs Image Edit and a reason. Should it also need Image Create, since it adds an image to that patient's chart? **Today:** Image Edit only.

## Vendor integrations

- (V-BRIDGE1 3) Overjet: opening a patient directly needs parameter names from Overjet. Once known, ship a default template or leave it to the office? **Today:** left to the office.
- (V-BRIDGE1 4) DTX Studio: we need the DTXsync.exe command-line specification from DTX/Envista, including how Acquire differs. Ship default patient arguments or leave them to the office? **Today:** left to the office.
- (V-BRIDGE1 5) IAP: which sign-in address should the office enter? Should the IAP button also show when a plan is edited from the insurance plan list? **Today:** hidden there, as in 24.3.
- (V-BRIDGE2 1) Clerri: is a plain launch useful without the data sync? If yes, we need Clerri's dashboard address, and whether it takes the key and the patient number.
- (V-BRIDGE2 2) Clerri launches are logged to a file on the computer. Should they go to the security log instead? **Today:** local file.
- (V-BRIDGE2 3) Clever One: please confirm the hand-off file with VATECH (file name, folder, fields). The default folder is under Program Files, which ordinary users often can't write to.
- (V-BRIDGE2 4) Trophy (Enhanced): should we build the Chart Number option and the Carestream Imaging 8 setup (blank path) from the current public page? **Today:** not built.
- (V-GP 1) Will Global Payments give the office Cloud Integration access with its own App ID and App Key, or only through a partner such as Open Dental? If only through a partner, V2 stays set up but turned off, like EdgeExpress.
- (V-GP 2) Please ask Global Payments (sandbox) how a terminal sale returns a reusable card, and for the full list of device statuses and a declined/cancelled answer, so our reading of them can be confirmed.
- (V-GP 3) Program names: keep the neutral "Global Payments V1" / "Global Payments V2", or use Open Dental's "Global Payments from www.globalpaymentsintegrated.com"? **Today:** neutral.
- (V-GP 4) An office with both X-Charge and EdgeExpress turned on must turn one off before it can save either setup window. Acceptable, or check only when turning one on?
- (V-GP 5) Should V2 also appear among the prepaid-card buttons in the insurance payment window? **Today:** no.
- (V-PEARL1 1, V-PEARL2 2) The Pearl client secret is stored as plain text, as Open Dental stored it. Should it be encrypted, masked and high-security like the other vendor secrets (a small follow-up)? **Today:** plain text.
- (V-PEARL1 2) A Pearl request left "Polling" or "Uploading" by a computer that closed mid-request stays stuck; its image can't be sent again until the image is deleted. Should such requests time out, for example after 15 minutes? **Today:** stuck, as in 24.3.
- (V-PEARL1 3) Polling stops at the first failed poll (staff send again by hand). Should it retry a few times first?
- (V-PEARL2 3) Are our readings of the Pearl log settings acceptable: level 1 means uploads and results, values above 2 mean verbose, and one setting for the whole practice?
- (V-PEARL2 4) Error text that Pearl returns (with private details removed) goes into the local log, and it could echo request details. Or log only the error code?
- (M2-02 3) PaySuite stays hidden. Should PaySuite be in scope at all for a US office?
- (B-DBM 4) Database Maintenance shows the X-Charge "Tokens" tool even when X-Charge is not turned on, which goes against the rule of no vendor screens before the office turns them on. Hide it unless X-Charge is on? **Today:** always shown.
- (BIN-B 1) Topaz: where does the clinic's Topaz software put `SigPlusNET.dll`? If it is not under a `Topaz Systems` folder or `%windir%\SigPlus`, the office copies it into the program folder (a release then carries it to the other workstations), or the search gets that folder added. **Superseded (2026-11-08):** not used; removed in the clean-up stage of the .NET 10 move.
- (BIN-B 7) Signatures on a workstation without Topaz: a signature of hex digits only that the program's own box does not accept says "Topaz signature pad software is not installed."; every other failed signature says "Invalid Signature". If the office database holds Topaz signatures, do they all consist of 0-9 and A-F only? And is the wording right, or should it say both ("Invalid Signature, or a Topaz signature: Topaz signature pad software is not installed.")? **Superseded (2026-11-08):** not used; removed in the clean-up stage of the .NET 10 move.
- (REL-FILES 7) DemandForce's extract still names "Open Dental" as the management system (the name DemandForce's import expects). Keep it, or send the product name? **Today:** "Open Dental".

---

## Reports

- (B-ACCT 4) Daily Payments merchant fees: keep the 24.3 signs (PayConnect fees shown as stored; "after fees" = amount plus fee)? Include every payment processor except "None"? **Today:** both yes.
- (B-SERVER 2) Incomplete Procedure Notes, "Include all procedures with no notes": a procedure in a group note that has text counts as noted. Right?
- (B-SERVER 3) Should a note of only spaces count as "no note"? **Today:** yes (for the new option).
- (B-SERVER 6) Report Setup: should checking the "all procedures" default also lock the same-day default, as the report window does? **Today:** they are separate.
- (M2-TERM 1) Report column headers: "Standard Fee" (fits, or wraps to two lines in Capitation) or the full "Standard Provider Fee" (wraps everywhere)? Exported files keep the old names ("UCR Fee" and so on). Using new names in exports too is against the spec and needs your explicit approval.
- (M2-UDS 2) The UDS+ patient file carries the internal patient number so the health center's tools can group a patient's rows (no name or other identifier). Acceptable, or use a made-up number per file?
- (M2-UDS 3) Should the insurance category in UDS+ come from a mapping the office can edit, instead of the fixed list? **Today:** fixed list.
- (RDL-SRC 1) An office's own RDL report can show its parameter window two or three times (the 2.9.3 engine with ODR, unchanged). Should ODR remember the parameters it was given for the same report run, for example the last values per query for a few seconds, or should the viewer build the report once?
- (RDL-SRC 2) Three report resources are embedded but no code opens them (`Unsched_Treat_Plans`, and the two accounting reports hard-coded to 2007 with an unfilled `@@@ConnectionString@@@`). Keep them as samples, or delete them? Only an office's own `.rdl` files reach the RDL viewer.
- (RDL-SRC 3) Delete the 8 old files in `RdlEngine/Definition` that are not compiled? One carries an older GPL header instead of the LGPL one.
- (RDL-SRC 5) ODR's error handling: `ODR.DataConnection.GetTable` shows a failed query in a message box and returns an empty table, and the `Integer` parameter type stores a `long` and unboxes it as `int`, which throws. Leave them, or fix them?

---

## Other

**Audit trail and privacy**
- (B-AUDIT 1) Should a sheet or eForm import also log the other patient fields it changes (name, address, phones), as Edit Patient does? **Today:** only preferred name and clinic, plus the existing "imported" entries.
- (B-AUDIT 2) Should the PT Dental (Paperless Technology) bridge log the patient changes it imports? **Today:** no entry.
- (B-AUDIT 3) Moving patients in the Clinics window: one audit entry per patient, so each patient's own audit trail shows it? Or the single summary entry only? **Today:** one per patient.
- (M2-AUDIT 1) Birthdate changes read "changed from '' to '3/4/1985'" when a birthdate is added or removed. Fine, or "birthdate added" / "birthdate removed"?
- (M2-AUDIT 2) Should a patient created with a birthdate get an "added" entry? **Today:** yes.
- (M2-AUDIT 3) The Audit Trail shows real birthdates, even to users who see them masked in Edit Patient Information. Acceptable, given who has the Audit Trail permission?
- (M2-SHELL 1) The "patient selected" audit is one on/off switch in Global Security Settings, off by default. Enough, or per user group?
- (M2-SHELL 2) Should picking the patient who is already loaded also write an entry after 60 seconds? **Today:** only a change of patient is logged.
- (M2-MISC 5) Help, About (diagnostics) shows the patient number and the MySQL user name, as before. Keep both?

**Database Maintenance, server and setup**
- (B-DBM 1) The Invalid Characters tool cleans a chosen list of fields. Should it also clean patient notes, procedure text fields, wiki history or eForm answers? Each one is a single line to add.
- (B-DBM 2) The Raw Emails tool also removes two invisible joining characters, which changes some emoji and some scripts (for example Persian). Keep?
- (B-DBM 3) The Base64 Documents tool deletes placeholder rows without an image-delete log entry, as the Images module does. Should it log one?
- (B-SERVER 4) Replication read delay: should it start after any write by the program (including background writes), or only after a user saves? **Today:** any write.
- (B-SERVER 5) With a Middle Tier server, is starting the read delay when a signal is sent acceptable?
  **Answered (2026-11-08):** the Middle Tier is moved to .NET 10; no release ships a server of it.
- (B-SHELL 2) Should the File Monitor keep requiring the Setup permission? Open Dental leaves it open to everyone. **Today:** Setup required.
- (M2-MISC 3) Referral phone: a plain 10-digit number is stored as 10 digits (anything else as typed). Or store exactly what was typed? **Today:** 10 digits.
- (REN-PROOF 3) The HL7 service (not shipped in v0.0) has two default names, as in Open Dental: `OpenPmsDentalHL7` (`HL7ServiceName`) and the run-time fallback `OpenDentalHL7` (`HL7ServiceFallbackName`), which adopted HL7 setups saved. Unify them later? That needs a migration of the saved `HL7Def.HL7ServiceName` and eCW `HL7ServiceName` values, or both names accepted at start. **Today:** two names.

**New office database** (`db/init/new-database.sql`)
- (INIT-SQL 1) The adoption record of a new database is `new=1;source=24.3.63.0;level=...;adopted=db/init/new-database.sql`. Should later steps that depend on the database's origin treat a new database as one of the 24.3.63 line (this choice), or as its own origin?
- (INIT-SQL 2) Keep the ADA claim form layouts (ADA 2006, 2012 and 2024 rows, which name the image files `ADA2006.gif`, `ADA2012.gif`, `ADA2024_J430.gif`), the clearinghouse list and the Canadian network rows, or start without some of them? **Today:** all kept.
- (INIT-SQL 3) The two placeholder providers ("Dentist" `DOC`, "Hygienist" `HYG`) and six operatories: keep them as a starting point, or start with one provider, or none?
- (INIT-SQL 4) The seed's legacy tables (`anesth*`, `files`, `instructor`) are documented schema exceptions and are in the file. Drop them with a fork migration step one day?
- (INIT-SQL 5) The development seed still has the eServices notices and Open Dental's mass e-mail templates (with links to Open Dental's site); only the new database file drops them. Remove them from the seed too?

**Wiki**
- (B-WIKI 1) The read-only wiki copy has one folder for the whole office, by default inside the A-to-Z folder (usually on the same server as the database). Should there be a folder per computer, or a second copy, so it is still there when the server is down? **Today:** one folder; Wiki Setup warns about this.
- (B-WIKI 2) Should linked files outside the wiki folder also be copied into the read-only copy (with a size cap)? **Today:** they stay links.
- (B-WIKI 3) Is "off" the right default for the wiki search limit?
- (B-WIKI 6) Is Setup the right permission for the read-only copy settings? Should users who are not administrators see drafts of locked pages (as the spec says; they cannot edit them)?

**Remembering choices after the program closes** (B-PROC 5, B-TIME 3, M2-ERA 1, M2-INSV 3, M2-NOTES 4)
**Today**, each of these is remembered only until the program closes, or as noted. Which of them should be remembered longer?
- Fee Tools: the last tab used (B-PROC 5).
- Time Clock: the Reports To choice (B-TIME 3).
- ERAs Automatically Processed report: Show PreAuths and Show $0 Payments (M2-ERA 1).
- Insurance Verification List: the carrier pick (M2-INSV 3).
- Procedure note window size: remembered per user on each computer. Or per user everywhere (M2-NOTES 4)?

**Canada-only items** (hidden outside Canadian English and French settings; "not needed" is a fine answer)
- (M2-CAN 7) Is the Canadian part needed at all for a US office?
- (B-PROC 1) Which Canadian codes should the default Canadian code groups hold? Only Fluoride (12111) and Sealant (13401) are filled in, and a reset keeps the office's current codes for the others. When several groups match one default, merge their codes instead of taking the group with the most benefits?
- (M2-CAN 1) Canadian code update: the confirmation word "UPDATE CODES" is shown in the prompt. Keep it visible, or hide it and document it elsewhere?
- (M2-CAN 2) Updates match existing codes by number in any category, so a CDHA or DAC file can also rename a CDA code with the same number. Limit updates to the system's own category?
- (M2-CAN 3) RAMQ: printed claims drop the trailing R by category. Or for every R code that the RAMQ import created, even if moved to another category?
- (M2-CAN 4) Pay Labs: labs are paid first, up to their billed fee, and the procedure keeps the rest. Is that what the carriers need?
- (M2-CAN 5) DAC English and French share one "DAC" category. Separate them?
- (M2-CAN 6) Codes with commas or hyphens from before 26.1 can only be replaced, not renamed. Is a rename tool wanted, or is the Database Maintenance list enough?

**Dental school** (excluded by your earlier decision)
- (M2-02 4) If dental school features ever come back, permission 81 has a much wider meaning in 25.4, and a list of the groups that hold it would be needed first. No action today.
- (M2-01 3) The dental school grade fields default to -1 in the database. Keep, or set it only in code? This has no effect on the office.

**Developer housekeeping** ("your call" is a fine answer for all of these)
- (B-PRINT 7) Remove the old grid text/".xls" export, which nothing uses now, in a later cleanup?
- (M2-HIST 8) Remove the ten unused Insurance History help entries from the preference help file?
- (M2-CARRIER 3) "Create Preauth Now" repeats the Treatment Plan module's preauthorization steps. Make the Treatment Plan button use the shared steps so the two can't drift apart? (A small change in a busy file.)
- (V-GP, phase B) One Global Payments question box uses the plain Windows message box, because the program's own box can't set the default button. Acceptable, or add that option to the program's box?
- (M2-01 4) Mark Open Dental's remaining headquarters-only values as reserved in a follow-up?
- (B-EF 5, B-WIKI 4, M2-SDV 5) How the program numbers its own saved per-user settings: values from 100 up, the existing value 25 with Fkey 1 (wiki search limit), or AcctProcBreakdown with Fkey 1 and 2 (Service Date View). Keep these, or register values of the program's own?
- (ORG-CLEANUP 1) Delete `D:\Unversioned` on the development PC? Earlier Debug builds of Direct2dWrapper created it; nothing writes there any more.
- (ORG-CLEANUP 2) Should the fork's merge driver drop configuration lines that one side removed (as with `ODXam`)? Until then, the strip step in ORG-CLEANUP is needed after merges that touch `OpenDental.sln`.
- (ORG-CLEANUP 3) Keep `OpenDental.Local.slnf`, or point the test runner and the host check at `OpenDental.sln` and delete the filter?
- (BIN-A 5) Delete the DirectX 11 preference (`DirectX11ToothChartUseIfAvail`) and `computerpref.GraphicsUseDirectX11` in a future fork migration, or keep them? Nothing reads them since Sparks3D went. **Answered on 2026-11-15: keep them** (File > Graphics to match Open Dental 26.2; TC-8b reads them again).
- (BIN-B 2) Remove the always-false AvaTax branches in the shared billing files (Adjustments, Procedures, RepeatCharges and their windows), and the disabled stub with them, in a later cleanup?
- (BIN-B 3) RAMQ and QRDA zips store their XML in the system code page, as DotNetZip did. Keep that, or store UTF-8?
- (this release) `Direct2dWrapper.dll` is neither one of the build id files (`ForkReleases.ListBuildIdFiles`) nor an input of the build time stamped into `OpenPmsDental.exe`, so a release that changes only that native DLL has the build id of the release before it, and no workstation pulls it. Add it (it must then build before `OpenPmsDental`)? **Today:** not part of the build id; it changes rarely. (The same release work fixed its build: Debug and Release now have their own output folders, so a Release build can no longer pick up the Debug DLL.)

---

## Added by the combined review (2026-11-01)

These came out of the review of all 55 packages together. Items 4, 5, 8 and 10 above also came up again there.

- **Setting names (B-PRINT, B-ACCT, B-PAY, B-PERIO, B-ERA, B-CLAIM, B-APPT, B-SERVER, B-WIKI, B-SHELL, M2-SHELL).** For settings whose Open Dental name isn't confirmed, four are stored under a guessed Open Dental name and the rest under a name starting with "Fork". Use one rule? The reviewer suggests renaming the four to "Fork" names now, while no office database has them, and adding a test that keeps it that way. **Today:** mixed.
- **Pearl secret (V-PEARL1, V-PEARL2).** Same as the Pearl question under Vendor integrations: encrypt it like the other vendor secrets? It is a small change.
- **CareCredit 25.2/25.3 items (B-ACCT, V-PC).** The CareCredit bridge was rebuilt during the decoupling work, but four 25.2/25.3 CareCredit items (merchant fee adjustments, self-service, the Net Amount column, the refund adjustment type) were never built, and the planning documents disagree about whether they are excluded. Build them in a vendor package, or record them as excluded? **Today:** not built. **Answered (2026-11-28):** CareCredit is rebuilt, so the four items are built in its vendor package (see the last section).
- **PaySuite and Clerri (V-BRIDGE2, M2-02).** Record in the owner decisions that PaySuite is not built and that Clerri is built only as a plain launch, turned off. **Today:** that's how they are built, but it isn't written down as your decision.

---

## Inventory tracking (INV, 2026-11-02)

From `docs/specs/inventory-tracking.md`. Each item says what the program does today. You answered them on 2026-11-02 ("all as recommended"): every item below is decided except INV 16, which is settled when the packages are merged. Only INV 11 changed the program.

- (INV 1) **[ADOPTION]** Inventory tracking is off on every database, new databases too, until the office turns it on (Supply Inventory, Inventory, Setup). Should a new database start with it on? **Today:** off everywhere. **Decided (2026-11-02):** kept as built.
- (INV 2) The Materials used window opens by itself only when at least one of the completed procedures has default materials. Open it for every completed procedure instead? **Today:** a procedure without default materials gets materials only from the procedure edit window (Materials). **Decided (2026-11-02):** kept as built.
- (INV 3) Completions without a user (another thread of the program, an interface, the Middle Tier server's own work) and a cancelled Materials used window deduct nothing; the procedures wait on Supply Inventory, Inventory, Awaiting Materials. **Today:** as described; no default materials are ever deducted without a user confirming them. **Decided (2026-11-02):** kept as built.
- (INV 4) A use is never blocked: stock can go below zero, and a use with no lot in stock is recorded without a lot. **Today:** allowed. **Decided (2026-11-02):** kept as built.
- (INV 5) Stock without a lot (opening balances, receipts without a lot number) is used after every lot, and lots without an expiry date after dated lots. **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 6) Any change away from complete (to treatment planned, existing, referred, deleted...) puts back what the procedure used, also while tracking is off. **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 7) The first time the office turns tracking on, the new Inventory Adjust permission (counts, adjustments, the repair) is granted to every user group that has Supplier Edit, unless a group has it already. No grant instead? **Today:** granted then (the update itself grants nothing). **Decided (2026-11-02):** kept as built.
- (INV 8) Changing the materials of a procedure that does not await materials (already confirmed) needs Completed Procedure Edit Misc for the procedure's date; without it the window is read-only. **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 9) The low-stock alert uses a new per-supply reorder level (blank: no alert), not the existing Stock Level (the level an order fills up to). **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 10) The expiring alert also lists lots that have already expired; the lead time is 30 days (Setup; 0 turns it off). **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 11) A stock count was kept only while its window was open; closing it (after a warning) lost an unposted count. Save counts in progress? **Decided (2026-11-02):** saved, and built: each counted line is saved as soon as it is entered (a closed window, a crash or a power cut loses nothing), the office has at most one open count at a time, which any user allowed to count can resume, a supply counted again replaces its earlier line with a new snapshot of the program's quantity, posting works as before and closes the count, and an open count can be discarded after a confirmation, with a security log entry. Supply Inventory shows an open count (who started it, when, how many lines) and offers to resume it (`docs/specs/inventory-tracking.md`, 2.7 and 3.5; step 2026110213).
- (INV 12) Dispensing through the dental-school dispensary deducts stock while tracking is on, but the program has no window that dispenses. **Today:** only the business layer. **Decided (2026-11-02):** kept as built.
- (INV 13) The window opens once the program is idle and the window the user worked in is active again; while a message box of the same action, or another program, is in front, it waits. **Today:** as described. **Decided (2026-11-02):** kept as built.
- (INV 14) Quantities have at most two decimals (the data layer writes decimal numbers with two). **Today:** rounded to two. **Decided (2026-11-02):** kept as built.
- (INV 15) A supply with stock history (receipts, uses, counts, dispensing) cannot be deleted; it can be hidden. **Today:** refused with that message. **Decided (2026-11-02):** kept as built.
- (INV 16) **[DECIDED BY THE RULE, CONFIRM]** The task gave inventory tracking the fork range 10050-10099 for new permissions and alert types. Alert types (and the window an alert opens) are stored in `tinyint(4)` columns of Open Dental's tables, which hold at most 127, so 10050 cannot be stored there, and widening Open Dental's columns would break the schema match. The alert values were therefore moved to the tinyint rule shared with routine maintenance (`docs/port-notes/FORK-ENUMS.md`: counting down from 127; inventory has 119-112): Inventory Low Stock 119, Inventory Expiring 118, the Supply Inventory window 119. The permission Inventory Adjust keeps 10050. Values stored in released databases can never be renumbered. **Today:** 119, 118 and 119.
- (INV 17) An implant deducted without a lot number (no lot in stock, for example stock that came in as an opening balance) breaks traceability. The Materials used window asks for the lot number printed on the package (typed or scanned), and moves that quantity from the stock without a lot into the lot; leaving it without a lot needs a reason, which goes to the audit trail. Block it outright instead? **Today:** a lot number, or a reason in the audit trail. **Decided (2026-11-02):** kept as built.
- (INV 18) Quantities typed into the inventory windows (Materials used, Receive, Stock Count) above 9999 are refused, because a barcode scanned into a quantity cell instead of the Scan box looks like that; Materials used asks first above 99, Receive above 999 or the ordered quantity, Stock Count above 999 or ten times the program's quantity. **Today:** as described. **Decided (2026-11-02):** kept as built.

---

## Remembered SSH host keys (SSH-KEYS, 2026-11-02)

From `docs/specs/ssh-host-keys.md`, section 11: your decision of 2026-11-02 (tier 1, question 1) is built (stored on first use, a changed key refused before credentials, accepted or removed in Setup, SSH Host Keys by Security Admin). These details were taken as the simplest option consistent with it. Change any you disagree with. **Answered (2026-11-07): SSH-KEYS 1 to 7 are kept as built.**

- (SSH-KEYS 1) The key a connection refused is recorded on the server's row, and Accept Changed Key accepts exactly that key (the business layer refuses when another key was refused since the window was filled). There is no "check the server now" button and no typing of a fingerprint. **Today:** as described.
- (SSH-KEYS 2) One audit entry per refused key, not per refused connection: the HL7 service retries every minute. **Today:** as described; every refusal still updates the time on the row.
- (SSH-KEYS 3) A refusal raises no alert; the caller's error message, the row and the audit trail say it. **Today:** no alert.
- (SSH-KEYS 4) The first key is stored after the connection signed in, so a server that refuses the password does not get its key stored. **Today:** as described.
- (SSH-KEYS 5) The table is not cached: each connection reads its server's row, so an accepted or removed key counts on every workstation from its next connection. **Today:** as described.
- (SSH-KEYS 6) Servers are told apart by host name and port, the name compared without case; a server's name and its IP address are two servers, as in OpenSSH's `known_hosts`. **Today:** as described.
- (SSH-KEYS 7) The audit type is a new fork-only permission value, SSH Host Keys (10100, the first of the reserved range 10100-10149 in `docs/port-notes/FORK-ENUMS.md`), audit only: never granted and not in the security tree; the window and both changes need Security Admin. **Today:** as described.

---

## The program's database account (DB-SEC, 2026-11-02)

From [specs/db-connection-security.md](../specs/db-connection-security.md), section 8. Your answers of 2026-11-02 settled the other points of that section; these two were answered on 2026-11-07. DB-SEC 3 was decided by the lead on 2026-11-11; you can still choose otherwise.


- (DB-SEC 1) Every backup asks whether the server replicates (`SHOW MASTER STATUS`, `SHOW SLAVE STATUS`: the server-wide rights `BINLOG MONITOR` and `REPLICA MONITOR`) and runs `FLUSH TABLE` on each table it copies (the server-wide right `RELOAD`). Should "access denied" on the replication question count as "no replication" when the program's replication table is empty, and the flush be skipped, so that the program's account `opmsd` needs no server-wide right at all? **Today:** all three are granted ([db-connection-security.md](../admin/db-connection-security.md), section 5); without any one of them every backup fails ([specs/db-connection-security.md](../specs/db-connection-security.md), section 9.5). **Answered (2026-11-07):** keep the three server-wide rights; the backup is unchanged.
- (DB-SEC 2) The Backup window's archive tab can back up to another server first ("back up first"), with an account of that server typed in the window. That path copies the rows with a bulk load (`LOAD DATA LOCAL INFILE`), which MySqlConnector refuses without `AllowLoadLocalInfile=true` in the connection string, so it fails at the first table with rows. Should the program set `AllowLoadLocalInfile=true` for that connection only (MySqlConnector keeps it off by default because a server may then ask the client for local files), copy the rows with `INSERT` statements instead, or drop the option of a backup to another server? **Answered (2026-11-07), the recommendation: `INSERT` statements.** Built: the backup to another server copies each table's rows with ordinary `INSERT` statements, in the same batches, with the same progress lines and row checks; no connection allows local infile.
- (DB-SEC 3, decided by the lead as (c) on 2026-11-11, from the MySqlConnector 2.6.2 upgrade, [port-notes/S2-2.md](../port-notes/S2-2.md) section 3.6) Your decision Q5 says the database server's certificate must chain to the office CA before anything is trusted. MySqlConnector 2.6.2 (the security update of the .NET 10 move) no longer does that by itself for logins with a database password: it sends the login first and checks the certificate after, and it accepts any certificate from a server that proves it has a copy of the account's stored password hash. Someone in the middle of the network could then collect the password's challenge response and try to guess the password offline, or, with a copy of that hash (for example from a backup of the database server's files), pass as the server and see all patient data. The choices were: (a) accept the risk and write it into the connection rule; (b) allow only client-certificate logins over the network; (c) the program checks the server's certificate itself before it logs in. **The lead decided (c), because it keeps your decision Q5 exactly as you made it** and keeps passwords working (the password fallback of Q2, the backup to another server, the read-only and reporting servers): every connection over the network that names a CA is now checked by the program during the encrypted handshake, before any part of the login is sent. The certificate must chain to exactly the office CA (no other root, not one of Windows' own), be within its dates, be a server certificate, not be revoked when a revocation list says so, and, for the main connection, name the server the computers connect to. The stored-hash shortcut can no longer be reached, so the same change also closes it for MariaDB 11.4 servers, which send that proof. Built in S2-2's follow-up round and pinned by tests (`tests/DbConnectionSecurityTests/UnverifiedServerTests.cs`, `OfficeCaServerVerifierTests.cs`). **You can still choose otherwise** ((a) or (b)); nothing in the office set-up changes with (c). **Answered (2026-11-12):** a server
certificate with no revocation information (the guide's certificates publish none) is still accepted; one that a revocation list says
is revoked is refused.

---

## Library updates and the DICOM reader (answered on 2026-11-02)

The questions of the library updates and of the in-house DICOM reader, with your answers of 2026-11-02. They are all decided; the program is as each answer says. SSH-KEYS 1 to 7 and DB-SEC 1 and 2 above, from the same work, were answered on 2026-11-07.

**Tier 1 libraries (LIB-T1)**
- (LIB-T1 1) Remember the host key of every SSH server? **Decided:** yes. Built: "Remembered SSH host keys" above and [specs/ssh-host-keys.md](../specs/ssh-host-keys.md).
- (LIB-T1 2) SSH.NET does not offer DSA host keys (`ssh-dss`), so a server that has only a DSA key cannot be reached. **Decided:** accepted.
- (LIB-T1 3) MailKit, which replaced OpenPop.NET for POP3, checks the server's certificate and its revocation. **Decided:** the revocation check stays.
- (LIB-T1 4) Nothing in this program checks POP3 inboxes in the background. Add a POP3 poller? **Decided:** no POP3 polling.
- (LIB-T1 5) The release channel copies a release over the installation folder and never deletes a file a release dropped (the retired files are never published again and setup deletes them on an upgrade, `ForkReleases.ListRetiredFiles`). **Decided:** it stays that way.
- (LIB-T1 6) MSAL 4.92 reads the Microsoft 365 token caches MSAL 4.47 wrote, but writes its own format from then on. **Decided:** the format change is accepted.

**The DICOM reader** ([imaging/dicom-reader.md](../specs/dicom-reader.md))
- Compressed DICOM that the reader does not decode (JPEG Extended, JPEG Lossless, JPEG-LS, JPEG 2000 and the other formats it names) shows a message naming the format. **Decided:** keep the message; decoders are deferred ([roadmap.md](../roadmap.md), Later).
- Signed 8-bit and 16-bit RGB images, which version 0.0 showed scrambled, now show correctly. **Decided:** keep the corrected display.
- Progressive JPEG under JPEG Baseline opens, with at most 32 scans. **Decided:** keep both.
- A JPEG Baseline image whose JPEG data is another size than Rows and Columns is declined. **Decided:** keep declining it.
- JPEG data without an end-of-image marker is declined. **Decided:** keep declining it.

**WebView2 (LIB-WEB, [port-notes/LIB-WEB.md](../port-notes/LIB-WEB.md), "Owner questions")**
- (LIB-WEB 1) Keep the installer's optional Visual C++ download? **Decided:** kept.
- (LIB-WEB 2) Pages written to temporary files while shown? **Decided:** no; pages (and the CCD) are served from memory. Built.
- (LIB-WEB 3) Remove the old WebView2 profile folder (`%LOCALAPPDATA%\WindowsFormsWebView2`) on upgrade? **Decided:** no, it is left alone.
- (LIB-WEB 4) A received email loads web images only after Show Images. **Decided:** kept.
- (LIB-WEB 5) The browser keys (find, Ctrl+P, zoom). **Decided:** all kept.
- (LIB-WEB 6) A CCD with a stylesheet shows as XML. **Decided:** the XML view is enough.
- (LIB-WEB 7) Two error dialogs when the WebView2 Runtime is missing or fails. **Decided:** one dialog. Built.

**PDFsharp and the spell checker**: route B (decision 13 above, and the LIB-PDF items under "Release v0.0") and the spell checker built from its GitHub source as a git submodule, with no MPL text shipped (item 18 and "The source of the spell checker").

---

## Open Dental 25.3 options built (ODOPTS, 2026-11-07)

Your answer of 2026-11-07 ("why not just build it?") to the options this program had built without ([port-notes/SWMAP.md](../port-notes/SWMAP.md)).
All eight are built and read under Open Dental's own setting names, so the office's values carry over with no conversion
([port-notes/ODOPTS.md](../port-notes/ODOPTS.md)). Open Dental does not publish what most of them mean, so this program does what each name says;
please confirm each by trying the setting in Open Dental 25.3 (on a copy, or on a test patient) before adoption, and say
where Open Dental behaves differently.

**Decided as built (owner, 2026-11-07, "all as recommended"):** every ODOPTS question below is settled as built. ODOPTS 6 and 7
(Message-to-Pay): the safeguard stays as built, a stored "always" acts as "ask" until Statement Send Setup is saved in this program.

- (ODOPTS 1) `PerioRedAttGing`: an auto Att Ging value **at or below** the number is red, like MGJ. A blank or missing row means no threshold
  (never red). **Confirm:** the direction, and what Open Dental shows on a new database (its default). **Today:** as described.
- (ODOPTS 2) `DomainLoginForSigBoxes`: on means the Change User of signature boxes (procedure notes, group notes, sheets, treatment plan
  signing, the ortho chart) offers domain login while domain login is on; off, those prompts ask for the program's own password. A missing row
  reads as on. **Confirm:** that this is what the switch does in Open Dental, and its default. **Today:** as described.
- (ODOPTS 3) `ClaimUpdateFeeForSecondary`: on means that when a procedure's fee changes while the procedure is on a primary claim, each of its
  secondary claims that is not sent or received is recalculated with the new fee (the primary claim is not touched). This program does it
  wherever an existing procedure's fee changes: the procedure window, Edit All (a new provider re-prices the selected procedures), and a provider
  change on an appointment that is not complete (moving it, or saving the appointment window), which can re-price a completed procedure on
  it. Missing row: off. **Confirm:** when Open Dental updates the secondary claim's fee (from the procedure window, from Edit All, from an
  appointment's provider change, also when the primary claim is received, or from the claim), and whether it updates estimates too.
  **Today:** as described.
- (ODOPTS 4) `EFormImportAllergiesAsOther` and `EFormImportProblemsAsOther`: on means a typed allergy or problem that matches nothing in the
  list is imported as "Other" with the patient's text (as before); off means it is not imported: auto import records each such entry in the
  form's Audit Trail entry ("Allergy not imported ...", "Problem not imported ...") and tells the user who saved the form, and the manual import
  lists it unticked. Missing rows: on. **Confirm:** what Open Dental does with such an entry when the setting is off (skip it, or add a new list
  entry with the patient's text). **Settle before adoption** if a database's rows are 0: from that day a typed allergy or problem that
  matches no list entry is not auto-imported (it stays on the form and in the Audit Trail). **Today:** skipped and recorded.
- (ODOPTS 5) `InsHistPerioScalingCode`: a procedure code that the perio scaling rows of Insurance History use to record dates (and count as
  history); blank keeps each perio scaling code group's own History Proc Code. **Confirm:** that this is the code Open Dental uses when a perio
  scaling date is entered, and whether it applies to the four quadrants alike. **Today:** as described.
- (ODOPTS 6) `StatementAutoSendEmail`: **the meaning itself was changed, not only the values.** The only public source (the 25.1 release
  notes, `v25_1-eservices-msgtopay-on-statement-creation` in `docs/specs/features-25.1.md`) says Open Dental's Statement Send Setup window sends
  **Message-to-Pay** links automatically when statements are created, a hosted Open Dental service this program does not have. So in Open
  Dental this row most likely turns on automatic Message-to-Pay messages; it probably never e-mailed the statement PDF itself. This program
  uses the row for something else (**INFERRED**): the new statements whose mode is E-mail are e-mailed as soon as billing creates them
  (Billing Options, Create List), without the Send click. **Decide first, before adoption:** (a) does the office use this setting in
  Open Dental for Message-to-Pay, and (b) do you want it to mean "e-mail the statement when billing creates it" in this program? Only then:
  (c) which value Open Dental shows for which choice in its Statement Send Setup window (read here as 0 never, 1 ask, 2 always;
  any other value never sends). **Until you decide:** a stored "always" asks before e-mailing, and says why, until someone saves Statement
  Send Setup in this program (Billing Defaults, Send Setup), so nothing is e-mailed on the strength of Open Dental's Message-to-Pay setting
  alone. **Today:** as described.
- (ODOPTS 7) `StatementAutoSendSMS`: in Open Dental most likely Message-to-Pay by text (the same public source). The same values, but no text
  is sent: Open Dental's hosted texting was removed and this program has no texting provider. The Billing List says the statements were not
  texted, and the setup window says texting needs a provider. **Decide:** whether to choose a texting provider (the hook is
  `StatementAutoSend.TextSender`). **Today:** nothing is texted.

---

## Open Dental 26.2 port (P262, answered on 2026-11-07)

The questions of the 26.2 packages (port notes `P262-SCHEMA`, `P262-APPT`, `P262-BILLING`, `P262-CLAIMS`, `P262-PERIO`, `P262-TOOLS`,
`P262-REPORTS`, `P262-MISC`, `P262-LINKS` and `P262-GLIDEWELL`), with SWMAP's and ODOPTS's. Your answer of 2026-11-07: "all as
recommended". Built on the integration branch `next/int262-1`.

- (P262-GLIDEWELL 1, 2 and 8) **Glidewell lab cases.** The office itself asks Glidewell for API access (its account number and API key, and a
  test account); revisit if Glidewell deals only with software vendors. Sending patient data to Glidewell stays **blocked until a business
  associate (data) agreement with Glidewell is recorded** in the Glidewell setup, the same rule as the postcard service; status checks wait
  for it too. The Glidewell lab cases program link is **hidden in Program Links until a transport exists** (this version has none). See
  [port-notes/P262-GLIDEWELL.md](../port-notes/P262-GLIDEWELL.md), "Owner decisions".
- (P262-LINKS 2 and 3) **Allied Star Connect and OrthoComposite.** Their file layouts and arguments are not public. If the office uses either
  program, the office asks that vendor; otherwise both links stay switched off. No code change. **Update (vendor follow-up, 2026-11-07):**
  OrthoComposite's arguments were then found public in its Microsoft Store listing and ship as the link's default; only Allied Star Connect's
  file layout is still unpublished.
- (P262-REPORTS 5) **Patient Portion Uncollected.** The adjustment subquery inherited from 26.1 counted an adjustment once per payment split
  attached to it. **Fixed:** each adjustment counts once, less its splits; the totals of such rows change from 26.1. Tested.
- (P262-CLAIMS 2) **Default claim form per provider.** A new claim takes the **billing** provider's default claim form first, then the
  treating provider's, then the existing default (the plan's). Tested.
- (ODOPTS 6 and 7) **Message-to-Pay** (`StatementAutoSendEmail`, `StatementAutoSendSMS`): the safeguard stays as built; "always" acts as
  "ask" until Statement Send Setup is saved in this program.
- (P262-SCHEMA 2) **Paint type TextBelow** (`ToothPaintingType` 18): hidden from the procedure code paint type lists until the tooth chart
  work draws it; a procedure code that already has it keeps it. Tested.
- **Every other 26.2, SWMAP and ODOPTS question: decided as built** (owner, 2026-11-07). Each port note says so with a dated line.

---

## The move to .NET 10 (answered on 2026-11-08)

The questions of the .NET 10 stage plan, [specs/net10-plan.md](../specs/net10-plan.md), made from a read-only survey of every project and an
independent critique. You answered on 2026-11-08 in several messages: "As recommended"; then facts about the deployment and one change (Change Healthcare (Emdeon) medical claims are kept and made to work:
"no, but make it work"); "Keep signed email"; "Have them rebuilt"; "don't cut" (the DentalXChange eligibility path); the Middle Tier
answer; the standing rule below, with its correction; "Don't need 'Install for me only'"; "no go directly to 64."; and "c self-contained
for 64bit as well".

- **Standing rule (2026-11-08).** "Overall decisions wrt .net 10: don't cut anything including test. Cut test only if it's testing
  something that we deliberately deleted." You confirmed the reading ("Yes"): what you deliberately removed stays removed, and everything
  else is kept and moved to .NET 10. Your correction the same day: "Don't make the assumption that if the office doesn't use, we'd cut it.
  1-8 we want to keep it and have them ported. DentX, Dexis Integrator and Vipersoft links, and NDde.dll we should keep if we can." So
  these are kept and ported, each port still to be planned: QuickBooks Desktop, Schick CDR, Topaz signature pads, the CallFire SMS link,
  the Divvy postcards link, the BCBS Georgia dial-up terminal (cut on 2026-11-28; last section), the report engine's SQL Server, ODBC and
  OLE DB data sources, and Direct secure messaging. The DentX, Dexis Integrator and Vipersoft links and NDde come back if that can be done. What stays removed: the old
  2020 Imaging module (after its window is rebuilt), the earlier removals tied to Open Dental's own services and eServices and to closed
  parts with no published interface (Sparks3D, Suni, the "not available" bridges), and dead code. Tests go only with these.
- **Build tools.** Visual Studio Build Tools 2026 are installed beside Build Tools 2022, with the MSVC v143 C++ toolset added
  (2026-11-08), so the C++ project and the setup's Visual C++ check stay as they are. The build lane and the test runners move to them
  first in the SDK-style project stage, before any project changes format. That step also pins the .NET 10 SDK in `global.json`,
  because the SDK 9.0.3xx line leaves support on 2026-11-10.
- **Downloads.** Approved for every download batch of the plan (section 5: A, B, C and D, with the packages the standing rule adds)
  ("You get approval for download for all batches", 2026-11-08). Each package comes from nuget.org by its exact id, into the local
  package folder, at the stage that needs it. The 64-bit TWAIN data source manager is not a plan batch; it is asked when the switch
  to .NET 10 starts.
  Also approved, standing ("Approve monthly", 2026-11-08): each month's .NET 10 SDK patch and runtime packages for the monthly
  runtime release.
- **Testing database encryption.** Locally, with encryption ("database encryption: do local testing with encryption", then "A"): the
  test starts a temporary second MariaDB server on `127.0.0.1:3307` with test certificates it makes itself, and removes it afterwards.
  Your database server on port 3306 is not touched, and no administrator rights are needed.
- **Encrypted local test database.** Yes: the local MariaDB on port 3306 is switched to encryption (one script you run as
  administrator), everything on this PC then connects encrypted, the server refuses unencrypted connections, and the old test
  database is rebuilt. This replaces the temporary second server above.
- **Scheduled Processes and HIE export.** A runner is built ("Yes build it in a way that these workflow only run on a single
  workstation in the practice, so no race conditions"): only the workstation named in setup runs these jobs, and a database lock stops
  a second one from running a job twice. It can be turned off ("Also have option for background test to be turned off"): one setting
  for the whole practice and one per job. It starts off, also after an upgrade, so jobs an office set up under Open Dental do not start
  running by surprise.
- **Direct certificates.** The Register certificate button, which registered with Open Dental's servers, is replaced by a local import
  ("Yes, load Direct provider's certificate from a file"): the certificate your Direct provider issued is loaded from a file, with its
  password, into the Direct certificate store.
- **QuickBooks Desktop, Schick CDR and Topaz signature pads.** They were to be removed in the clean-up stage
  (owner, 2026-11-07); now kept and ported (owner correction, 2026-11-08).
- **Order of the stages.** A clean-up stage first; then SDK-style project files, NuGet packages and the test framework, all still on .NET
  Framework 4.8; then the code changes that also work on .NET Framework, ending with a last .NET Framework release (the "bridge release");
  then the switch to .NET 10, straight to 64-bit.
- **64-bit.** The move goes straight to 64-bit ("no go directly to 64."): no 32-bit .NET 10 version; the office installs the .NET
  Framework bridge release, then the 64-bit .NET 10 setup once on every workstation.
- **Test framework.** MSTest 4 instead of MSTest 3, because every MSTest 3 version is marked deprecated; MSTest 4 still runs on .NET
  Framework.
- **Text sorting and search.** The first .NET 10 release keeps Windows' own rules (NLS), as today. The move to .NET's default (ICU) comes
  later as a release of its own.
- **Switching the office.** The bridge release first, then the new setup once on every workstation. The bridge release also stops a
  workstation that is not switched yet from publishing its old build over the new one.
- **The .NET 10 runtime.** The program and the 32-bit helper ship with their own .NET 10 runtime ("c self-contained for 64bit as
  well"), so nothing is installed for .NET on the workstations. The runtime's security fixes then no longer come from Microsoft
  Update: they come with this program's releases, one after each monthly .NET 10 patch. Updates stay small, because a release keeps
  the runtime as a separate part, published and pulled only when the runtime changes. The first install and each runtime change carry
  the whole runtime, and the program folder grows to about 400 MB. The runtime packages are part of the approved download batch D.
- **The 32-bit helper's runtime** (open point O-15). Answered: (c) self-contained ("c self-contained for 64bit as well"). The helper
  for QuickBooks Desktop, Schick CDR, Topaz and Guru moves to 32-bit .NET 10 with its own runtime, in its own folder, so no 32-bit
  runtime is installed. Each vendor part it loads must be shown to load on .NET 10; if one does not, you are told, and it does not
  quietly fall back to .NET Framework.
- **"Install for me only".** The setup drops this mode. Confirmed after the standing rule ("Don't need 'Install for me only'"). Its
  first reason, that such a setup cannot install the runtime, is gone, since the setup now installs none.
- **Windows versions.** Windows 11 is the baseline; the setup warns below it. Windows 10 is
  supported by .NET 10 only in some editions.
- **Text size.** With Windows "Make text bigger" above 100%, 72 older windows show slightly larger text. Accepted.
- **Dashboard graphs.** The community port of Microsoft's chart control (`WinForms.DataVisualization`, MIT licence).
- **The CallFire SMS link, the Divvy postcards link, the BCBS Georgia dial-up terminal, and the report engine's SQL Server, ODBC and OLE DB
  data sources.** First cut instead of ported; now kept and ported (owner correction, 2026-11-08). The BCBS Georgia dial-up terminal is
  cut after all (owner, 2026-11-28; last section).
- **Kept.** Voice perio charting. Change Healthcare (Emdeon) medical claims: they are kept and made to
  work on .NET 10. The plugin loader stays; plugins must be rebuilt for .NET 10, and .NET Framework
  plugins stop working.
- **DentalXChange eligibility, Practice-Web path.** Kept ("don't cut") and made to work on .NET 10 with the other web-service calls.
- **Middle Tier.** The release ships no Middle Tier server, but the Middle Tier is still moved to .NET 10
  ("no, but port middle tier to .net 10").
- **Reports with custom VB code.** They keep working: on .NET 10 the program compiles their code with Microsoft's current compiler
  (Roslyn). Changed by the standing rule; before, they were to show a clear error instead of running the code. The reports that ship
  have none.
- **Direct secure messaging (HISP).** It was to be removed in the clean-up stage; now kept and ported (owner
  correction, 2026-11-08). It comes back on top of the new e-mail code: received e-mail stays read by MimeKit, which the program already
  ships, instead of the old Direct libraries.
- **Signed e-mail.** Kept (owner, 2026-11-08: "Keep signed email"): sending signed e-mail moves to MimeKit with the rest of e-mail in the
  clean-up stage.
- **Projects that are not shipped.** The legacy UnitTests project, the report designer (RdlDesign), DocumentationBuilder and Central
  Manager are kept and moved to .NET 10. Changed by the standing rule; before, the first three were to be deleted and Central Manager
  retired. The legacy UnitTests project becomes a running test suite, and its developer windows stay. **For the Central Manager superseded
  on 2027-01-01:** it leaves the source ([below](#the-old-central-manager-goes-a-new-one-comes-in-both-programs-2027-01-01)).
- **The XmlSerializers files** (`OpenPmsDental.XmlSerializers.dll`, `OpenPmsDentalBusiness.XmlSerializers.dll`). Kept (standing rule):
  they ship again, and on .NET 10 they are built with Microsoft's serializer generator for .NET.
- **The old 2020 Imaging module.** Retired completely. Its code also draws the window behind Scan EOB / View EOB on insurance payments and
  preauthorizations and Scan on EHR amendments; that window is rebuilt on the new Imaging module first (owner, 2026-11-08: "Have them
  rebuilt"), then the old module, its "Use old Imaging module interface, pre 2020" option and its code are removed.

---

## The WPF tooth chart (answered on 2026-11-08)

The questions of the chart plan, [specs/wpf-tooth-chart-plan.md](../specs/wpf-tooth-chart-plan.md), section 10 (O-17 to O-31). Your answer
of 2026-11-08: "1. As recommended 2. Ship dlls we need. Use Helix. It's decided. Rest as recommended."

- **Helix Toolkit.** The download of its 20 packages (batch H) is approved. Helix is used; the setup ships only the DLLs the program
  needs, each with its notice, and nothing waits for counsel.
- **Everything else as recommended:** the on-screen chart is the software-rendered image if it is fast enough (else a live view with a
  software switch); the extraction graphic is an office-wide setting, off by default, drawing a big X; text below the chart goes inside
  the image along its edges; the Text paint type draws its text; retained root and space maintainer are drawn; ortho mode keeps today's
  layout; each place keeps its colours; SharpDX and Tao go after the switch package passes an office check; each package merges hidden
  after you approve its gallery; today's DirectX pictures are recorded on the build PC, which has the DirectX runtime; the business
  layer's chart placeholder stays; computers set to Simple 2D stay 2D; graphical perio opens on every computer.
- **The recording of today's chart (O-32 and O-33, asked with TC-0's results).** Keep all of it in the repository (715 pictures,
  about 81 MB), since the old engines cannot record again once they are gone. DirectX stays recorded without edge smoothing for the
  tests, and about 10 smoothed pictures go in the gallery to show the look offices see.
- **Gallery G1 and O-34 (answered on 2026-11-09: "G1 go with recommended").** The 145 re-recorded pictures are approved (the white
  centre line and the highlight boxes on the pixels DirectX fills). O-34: the program keeps drawing every WPF window in software, and
  the quick live view is the default on-screen chart, with a per-computer "Draw in software" switch for the smoothed picture (b1).
  The dashboard's copy of the chart is made in the background by a later package, TC-3b, before the WPF chart becomes every
  computer's chart.
- **The extraction graphic and the tooth chart rule (2026-11-14).** After G2's first versions: "Keep it the same as open dental, which is
  a setting to toggle showing it or not." and "Overall for tc changes, keep it the same as OD latest version." Every tooth chart change
  now follows the latest Open Dental's public behaviour (26.2 stable, 26.3 beta); the audit is in `docs/specs/wpf-tooth-chart-plan.md`,
  section "Open Dental parity (2026-11-14)". So O-20 (on by default; the tooth hidden with a thin X, as Open Dental's 26.2 screenshot
  shows; no other exceptions), O-21 (TextBelow in a one-line box under the date slider, not in the tooth picture) and O-22 (paint text
  beyond the root tip, in the W band) changed.
- **Half-cent rounding on .NET 10 (your decision, 2026-11-16: "Keep Open Dental's 1.01").** .NET 10 formats numbers exactly (1.005 with
  two decimals gives 1.00) where .NET Framework rounded to 15 digits first (1.01). The program keeps Open Dental's text in reports and
  wherever it formats money (net10-plan decision 24; package S3b-FMT after S3b-4).
- **S3a-M3b before EHR-7 (your decision, 2026-11-15: "yes, go ahead").** FormMedical's last two WinForms menus are converted now, on
  `main`, so stage 3a's gate and stage 3b no longer wait for the E-20 download; EHR-7 (`ehr/ehr7-3`, about 28 lines of FormMedical) is
  redone on top when E-20 arrives.
- **S3a-11, the elevated installer test (run on 2026-11-15 by you):** 97 checks passed, 0 failed, exit code 0 on the build PC; your 0.0
  installation's Apps entry and Event Log source were written back and its shortcuts are unchanged. Nothing more is asked here; you run
  the same line again at each stage gate.
- **Gallery G5: the chart on .NET 10, 64-bit (S3b-5W). Answered on 2026-11-16: "approve G5"; the pictures are approved as drawn, so the 64-bit one-pixel text rounding (the "5" at 410x307 and the perio legend's second row) stays as the 64-bit program draws it (the default of question 2). S3b-5W is merged into `net10/switch`.** Branch `net10/s3b5w-2` (the
  review fix round of `net10/s3b5w-1`: the tests' DirectX comparisons now check the .NET 10 pictures; no picture changed); the
  pictures were recorded in `7c95e3a54` and the gallery was made at that commit. The page `index.html` (in the main checkout's
  `.git/od-tools/test-results/g5-gallery/`, also zipped as `g5-gallery.zip`) shows each of the 370 pictures the chart tests keep (326 of the
  WPF chart, 35 of the Simple 2D chart, 9 that the program's own windows make: sheets, Treatment Plan, referral letter, dashboard, big
  chart, sheet editor preview, perio chart) as .NET Framework 4.8 (64-bit) draws it, as .NET 10 (64-bit) draws it, and the difference,
  the changed ones first: 193 identical, 173 within the tests' tolerance, 4 beyond it. What you would see: the chart looks the same; the
  four beyond the tolerance are host pictures that only had a 32-bit picture to compare with, and each is a 64-bit difference already seen
  on .NET Framework (TC-10): the perio legend's second row one pixel higher, the tooth number "5" one pixel to the right at the dashboard's
  size, and the 2D sheet's text and teeth anti-aliased a little differently; the saved perio image blends its left and top edge pixel a
  little differently. One drawing change: the "W" watch marks are drawn in tooth-number order, because .NET 10 shuffled their order from run
  to run ([port-notes/S3b-5W.md](../port-notes/S3b-5W.md)). Questions: (1) approve these pictures as the chart's look on .NET 10, or name
  scenes to change; (2) the one-pixel moves of the "5" and of the perio legend row: keep them as the 64-bit program draws them (the
  default), or make the rounding give the 32-bit position again (a small drawing change with its own gallery). S3b-5W merges into
  `net10/switch` only after your answer.
- **Gallery G4, TC-8's part (answered on 2026-11-15: "Approve TC-8").** Every host on the WPF chart, File > Graphics with "3D chart",
  "Simple 2D chart", "Draw in software" and a live preview, graphical perio on every computer, Simple 2D computers kept on 2D. TC-8 merged.
  **File > Graphics on Open Dental 26.2's layout: your decision (2026-11-15): "Match Open Dental 26.2".** Package TC-8b builds the
  parity rows ENG-1, ENG-2, ENG-3, ENG-5 and NEW-1 of the chart plan after TC-9a: an office-wide "3D tooth chart on all computers"
  setting, per computer "Use the global setting / Use if available / Do not use", a status line, Simple 2D in an "older technology"
  group; Open Dental's stored `DirectX11ToothChartUseIfAvail` and `computerpref.GraphicsUseDirectX11` reused (no schema change; this
  answers BIN-A 5: keep them); the smoothed picture as the on-screen default with the live view kept as a per-computer option; graphical
  perio refused on a 2D computer with a message naming File > Graphics. This revises your earlier answers to O-30, O-31 and O-34 (b1),
  kept below as history. ENG-6 (whether Setup > Computers' "Use Simple Graphics" also sets "Do not use") is built as the closest
  documented reading and listed as unconfirmed. TC-8b's gallery comes before it merges.
- **Gallery TC-8b: File > Graphics as Open Dental 26.2 has it (asked 2026-11-15; built on `chart/tc8b-1`, fixed on `chart/tc8b-2`).
  Answered on 2026-11-15: "1. approve tc-8b. 2. yes. 3. what you have is good 4. yes".** TC-8b merged; "Use Simple Graphics" also sets
  "Do not use" (ENG-6, kept); no red "This window is obsolete!" line (the neutral explanation kept); a computer set to "Do not use" shows
  "Available" when the 3D chart can start (NEW-1, kept). The question as asked: The page `tc8b.html` (in the
  main checkout's `.git/od-tools/test-results/tc8b-gallery/`, also zipped) shows Open Dental's own Graphics window next to this program's,
  before (TC-8's two choices) and after in seven states: the default, the global "Do not use", this computer's "Use if available" and "Do not
  use", the quick live view, a computer whose 3D chart fell back ("Fell back: ..."), and a medical practice. What you would see: the same
  groups and words as Open Dental with "3D Tooth Chart" in DirectX 11's place, Simple 2D as the only older technology, "Draw in software"
  ticked by default (the smooth picture; unticked gives the faster, slightly jagged live view), and the preview kept. Graphical perio on a 2D
  computer now says "In the Graphics setup window (File > Graphics), you must first select the 3D tooth chart." Unconfirmed against Open
  Dental 26.2 and built as the closest documented reading: "Use Simple Graphics" in Setup > Computers also sets that computer to "Do not
  use" (ENG-6), the message's exact 26.2 wording, the status of a computer set to "Do not use" (shown as "Available" when the 3D chart can
  start), and the medical wording; and the top of the window explains its two halves instead of Open Dental's red "This window is
  obsolete!" (say if you want the red line).
- **Gallery G2 part 2, TC-6 (answered on 2026-11-15: "TC-6 approved").** Ortho mode with the facial rows only, brackets with a slot,
  thin wires and elastics, root-only retained roots and flat space-maintainer bars, as Open Dental shows them, are approved. TC-6
  merged. Its build folder is named G5; the page called it G2 part 2, and the later 3b gallery keeps the name G5.
- **Gallery G2 (answered on 2026-11-15: "G2 is good. Merge tc5").** TC-5's drawing, fourth version, is approved: free text, paint text,
  TextBelow's box and the completed-extraction X as in Open Dental 26.2. TC-5 merged.

---

## The EHR rebuild (answered on 2026-11-08)

The questions of the EHR plan, [specs/ehr-rebuild-plan.md](../specs/ehr-rebuild-plan.md), section 13 (E-1 to E-19). Your answer of
2026-11-08: "E-1 to E-19 as recommended".

- **Turning EHR on:** one confirmation, the same in Show Features and the Setup Wizard, no password (E-2). The measures window and
  the CQM reports say "internal review only; this program is not certified" (E-1).
- **The time check:** Off (the default) or Warn; the program never sets the clock by itself, Windows Time does, and the manual
  window sets it only on a button, with checks (E-3).
- **Providers and permissions:** a provider reports EHR when a key row with their name exists (the key text is optional and never
  checked); key rows, the imports and the SNOMED tools need the Setup permission; the quarterly-key stub with no caller goes and its
  table stays (E-4, E-5, E-6).
- **Value sets:** each office imports its own download of VSAC's June 2013 EP release (Excel workbook or SVS XML); no automatic
  fetch for now (E-7). **One step for the office:** someone with a UMLS licence opens that release once and records its files and
  headers, so the importer reads the real layout; nothing from it enters the repository.
- **CCD and CCR display:** the free HL7 and AAFP stylesheets ship with their notices (the CCR one as a copy marked as modified),
  run only in a short-lived child process of the program's own exe, and a stylesheet that comes with an e-mail still never runs;
  file exports also write a rendered HTML (E-11 to E-14). Download batch E is approved.
- **Identity:** QRDA files carry this program's name and the office's identity instead of Open Dental's; HL7 follows later (E-15).
- **Left out:** current measure versions, Stage 3 / MIPS and the newer C-CDA guide, which only count with certification (E-16);
  other EHR gaps, the radiology-orders alert and the unused measure columns become follow-ups or stay as they are (E-17 to E-19).
- **Counsel (E-6, E-8 to E-11):** the work goes ahead and nothing licensed is shipped; the CQM reports (EHR-5) no longer wait for
  counsel: the owner decided on 2026-11-14 that the NCQA measures may be built (E-10b) and E-10 is withdrawn (2027 plan, E-40); the other counsel answers are applied when they come (the code lists already in the engine stay until
  counsel answers E-8 and E-9).

---

## Direct certificates follow-up (DIRECT-CERT, answered on 2026-11-09)

The questions the DIRECT-CERT package (open point O-13, [port-notes/DIRECT-CERT.md](../port-notes/DIRECT-CERT.md)) left open. You
approved all three parts of the follow-up package, DIRECT-CERT-FOLLOWUP
([port-notes/DIRECT-CERT-FOLLOWUP.md](../port-notes/DIRECT-CERT-FOLLOWUP.md)).

- **The connection settings tool's private keys.** The tool now deletes the private key of a client certificate it replaces also when
  Windows keeps that key the older way (a CAPI key container, as it stores a `.pfx` that names no key provider), and gives the computer's
  users read access to such a key. Before, the certificate was removed but that kind of key stayed on the computer. The same fix as the
  Direct certificate import's. Done. Also, as the Direct certificate import does: the tool deletes the keys a `.pfx` brings that it does
  not use (a CA certificate's in the same file), and a `.pfx` whose certificate the computer already has with a working key (setup run
  again with the same file) leaves that certificate and its key as they are. Before, each such re-run left one more copy of the private
  key on the computer, readable by its users, that no tool ever removed, against your decision of 2026-11-02. Done.
- **Open Dental's "Customer Updates" web service.** Its empty stand-in (`ICustomerUpdates`, `CustomerUpdatesNoHq` and
  `CustomerUpdatesProxy`) is deleted, as you decided; the tests that checked it was still there now check that it is gone. Done.
- **The computer's users keep read access to the Direct private key**, as built: the program runs as the signed-in Windows user, who signs
  and decrypts with it.
- **A replaced Direct certificate's private key is deleted only if the certificate window imported it**, as built; the key of a
  certificate put there another way stays on the computer.

---

## Pending items answered on 2026-11-09 ("The rest as recommended", "Do headless window test")

- **The database TLS script** (`tools/Enable-LocalDbTls.ps1`, DB-TLS) runs with `-WithClientCertificate`. You run it elevated, when
  the lead says the database is idle.
- **The Insurance Verification list** loses a row when a plan's number equals a patient plan's number; it is fixed in its own
  package (INSVERIFY).
- **The database client certificate store** gets the same key-deletion fix as the Direct certificates, in the Direct certificate
  follow-up package, which also records the two Direct answers that keep the behaviour as built and removes the empty customer-updates
  shell.
- **The stage 1 window checks** are done by a headless test (WINCHK-HEADLESS) instead of a session driving the desktop, because
  the PC's screen stays locked. Checks only a person at the screen can do are listed in its report for a later on-screen pass.

## The connection settings tool's client certificate (DIRECT-CERT-FOLLOWUP, last round, answered on 2026-11-13)

The last round of [port-notes/DIRECT-CERT-FOLLOWUP.md](../port-notes/DIRECT-CERT-FOLLOWUP.md) made the tool pick the client certificate of a
`.pfx` by what it is, read key locations without opening keys, check that a deleted key is gone, record every key it creates, undo an import
whose save fails, and never give the users read access to a key it did not create. You answered all three as recommended ("all three as
recommended", 2026-11-13); one small package (DIRECT-CERT-FOLLOWUP round 4) builds them. All three are done (branch `fix/dcfu4-1`, the
port note's "Round 4").

- **The Direct certificate window's import** (`DirectCertificateImport`) still opens the private keys of the store's other certificates to
  compare key containers, and counts a store entry as usable without checking which key set its key is in. Its store can be the computer's
  (`LocalMachine\My`), where a smart-card or TPM key could ask for a PIN or fail. Should it get the same two changes as the connection
  settings tool? **Recommended: yes**, as one small package. **Answered: yes. Done:** the import compares keys by each certificate's key
  provider information, read by the same code as the tool's (now in CodeBase), and never opens another certificate's key to do so; a store
  entry counts as already there only when its key is in the import's key set, and only then is its key opened.
- **Undoing an import removes the whole store entry.** When the computer already had the client certificate (put there by an administrator,
  say) and the import gave that entry the tool's key, a failed save, or a later save that stops using the certificate, removes the entry with
  the tool's key; the entry's earlier key stays on the computer and the message says where. The choices: (a) as built, remove the entry and
  say so; (b) put the entry's earlier key back on it, so the store is as it was (the tool then writes to a certificate it did not import);
  (c) leave the entry and delete only the tool's key (the entry is then left pointing at no key). **Recommended: (b)**, since it leaves the
  computer exactly as the administrator had it. **Answered: (b). Done:** the entry's earlier key provider information is kept in the tool's
  record; the undo of a failed save, and a later save that stops using the certificate, write it back onto the entry, check it, and only
  then delete the tool's key. The entry stays, the earlier key is never touched, and the message says what was put back, and exactly what
  became of the tool's key (deleted, or left and why). This covers every earlier key the tool did not create: one in another key set, a
  working one, and one in the tool's key set that does not open (a smart card that is not inserted, a TPM or other key that needs a PIN, a
  key the administrator's rights keep out, a deleted key file); the import no longer offers the command that deletes an earlier key it
  records (the result asks that it be kept, since the tool names it on the entry again), and says what to do if it was deleted anyway. Only an entry that had no key at all (no key provider information), or whose only key was the tool's own from an earlier
  import, is removed with the tool's key, as before.
- **The tool's record holds only the certificate's thumbprint.** If an administrator later gives a recorded certificate another key by hand,
  the tool treats that key as its own: it gives the users read access to it on a re-import and deletes it on a later save. Should the record
  also hold the key's container and provider? That changes the format of `imported-client-certificate.txt` (a record in the old format would
  still be read). **Recommended: yes.** **Answered: yes. Done:** the record (format 2, versioned by its first line) holds the thumbprint,
  the key the tool created and the entry's earlier key. The tool claims an entry's key only when the record names that very key: a key an
  administrator gave a recorded certificate by hand gets no read access for the users and is never deleted, and the result names it. A
  record in the old format is still read, as before, and the next save rewrites it in the new format, naming the certificate's key only
  when the old rule would have claimed it (a working key of the computer's key set); otherwise it names no key, so a key the tool never
  made is never recorded as the tool's.

## DIRECT-CERT-FOLLOWUP round 4's review questions (decided by the lead on 2026-11-14)

The review of round 4 and its two fix rounds ([port-notes/DIRECT-CERT-FOLLOWUP.md](../port-notes/DIRECT-CERT-FOLLOWUP.md), "Round 4, lead
fix round") left four questions. The lead decided them under your rule (the tools never leave a Users-readable key behind and never touch
a key they did not create) and your answer (b) of 2026-11-13; all are built (branch `fix/dcfu4-4`). You can still choose otherwise.

- **A put-back that fails while the certificate still uses the tool's key.** The tool leaves both keys so that the certificate keeps
  working; until now the save then deleted its record, so no record named the tool's Users-readable key. **Decided: keep the record**
  (after a failed save, write one), so that a later save tries the put-back again, and say so. **Done.** One record names one certificate:
  when it must name the new certificate the settings use, the result says that no later save tries again for the old one, and how to put
  it right by hand. The undo of a failed save follows the same rule (fix round 5, branch `fix/dcfu4-5`): when it records the certificate
  the settings use over a record kept for another certificate's put-back, the error names that other certificate and the steps by hand.
  You could choose the other way (keep the older record and leave the settings' certificate unrecorded); the lead's rule keeps the
  certificate the settings use recorded, so a later save can still give its copy its earlier key back.
- **The undo of a failed save whose settings already name the certificate.** The import had given the computer's copy of the certificate
  the tool's key and was recorded at once. **Decided: your answer (b) covers this undo too**: the copy gets its earlier key back, the key
  the save gave it is deleted, and the record is as it was before the save. **Done.** No case was found where this breaks a connection the
  settings as they were depend on: the copy gets back exactly the key those settings used.
- **A copy of the certificate the tool did not record, whose key does not open** (a smart card that is not inserted, a key that needs a
  PIN, a deleted key file). **Answered by round 4's first fix round:** such a key is left aside with a warning, recorded, and put back by
  the undo or a later save, as for every other earlier key.
- **A record of the old format whose certificate an administrator gave another key by hand before the upgrade.** A save with the password
  without a re-import still removes that copy with whatever key it names, as the old rule did. **Decided: as built** (the old rule), and
  kept documented: such records exist only on test installs, because database connection security is new in the next version.

Also built in the same round, as the lead decided: a record that names a copy's earlier key but not the tool's key (only an earlier
build, unreleased, could write one) gets the earlier key back and no key deleted, since the tool cannot tell whether the key it names is
its own, and the result says which key that is and how an administrator deletes it; the import no longer writes such a record. The
Direct certificate window now says so, naming the key, when it imports over a copy whose key is in another key set and leaves that key
untouched. A put-back the tool cannot check (the store cannot be read again) deletes no key and says so.

## The database TLS test environment (DB-TLS-ENV, answered on 2026-11-14)

S2-2's database TLS check (a `REQUIRE X509` login with `SslMode=VerifyFull` over an address of this computer that is not loopback, once with
a CAPI key and once with a CNG key; [port-notes/S2-2.md](../port-notes/S2-2.md) section 6) needed three things the TLS script did not make: a
listener on such an address, a server certificate that names it, and two client certificates in the computer's store.

- **Your decision (2026-11-14):** a Windows virtual loopback network adapter (the Microsoft KM-TEST Loopback Adapter, Windows' own driver)
  with one private address from the documentation range 192.0.2.0/24, which no other computer can reach; the local MariaDB also listens on
  that address; nothing is exposed on the office network; `-Revert` removes the adapter again. You run the script elevated; the agents never
  run it elevated, and never install an adapter or change a network setting, the firewall or the MariaDB service on this PC.
- **The exception to "only 127.0.0.1:3306":** the tests may also connect to that one local test address on port 3306
  (`OPMS_DB_TLS_TEST_SERVER`), and to nothing else. Every other connection of the tests and tools stays on `127.0.0.1:3306`. The test
  enforces it: before any connection it fails unless the value is an address of 192.0.2.1 to 192.0.2.254 that this computer has.
- **Built** (DB-TLS-ENV, branch `tools/dbtls-env-1`, [port-notes/DB-TLS.md](../port-notes/DB-TLS.md) section 11): `tools/Enable-LocalDbTls.ps1
  -WithTestNetwork 192.0.2.x` adds the adapter (created through Windows' SetupAPI from the driver Windows ships, no download and no
  devcon), its address with no gateway and no DNS, only IPv4 bound, the second `bind-address`, two firewall rules for port 3306 on that
  address only from this computer, the address and the computer name in the server certificate, and the two client certificates
  (`LocalMachine\My`, one key in a CAPI provider, one in the Microsoft Software Key Storage Provider, `BUILTIN\Users` read access as the
  connection settings tool gives). It prints the three values the test needs. `-Revert` undoes every step, and under your rule never leaves
  a key behind that the users can read: both certificates go with their keys (also a key whose certificate was deleted by hand: the
  record in `my.ini` names each key file), and the `.pfx` files are deleted right after their import. Before it makes each item the run
  writes it into a journal (Administrators only), so `-Revert` also removes what a run that was interrupted or failed half-way had made;
  it removes the adapter first and the firewall rules last, so the test address is never without its block rule.
  Your steps, the lead's test run and the undo, with what to check after each, are in that section.

## The EHR quality measures move to the 2027 versions (answered on 2026-11-14)

The questions of the 2027 measure plan, [specs/ehr-2027-measures-plan.md](../specs/ehr-2027-measures-plan.md), section 14 (E-20 to E-40,
and E-10b), where each is set out in full with its recommendation. You first answered E-21 ("delete the 2011 engine too") and E-10b
("open-source program is okay"), and then all the others: "all as recommended". The EHR plan's section 13 records the same answers.

- **What is built:** the 2027 versions of the seven measures CMS still publishes for eligible clinicians (CMS68, CMS69, CMS74, CMS75,
  CMS138, CMS155, CMS165), each calculated by a C# translation of its measure logic, with no CQL engine (E-22). Names carry no year, and a
  yearly update after each May release is its own package (E-31). QRDA I is built as well as QRDA III (E-33).
- **What is deleted on purpose:** the 2014 versions (your decision) and, with them, the 2011 engine, its window and its PQRI XML export,
  everything only they use and their tests (E-21: "delete the 2011 engine too"). Saved database rows stay.
- **The NCQA measures** (CMS138, CMS155, CMS165): built in this open-source program in the normal order, and nothing waits for counsel
  (E-10b: "open-source program is okay"). NCQA's copyright and disclaimer statements stay with them wherever they are shown, printed or
  written to QRDA, and the four CMS measures' statements are shown the same way (E-38). E-10 is withdrawn from counsel's list; the
  catalog's names and categories stay in counsel's E-8 (E-40).
- **Value sets and codes:** someone with a UMLS licence records the three files of the 2026-05-14 release once, and nothing from them
  enters the repository; that record comes before the import package merges (E-20). The import tells several LOINC codes of one measure
  apart by their display names, and the vital-sign windows keep their LOINC codes, with LOINC's notice added (E-23, E-37). If the
  release is too large for the 32-bit importer, only the value sets the program needs are kept (E-30). The recommended encounter and
  pregnancy codes come from your own import instead of fixed codes (E-32).
- **How the office's data is read:** completed procedures count as visits, one per day (E-24); diagnosis codes on procedures count, and a
  problem marked Resolved or Inactive without a stop date ends on the day it was last changed (E-26); interventions count by code, and
  dialysis interventions count for the blood-pressure measure (E-28); every medication counts as taken over its dates and as an order on
  its start date (E-39); the BMI finding the vital-signs window stores counts as the over- or underweight diagnosis, the adult BMI range
  is the 2027 one, and the vital-sign windows use the age on the exam date (E-35). Data the program has no place for is shown as
  missing in the window's notes (E-27).
- **Data entry:** a new not-performed item, "BMI follow-up", for the BMI measure's medical-reason exception (E-34); the influenza item
  stays, with a note that no 2027 measure uses it (E-25).
- **The window:** a calendar year by default, other dates allowed with a warning, in the window and in QRDA (E-29).
- **Schedule:** an EHR package takes only a writer slot that no stage or chart package is ready for (E-36).
- **Downloads:** batch Q is approved (E-33): CMS's 2027 QRDA III guide with its schematron and sample, the HL7 QRDA III and QRDA I guides,
  QDM 5.6, the CQL specification, CMS's eCQM guidance, and the measures' test cases only if they are public without a sign-in. The 2027
  measure table PDF is kept as one reference copy (the lead's decision). Nothing downloaded enters the repository.

---

## Open questions (2026-11-15)

- **Gallery G3: the graphical perio chart (TC-7, branch `chart/tc7-1`, both reviews pass).** Answered on 2026-11-15: "G3 looks good".
  TC-7 is merged.
- **The 837 claim sender when a clearinghouse has no Sender TIN.** `X12Generator.GetISA06` and `GetGS02` write Open Dental Inc's TIN
  (810624427) as the sender of the claim batch when the clearinghouse's Sender TIN is blank (upstream's behaviour). For this fork that names
  a company the office has no agreement with. Recommended: refuse to build the batch while the Sender TIN is blank, with a message that
  points to Setup > Clearinghouses. The other choice is to use the practice's own TIN. **Your decision (2026-11-15): "send your practice's
  own TIN".** Wherever upstream names Open Dental Inc as the sender, the practice is named instead: ISA06, GS02, 1000A NM1 and PER, 837
  4010 and 5010, the 270, and the Emdeon Medical variant. That means the practice's TIN, name and telephone. When one of them is missing,
  the batch is refused with a message saying what to fill in, so Open Dental Inc's TIN is never sent. Package X12-SENDER. **Done** on
  branch `claims/x12-sender-1` ([port-notes/X12-SENDER.md](../port-notes/X12-SENDER.md)): the TIN of the practice's billing provider, the
  practice title and the telephone the claims send; with clinics, the clinic's billing provider and phone.
- **A damaged release manifest** (S3a-10, [port-notes/S3a-10.md](../port-notes/S3a-10.md) section 8). Every workstation now refuses to publish
  over a manifest it cannot read. If the row were ever really damaged, someone would delete the `documentmisc` rows of types 100 and 101 on
  the database by hand. Should Recopy on the named update server offer that, after a confirmation? **Your decision (2026-11-15): yes.**
  Recopy on the named update server, when the published manifest cannot be read, offers to replace it after a confirmation (package
  S3a-10f). **Done** on branch `net10/s3a10f-1` ([port-notes/S3a-10.md](../port-notes/S3a-10.md) section 12): Recopy on the named update
  server asks Yes/No (No is the default); Yes deletes the `documentmisc` rows of types 100 and 101 and publishes the running build as for
  a first release, with a security log entry; No, a silent run and every other workstation change nothing.
- **The program after an elevated self-update** (S3a-10 section 8). After an over-the-shoulder elevation, the restarted program runs as the
  account that gave the rights. Keep that, or should 3b start it without those rights? **Your decision (2026-11-15): the user's own
  account.** In 3b (S3b-7), the copier starts the program again without the rights it was given, as the user who was working.
- **For your information, no answer needed (S3a-7):** ServiceManager now installs every program it offers with the HL7 service's
  settings, Open Dental's own service programs included: own process, automatic start, LocalSystem, display name = service name. InstallUtil
  used to refuse a program that had no installer of its own.

- **E-20 (the UMLS record of the 2026-05-14 value set files): answered (2026-11-16).** You downloaded the release yourself, with your own
  UMLS licence (the value sets in VSAC's three sortings, the Direct Reference Codes file and the Code System Versions file). The record is in
  `docs/port-notes/EHR-6.md`, section 0: names, sizes, sheets, headers, row positions, code systems and versions, counts. Nothing of the files
  is in the repository. The office picks the workbook sorted by CMS ID with the two other files; the other two sortings are not needed.
  EHR-6a-R fixed the importer to the record (E-30: only the seven measures' value sets are kept) and imported your three files on a scratch
  database: 7 of 7 measures at the 2027 versions, all 68 value sets, the 8 direct-code roles resolved. EHR-6a then merges, and EHR-7 is redone
  on top.

- **LOINC's notice years (EHR-6a, `THIRD-PARTY-NOTICES.txt`):** "1995-2026" confirmed by you (2026-11-15).

- **The practice as the X12 sender: three details** (X12-SENDER, [port-notes/X12-SENDER.md](../port-notes/X12-SENDER.md)). The sender TIN is
  the TIN of the provider the claims bill under (the Default Insurance Billing Provider; 0 means the Default Provider; Treating Provider
  falls back to the clinic's, then the practice's, Default Provider).
  - **A billing provider marked SSN, not TIN, is refused as the sender.** Upstream sent Open Dental Inc's TIN then. Recommended: keep the
    refusal, because a person's SSN in the file's envelope is not what a TIN field is for. Such an office enters a TIN or the submitter ID
    its clearinghouse gave it under Setup > Clearinghouses. Or should the SSN be sent? **Answered on 2026-11-15: refuse.**
  - **The sender name is the practice title, also for clinics.** Clinics that are separate businesses can enter their own Sender TIN, name
    and phone on their clinic's clearinghouse. Recommended: keep it. **Answered on 2026-11-15: keep the practice title.**
  - **Emdeon Dental's eligibility request (270)** writes ISA06 as `316:` plus the clearinghouse login, as upstream does; 316 may be Open
    Dental Inc's vendor number at Emdeon. Recommended: leave it until an office uses Emdeon for eligibility, then confirm with Emdeon.
    **Answered on 2026-11-15: "Login only".** (Blank is not possible: ISA06 is a required 15-character field.) ISA06 is now the practice's
    Emdeon login alone, padded to 15, with no "316:"; an office that uses Emdeon for eligibility confirms the format with Emdeon first.

- **The bridge release:** your decision (2026-11-15): "skip Bridge release". Stage 3a ends with its gate and no .NET Framework release.
  An office with 0.0 would go straight to the .NET 10 setup, uninstalling 0.0 on every workstation first. Net10-plan decision 21 lists the
  consequences: no newer .NET Framework rollback installer, the x64 release is never published while a 0.0 install remains, and the
  bridge-only launch checks move to 3b.

- **No OpenPMS install to migrate:** your statement (2026-11-15): "nothing in prod has openpms install. Don't worry about migration.". From now on no upgrade path from an OpenPMS install (0.0, .NET Framework,
  32-bit, mixed workstations) is designed or tested. Moving from Open Dental is adoption, with the adoption questions
  above. Migration code already built stays (net10-plan decision 22).

- **Gallery G4, its TC-3c part: the plain "W", the centre line in the Text colour, half-transparent unerupted teeth beneath the
  opaque ones** (branch `chart/tc3c-2`, both reviews pass;
  [port-notes/TC-3c.md](../port-notes/TC-3c.md)). Answered on 2026-11-15: "G4 approved". TC-3c is merged.

- **Native 64-bit first for every integration:** your decision (2026-11-15): "For any integration, use native 64bit first. If the
  option is not available, fall back to 32bit". The 32-bit helper becomes the fallback (net10-plan decision 23; answers O-14). Topaz
  (AnyCPU) loads in process, Schick CDR is called directly, QuickBooks Desktop gets the 64-bit QBFC path (QuickBooks 2022 and later; the
  SDK download needs your Intuit sign-in; you downloaded the newest, SDK 18.0, on 2026-11-15) with the helper kept for older QuickBooks, Guru stays on the helper, and 32-bit-only TWAIN
  drivers get a helper path in 3b.

- **Treatment plan grid's right-click menu** (S3a-M3a, [port-notes/S3a-M3.md](../port-notes/S3a-M3.md)). In the Treatment Plan edit window,
  upstream's code meant to offer "Go To Appointment" and "Go To Planned Appointment" on a right-click, but an empty menu hid them, so only
  Copy Cell Text and Copy Rows showed. After the menu conversion they show, above Copy Cell Text. **Answered on 2026-11-15: keep them.**

- **Survey section 5 (answered on 2026-11-15).** "32-bit TWAIN manager: yes. System.IO.Ports: approve." and "we can get rid of Directx
  after our switch". So: S3b-7's setup installs the 32-bit TWAINDSM 2.5.1 into SysWOW64 as well as the 64-bit one into System32; the
  System.IO.Ports package is approved (Topaz serial pads on .NET 10, and the dial-up terminal, which BCBSGA-CUT removed on 2026-11-29); and no DirectX runtime is shipped or
  chained. DirectX was only for the old DirectX tooth chart and the graphical perio gate: TC-8 moves both to the WPF chart (drawn in
  software on every PC), TC-9a and TC-9b then delete the old engines with SharpDX and Tao, and with no bridge release all three land on
  `main` before the 64-bit build, which never carries DirectX. TC-9a follows TC-8 directly; the office check (the chart's image tests
  on one PC of each graphics type, no database) stays as a launch check before a release.

- **Approved on 2026-11-19 (2)**: UI-3, the window frame, checked live by the owner ("frame OK"): rounded corners by default ("corners yes", 2026-11-18; OPENPMS_UI3_DWM_CORNERS=off turns them off), the caption hover fix (the close button's red fills to the top and into the corner) and its follow-ups; the frame gallery g-ui2-frame-ui3-2 (commit e6c1e2b45) rows in approved.tsv. Still to check on the desktop: the frame at 125% and 150%.

- **Approved on 2026-11-21 (owner: "yes, also approve")**: UI-9b-4, the last ImageList slice, its icon choices as shown in G-UI3-ui9b4 (https://claude.ai/artifact/Ln8kvGPWHFAqwKMbrzFBzD; 39 pictures: the Accounting, CareCredit, Send Claims, Email Edit, Journal, report, Wiki and Wiki Edit toolbars and four grids). Approved as fixed, like the UI-9a-7 export pictures: the lead's audit found, and a fix round makes, one size box for every icon at 150% and 200% (Copy, Paste, Save As and Print were larger, the Send Claims document icons smaller), the Wiki strip drawn whole (icon 14 was clipped), H1/H2/H3 and B matched in weight to the icons, and a clearer icon for Wiki 6; the redrawn gallery goes to the same link and its rows go into approved.tsv then.

- **Approved on 2026-11-21 (owner: "approve")**: UI-2b, the program font Segoe UI 9 pt (ui/ui2b-1, merged b58c693c3), with the recommended answers: (a) SignatureBox: the signature on screen follows the window font while its saved and printed picture keeps Microsoft Sans Serif 8.25 (paper never changes); (b) the 50 items of docs/port-notes/UI-2b-needs-owner.tsv go to UI-12, whose grid gives the texts room; (c) the desktop check stays: open a payment at Windows text size 125% (steps in docs/port-notes/UI-2b.md). Its gallery G-UI2-ui2b is not reviewed on its own: the same windows are redrawn in the new font with the spacing grid in the UI-12 pilot gallery.

- **Approved on 2026-11-21 (owner: "Both approve")**: the UI-9b-4 fix, merged 84dc2edda; both galleries' 158 pictures are rows in approved.tsv (the 119 earlier-approved ones keep their gallery names), and the four recommended answers stand after its review and the full verify. Galleries: G-UI3-ui9b4-v2 (https://claude.ai/artifact/QEt1TJ6SSALq9eV4ZpoVua) and the 119 earlier-approved pictures that change under the one-box rule, G-UI3-ui9b4-v2-approved (https://claude.ai/artifact/XhBE4nugsYDJwNJn5C6fJT). The answers: (1) Wiki Rename as Fluent Rename A; (2) H1-H3, B and I matched to one cap height (B lighter, H1-H3 larger); (3) at 100% I stays Fluent's own 20 px design (about 2 px taller than B) to keep its serifs crisp; (4) the wiki toolbar, 55 px wider than its 944 px window since UI-2b, is fixed by widening the window when UI-12 reaches it.
- **Approved by the owner (2026-11-24, "Approve Gallery", https://claude.ai/artifact/GHQH12oKgnFRrxaGjPVuey; the after pictures are rows of approved.tsv)**: UI-COLS (merged 2026-11-24): grid columns widened for dates, times, money, phones, surfaces and value headings (91 sites), Edit Appointment's Fee back in view, GridColumnFit test. Open for later (lead recommends yes): widen the 50 px money columns for 9,999.99's clearance; extend the heading check to every column (payment plans' Total Cost and Due Now, the treatment plan's Discount, narrow Type columns).
- **Approved by the owner (2026-11-24, "approve all" on the final review; the after pictures are rows of approved.tsv); was waiting since (2026-11-22)**: the UI-12 pilot, the layout grid, merged b078f9a61 after seven rounds of audit and fix and the full verify. Gallery G-UI3-ui12p (https://claude.ai/artifact/MddutH5966gD5sWtnzgNEc): the 38 owner rows of G-UI3 first, then the 47 pilot windows and the control styles at 100% and 150%. Decided by the lead under the owner's 'apply general styling sense': the Preferences field column at 50% of the page; FormApptEdit 1332 x 771; at 150% drop-downs and text boxes take the height Windows gives a text box at the scaled font (30 px), so every input in a row has one height; FormEmailInbox's filter groups one height with 50 px source lists; FormInsPlan's adjustments list 329 px wide, keeping the request group on the To-date column. Left for a look on screen: inputs drawn through WM_PRINT (rich text, up-down, date boxes) show a dark corner pixel under the rounded frame in the pictures. After approval: the rollout to the other windows in slices of about 50.
- **Changes asked on 2026-11-22** on G-UI3-ui12p (docs/port-notes/UI-12-owner-review-2.tsv): modernize the Chart's horizontal slider; FormProcCodeEdit's time pattern looks odd; scroll bars still old style (FormProvEdit, ControlAccount); spacing of ControlAccount's top-left aging strip; and overall: "make sure you modernize all element types". Next package UI-13 inventories every element type and restyles every unstyled one; the rollout of the grid follows it. The other pictures got no answer and are not recorded as approved.
- **Approved on 2026-11-22 (owner: "approve")**: UI-13, every element type in the new look, merged b0b51e61f. Gallery G-UI3-ui13 (https://claude.ai/artifact/QbWMJ3BSc6CNBLHDuxohSr): the four owner rows of 2026-11-22 resolved, one style sheet per element type at 100% and 150%, the 47 UI-12 pilot windows redrawn with the new looks, and one window per element type outside the pilot; its 103 pictures are rows in approved.tsv (they supersede the pilot's G-UI3-ui12p pictures, which UI-13 redrew). Recorded limits (UI-13.md section 4): stock frame scroll bars keep Windows' 17 px metric in the 150% pictures; a focused date picker keeps Windows' black value while focused. Next: the grid rollout to the remaining windows in slices of about 50.
- **Approved by the owner (2026-11-23, "slices 1, 2 and 4 approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-22)**: grid rollout slice 1, merged 1a90930fb after its reviews, the lead's audit and the full verify. Gallery G-UI3-ui12-1 (https://claude.ai/artifact/WUdqoaFQrKuub6ybGEF9bF): 47 windows before and after at 100%, 12 at 150%, the style pictures. Decided by the lead: the clinic picker's label area sized from its text (outer bounds unchanged, so windows not yet on the grid get a narrower box until their slice); the report windows on the 8 px margin. The 12 cut texts the new check found in already-approved pilot windows are fixed in slice 2.
- **Approved by the owner (2026-11-23, "slices 1, 2 and 4 approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 2, merged 00f10cbc8 after its code review, the visual review (11 findings, all fixed in one round), the lead's look and the full verify. Gallery G-UI3-ui12-2 (https://claude.ai/artifact/XzpNdKMtvUUyHdDWq1ueY9): 51 windows before and after at 100% and 150%, window states (ControlAccount, ControlChart, FormBackup), the style pictures, and a 'pilot follow-up' section with the 12 cut texts of the pilot windows fixed. Decided by the lead: the 150% pictures scale check boxes, radio buttons, buttons and group titles with the labels (one text size per picture); FormClaimsSend's gray toolbar frame keeps its 27 px so the toolbar is not cut. The UI-12T tooling (merged ce1019d0d) re-plans the rest as 10 batches (docs/port-notes/UI-12-batches.tsv).
- **Approved by the owner (2026-11-23, "slices 1, 2 and 4 approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 4 (batch 2), merged ab84ef8b1 after the code review (4 findings), the visual review (31 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-4 (https://claude.ai/artifact/FEvcKHJYwPE2h43Ny3bTeb): 104 windows before and after at 100%, the 16 densest at 150%. Decided by the lead: FormReconcileProblem's leftover button (no text, no handler, a designer leftover the other two reconcile windows lack) is removed; the plain-exe windows (CentralManager's plain Forms, DatabaseIntegrityCheck, MySQLManager, DocumentationBuilder) and the OpenPmsDentalGraph files get their own final slice; 13 bottom-anchored controls in earlier slices' windows and the grid dump's anchor are fixed in slice 5.
- **Approved by the owner (2026-11-23, "slices 3, 5 and 6 all approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 3 (batch 1), merged f5e74073c after the code review (1 finding: FormUserQuery's Print Orientation choices cut by the code's splitter distance) and the visual review (11 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-3 (https://claude.ai/artifact/1wx4Jt8E7gkawJ7YCbkVRh): 37 large windows before and after at 100% with their tab pages and views, the densest at 150%. 12 files left as on main, each with its reason in UI-12.md (Central Manager forms, ControlAppt, the dashboard graphs, FormPrintImage, FormPrintSettings, FormClaimFormEdit).
- **Approved by the owner (2026-11-23, "slices 3, 5 and 6 all approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 5 (batch 3), merged b5f360847 after the code and visual reviews, two fix rounds, the lead's look and the full verify. Gallery G-UI3-ui12-5 (https://claude.ai/artifact/XH2qZA2tQRBW5rozADpvDH): 44 large windows before and after at 100%, the densest at 150%, and an 'earlier-slice anchors' section: 13 controls in approved windows (pilot, slices 1 and 2) that were anchored to the bottom while standing high are back on their edge or take their neighbours' anchor (they move only when the window is resized). Also: FormGlobalPaymentsV2Setup no longer draws 'Clinic Clinic'. Left as on main, with reasons in UI-12.md: FormTasks and UserControlTasks (the code lays out the task panel), FormSheetFieldCheckBox (about 8 field-type states), FormQuery (a user-dragged split), xCrudGenerator.Form1 and FormCentralProdInc (plain exes, for the final slice). Taste point for the owner: ControlManage's Daycare buttons stand outside the Time Clock group, as on main.
- **Approved by the owner (2026-11-23, "slices 3, 5 and 6 all approve"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 6 (batch 2), merged 1dd1f3086 after the code and visual reviews (17 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-6 (https://claude.ai/artifact/HUitkNxyvWzFv6d3MbMPRF): 97 windows before and after at 100%, the 15 densest at 150%. The discount plan summary (DashIndividualDiscount) is on the grid and its hosts give it its new size, so ControlAccount (pilot) and ControlTreat (slice 1) changed slightly. Decided by the lead: 'a window never shrinks' stands, so FormBlockoutCutCopyPaste and FormEhrLabResultEdit, which the slice made smaller, go back to main's size in slice 8. Left as on main, with reasons in UI-12.md: the plain exes and the graph files (final slice), CodeBase.ODProgressBar, ODDateRangePicker, ControlFamily.
- **Approved by the owner (2026-11-23, "approve Slice 7"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 7 (batch 3), merged 6cf3e22d9 after the code and visual reviews (28 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-7 (https://claude.ai/artifact/XDdhmP269iZXu2wuujMTzM): 120 small windows before and after at 100%, the 18 densest at 150%; none skipped. Slice 3's windows re-planned with the stored anchors (6 rows held by hand rows, no window moved). Taken up in slice 9: FormAdjMulti's Update anchor and FormMaintBoard's Add Item button, which draws only its icon (on main too).
- **Approved by the owner (2026-11-24, "approve all" on the final review; the after pictures are rows of approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 8 (batch 4), merged 42cc8ea3f after the code and visual reviews (17 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-8 (https://claude.ai/artifact/Nqwqob3PiFw4MubwmAPgwa): 102 windows before and after at 100%, the densest at 150%, and the two slice 6 windows back at main's size (FormBlockoutCutCopyPaste 290 wide, FormEhrLabResultEdit 338 tall). FormInsHistSetup's code-built rows are on the grid (UiGrid). Decided by the lead on its questions: FormEhrLabImageEdit (throws today: a stock SplitContainer) and the three windows whose designer file is named differently go to slice 11; the 12 px gap above the bottom bar stands, and one consistency pass after the last slice aligns the earlier scripts that used 8 px.
- **Approved by the owner (2026-11-23, "Approve 10 and 11"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 10 (batches 2 and 6), merged b875e825a after the code and visual reviews (14 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-10 (https://claude.ai/artifact/FZFexzVGFJt9VqxzJ5xTUj): 86 windows before and after at 100%, the 14 densest at 150%. Code layout on UiGrid in FormWikiDrafts, FormWikiHistory and FormPrintTrojan (its page counter sized for its widest text). Note: six windows came out smaller than on main (FormTrackNextSetup narrower; FormRxAlertEdit, FormRepeatChargeEditMulti, FormTranslationEdit, FormReplicationEdit, FormSigElementDefEdit shorter); the final consistency pass puts them back at main's size, as decided for slice 6.
- **Approved by the owner (2026-11-23, "Approve 10 and 11"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 11, merged 28ca3702b after the code and visual reviews (8 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-11 (https://claude.ai/artifact/WqZJ1NF8pdk1Amvqt29oBc): 26 large windows (FormProcCodes, FormFeeSchedTools with its five other pages, and earlier-skipped windows that could be laid out). FormEhrLabImageEdit no longer throws when it opens (UI.SplitContainer). 46 files stay as on main with reasons in UI-12.md; the owner said yes to slice 13 for the seven the harness cannot build and the report designer and ODR dialogs.
- **Approved by the owner (2026-11-23, "Approve slice 9"; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 9 (batch 4), merged ccf996078 after the code and visual reviews (23 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-9 (https://claude.ai/artifact/869hGzQoCqAGzSio1fmY4V): 82 windows before and after at 100%, the densest at 150%, and the earlier-slice fixes: FormMaintBoard's Add Item now shows its text (UI.Button drew no text for a centred image, Windows' default: 8 icon buttons were affected) and FormAdjMulti's Update anchor. New GridRulesTests rule: a label's centre within 1 px of its field's. Decided by the lead on its questions: the final consistency pass widens that rule to every slice and fixes the 15 labels it finds, and the allocator windows get InitializeLayoutManager so they scale at 150%. Left as on main: the stock date pickers' text sits low at 150% in FormReport_GuarantorAllocationCheck (as on main; the allocator scaling above addresses it).
- **Approved by the owner (2026-11-24, "All approve": the consistency pass, the separate programs and slices 12-13, the colours, the toolbar overflow; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-23)**: grid rollout slice 12, merged 2268b57b0 after the code and visual reviews (12 findings), one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-12 (https://claude.ai/artifact/EYMgYmEFzkqfnjnwjHAjv4): all 42 plain-exe and graph files on the grid (Central Manager, MySQL Manager, the database tools, xCrudGenerator, the HL7 debug window, the graph settings), at 100% and the 9 densest at 150%. The pictures still show the Windows look (grey background, stock boxes): judge the layout here; package UI-PLAIN (running, decided by the lead on the slice's question, the owner's "modernize all element types") gives these windows the program's look with its own gallery.
- **Done and approved (2026-11-24, "All approve" on the UI-PLAIN-2 gallery that redrew these 21 pictures in the program's look); changes had been asked by the owner (2026-11-23, 21 rows in docs/port-notes/UI-12-owner-review-13.tsv: "old style" on every report designer and ODR dialog)**: they get the program's look in package UI-PLAIN-2, as UI-PLAIN gave it to the plain exes; the seven harness windows of the slice had no change asked. Was: grid rollout slice 13, merged adc3168c4 (merge fix 3d069cee0) after the code and visual reviews, one fix round, the lead's look and the full verify. Gallery G-UI3-ui12-13 (https://claude.ai/artifact/DjdHmcaKKwAzBKjqQ8vVmD): 21 windows the tools could not reach before: the seven the harness now builds with sample data (FormEhrCarePlans, the two 835 edit windows, FormMountDefEdit, FormRecallList, FormSchedule, FormSheetDefEdit) and the report designer and ODR dialogs. Decided by the lead on its questions: the eight windows that grow to keep every text whole are accepted (FormSheetDefEdit 960 tall, FormRecallList 1067 wide, ...); FormSheetDefEdit's Fields list goes back to at least main's 151 px and the report designer's property pages scale at 150% (no cut text), both in the final consistency pass UI-12F; the dialogs' older Form.AutoScale (a little larger at 100%, nothing cut) stays. Left as on main: RdlDesigner (its buttons are hidden image holders for the toolbar the code builds) and ODR's ComboBoxMulti.
- **Approved by the owner (2026-11-24, "All approve": the consistency pass, the separate programs and slices 12-13, the colours, the toolbar overflow; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-24)**: UI-PLAIN (merged 828db93e0) and UI-PLAIN-2 (merged 29a81034d) after their code and visual reviews, fix rounds, the lead's look and the full verify: every plain window (Central Manager, MySQL Manager, the database tools, xCrudGenerator, HL7, ServiceManager, UpdateFileCopier, DbSettings, the graph dialogs, the progress windows, the report designer and ODR) in the program's look, with the program's title bar and frame. Galleries: UI-PLAIN https://claude.ai/artifact/P1oDFxEFQjfciSoEEFaeH7 and UI-PLAIN-2 https://claude.ai/artifact/XqHm45DixMZKxw2d5Q121N (the 21 slice 13 pictures the owner marked "old style", and 61 whole windows with the title bar at 100% and 150%). Slices 12 and 13 are best judged on these.
- **Approved by the owner (2026-11-24, "All approve": the consistency pass, the separate programs and slices 12-13, the colours, the toolbar overflow; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-24)**: UI-12F, the layout grid's final consistency pass, merged after its code and visual reviews, one fix round, the lead's look and the full verify. Gallery G-UI3-ui12f (https://claude.ai/artifact/87eSwmGgKP65RZHefaNZrZ): every window it changed, before and after: 12 px over the bottom bar everywhere (170 windows), no window smaller than before UI-12 (10 back to their size), 16 labels centred on their fields, the five allocator windows scaling at 150%, FormSheetDefEdit's Fields list back to 151 px, and the report designer's property pages scaling by dpi. New GridRulesTests rules keep all three layout rules for every window.
- **Approved by the owner (2026-11-24, "All approve": the consistency pass, the separate programs and slices 12-13, the colours, the toolbar overflow; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-24)**: UI-11, the remaining chrome colours on the tokens (merged fd197c412): 220 designer colour lines in 94 files removed so pages, tab pages and group boxes take the theme's background; WPF ColorOD on the tokens; 857 kept literals listed with reasons (content and user colours untouched); a test fails on a new chrome literal. Gallery G-UI3-ui11 (https://claude.ai/artifact/AhxUygiQAPxNeu9bWg3Az1). Left for UI-11 final: FormInsPayFix's and FormLanguageAndRegion's white description boxes.
- **Approved by the owner (2026-11-24, "All approve": the consistency pass, the separate programs and slices 12-13, the colours, the toolbar overflow; the after pictures are rows of tests/WindowChecksTests/UiApproved/approved.tsv); was waiting since (2026-11-24)**: UI-OVF (merged 812b905ce): toolbars that do not fit put their extra buttons behind a » overflow button (ToolBarOD, the WPF toolbar, stock tool strips), reachable by keyboard and screen reader; WPF buttons, check boxes, radio buttons and toolbars take keyboard focus with the focus ring on keyboard cues. Gallery G-UI3-uiovf (https://claude.ai/artifact/8mJdSzRta5gAd9QvFrPSsk; the WPF pictures need a connected desktop session and are drawn in UI-11 final). Decided by the lead on its questions: WPF windows without their own tab order tab in reading order; a group of WPF radio buttons becomes one tab stop (UI-11 final).
- **Approved by the owner (2026-11-24, "Approve sweep"; the 5 changed pictures are rows of approved.tsv, the full reference set is baseline.tsv); was waiting since (2026-11-24)**: UI-11-FINAL (merged, verified at 6bd8e0d64), the closing package: the sweep over every window the harness builds (1,026 of 1,030; a test fails on any old look left), the report viewer's two dialogs and the two description boxes fixed, WPF radio-button groups one tab stop, the reference pictures retaken (1,129, tests/WindowChecksTests/UiApproved/baseline.tsv), release notes in docs/release-notes/ui-refresh.md. Gallery of the 5 changed windows: https://claude.ai/artifact/JtcX77SjhZkDfG14jGtifk. Owner answers 2026-11-24: the loading animation becomes a vector progress ring (package UI-LOAD, running); every calendar in the new style (package UI-CAL, running). Still open for the owner: one more grid slice for any of the 124 windows off the grid (lead's recommendation: no, except perhaps the security user-group page and the imaging windows built in code); the desktop checks at 125%/150%.
- **Approved by the owner (2026-11-24, "approve all" on the final review; the after pictures are rows of approved.tsv); was waiting since (2026-11-24)**: the final review of the galleries not yet seen: grid slice 14 (https://claude.ai/artifact/T7YioLTQacYSFe6yu9ztsz; its task list pictures predate UI-CAL, the approved ones are Calendar Fixes), grid slice 16 (https://claude.ai/artifact/TSyKkV3XTv1AC6pxBm5gzs), UI-CAL-2 (https://claude.ai/artifact/7UVVfnfqoSNPDtiRfNhMGA), UI-BRAND (https://claude.ai/artifact/3Km1ZP4JnMXFSiFoFaxtzy), UI-BRAND-2 (https://claude.ai/artifact/WGPZa22XkVNU9mVd2XxqL4), UI-CLOSE (https://claude.ai/artifact/KBbrVdetvPdxYJqZpcZAgw), with the UI-12 pilot and slice 8 below. Every gallery of the UI refresh is now approved; what remains needs a connected desktop session (backlog-ui11-final.md).
- **Approved by the owner (2026-11-24, "approve Calendar Fixes", https://claude.ai/artifact/UyFa1zX2yPcKF4EJV4eaNN: the three fixed pictures and UI-CAL's other 15 changed pictures are rows of approved.tsv; UI-CAL-2's other 14 redrawn 150% pictures, the same scaling fix, go to the final review)**; earlier: changes asked by the owner (2026-11-24, 3 rows in docs/port-notes/UI-CAL-owner-review.tsv: the drop-down calendar at 150% "too compressed"; UserControlTasks' calendar "cut off" at 100% and 150%)**: the drop-down's scaling is fixed in UI-CAL-2; the Tasks calendar is checked and fixed after slice 14 (which rewrites UserControlTasks' layout code) merges. Was: UI-CAL (pushed 1a499f58c): every calendar in the new style (the 33 stock MonthCalendars are MonthCalendarOD; the date boxes' drop-down opens MonthCalendarOD); small moves in 12 report windows so the calendars no longer overlap (FormRpWriteoffSheet's Clinics list 170 px, FormRpPaySheet's Providers list 145 px). Gallery https://claude.ai/artifact/BtvZwkkaFxPdHPWqDVLF19. Owner checks: the drop-down at the screen's edges, on a second monitor and at 125%/150%.
- **Approved by the owner (2026-11-24, "Progress Ring approve"; the after pictures are rows of approved.tsv); was waiting since (2026-11-24)**: UI-LOAD (pushed 3c64a49d1): the vector progress ring (CodeBase.UiProgressRing) in the graph's loading state and in FormWarnToCloseComputers. Gallery https://claude.ai/artifact/MtJHjx5cXzEoPVNGdpnAuc. Decided by the lead: the never-working SnuffLight GIF animation (its frames were never embedded) is replaced by the ring and its files removed (no working feature cut); the label beside the ring centred on it.
- **Approved by the owner (2026-11-24, "Report Designer Grid approve"; the after pictures are rows of approved.tsv); was waiting since (2026-11-24)**: grid slice 15 (merged e8ccedbb5, the owner's "Fix all of them"): the report designer's and viewer's remaining 42 dialogs and property pages on the grid, after the code and visual reviews (14 findings, among them CodeCtl's lost vertical scroll bar) and one fix round. Gallery https://claude.ai/artifact/PhbZ17ocKYTgooJmAdRNJ7. Decided by the lead: the dialogs keep their older Form.AutoScale at 150% (as at slice 13; nothing cut).

- **Answered on 2026-11-21 (UI-12, after the lead's look at the first pilot round)**: the smallest workstation screen is 1920x1080, so a window's client area may grow to about 1000 px high (FormPreferences grows rather than scrolling its pages where that fits); the gap between stacked fields is 4 px (fields 23 px, rows every 27 px). The first round was not shown to the owner: its fields did not share columns, FormPatientEdit and FormProcCodeEdit had new faults, and the seven busiest windows were not laid out; a second round fixes them before the gallery is reviewed.

- **Changes asked on 2026-11-21 (G-UI3, slices 1 and 2 of UI-10)**: "overall not good. UI lacking consistence. choice of spacing not symetrical"; 38 rows in docs/port-notes/UI-12-owner-review.tsv (texts cut off, checkboxes to the left, text boxes too tall with no spacing, uneven spacing between fields, group titles covered, the doubled drawing in the FormClaimEdit picture, the drop-down/number/date styles in FormPayment, the Chart's procedure buttons and the progress notes page buttons). The owner's answers to the two questions that followed: every window is laid out again on one spacing grid by a tool (this replaces "restyle only, layouts unchanged" of 2026-11-17: 8 px padding in containers, 6 px from a label to its field, a fixed row height, fields in a column share both edges, group titles never covered, the same controls and window sizes where they fit), a pilot on the slice 1 windows and the windows of these rows first, then every window; and the checkbox box on the left of its text everywhere. Package UI-12; the UI-10 galleries stay pending only as the record of the text fit.

- **Pending the owner's final review (owner, 2026-11-21: "get everything built. don't be block by my approval I'll review at the end")**: from now on the UI refresh packages merge after their review and the full verify, without waiting for the gallery; each one is listed here with its gallery and questions (the recommended answers applied), to approve or change at the end. (1) UI-2a-2, no container scales by font (ui/ui2a2-2, merged c3c610458): the owner's desktop check at 150% (before copy .git/od-tools/ui2a2-check/before). (2) UI-9b-4, the last ImageList slice (ui/ui9b4-2): gallery `.git/od-tools/test-results/G-UI3-ui9b4/index.html` (39 pictures, 35 changed; each converted toolbar list as a toolbar, and the four grid columns before and after at 100/150/200%). The 19 new icons (EnumIcons, manifest rows with their purpose): DocumentText = Claims, Get Reports (a page of text lines); Link = the email and wiki editors' internal link buttons; LinkExternal = their Ext Link; Heading1, Heading2, Heading3 = their heading buttons (the Fluent text-format icons, an H1 to H3); Bold, Italic = their Bold and Italic; TextColor = their Color (an A with a colour bar); TextFont = their Font; SaveDraft = their Save as Draft; Settings = Setup, the master page and styles (the gears); LockOpen = the wiki editor's Unlock (open padlock); LockClosed = its Lock (closed padlock); Home = Wiki Home; Rename = Wiki Rename; History = Wiki Hist, the page history; Stop = Record audio, stop (the red square stop.gif); Archive = Wiki Archive (a new Archive box icon, no red cross). Questions, recommended answers applied: the editors' unused "cancel" picture is a trash can (DeleteX); the dashboard's highlighted delete picture is the delete icon with a ring in the danger colour; FormErx's Back and Forward buttons have no pictures today and keep none (give them arrows, or leave?); the unused lists (calendar arrows, permission pictures, account pick, web browser prefs) are kept as arrays only. GridOD: a grid can take a DPI-sized column list and draws it pixel for pixel (sharp at 150 and 200%: tasks, reminders, the setup wizard's "?" column, the info buttons; the four grid pictures at 100% are unchanged); a caller's 96 DPI list draws as before; row heights and column widths unchanged. Check at the end: the editors, the wiki, the claims window, a task list and the dashboard's edit mode at 125% and 150% on the connected desktop. (3) UI-10-1, text fit slice 1 (ui/ui10-1, merged 68f703dd5): gallery `.git/od-tools/test-results/G-UI3-ui101-v2/index.html`; 546 size fixes in 30 designer files measured at Segoe UI 9 pt; 118 needs-owner items in docs/port-notes/UI-10-1-needs-owner.tsv. Questions, recommended answers applied: 54 labels have no free space next to them (widen the group box, shorten the caption, or accept the cut? applied: left as they are and listed); the date picker's text box and drop button (ODDatePicker) are fixed in the control's own package, not by size here; the DashIndividualDiscount text boxes keep their size (the control lays them out itself); the 1.2 zoom step is not chased. (4) UI-10-2, text fit slice 2 (ui/ui10-2-1, merged 565df0ef3): gallery `.git/od-tools/test-results/G-UI3-ui102-v2/index.html` (125 pictures); 1,052 fixes in 60 designer files (529 resized, 523 set to a fixed size instead of sizing themselves); 259 needs-owner items in docs/port-notes/UI-10-2-needs-owner.tsv (65 texts longer than their room with no free space, each outlined in red; 55 overflows of one or two pixels with the letters whole; 22 self-sizing items in other designers or a control's own layout; 109 bounds differences from a control's own layout such as grid scroll bars and date pickers). Questions, recommended answers applied: the 65 texts with no room are left as they are (widen, shorten or accept?); the 1 and 2 pixel overflows with whole letters are accepted; 1 px rows at 125-200% where the free space is smaller than the need are left, as in slice 1. (5) UI-10-3, text fit slice 3 (ui/ui10-3-1, merged 6ecd04f7e): gallery `.git/od-tools/test-results/G-UI3-ui103-v2/index.html` (117 pictures); 456 fixes in 58 designer files (338 resized, 118 set to a fixed size instead of sizing themselves); the fit tool now also reads designers written without spaces around '='; 149 needs-owner items in docs/port-notes/UI-10-3-needs-owner.tsv (44 texts with no free space and 37 self-sizing controls that touch a neighbour, with pictures). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?); at 150% and 175% about 190 overflows remain, mostly 1-2 px of height with the letters whole, and are accepted (66 and 86 of them visibly cut: look at them in the gallery after the flip). (6) UI-10-5, text fit slice 5 (ui/ui10-5-1, merged 38acf80cf): gallery `.git/od-tools/test-results/G-UI3-ui105-v2/index.html`; ranks 203 to 265 of the ranking, 195 fixes in 59 designer files (152 resized, 43 set to a fixed size instead of sizing themselves; ODDateRangePicker needed none); 90 needs-owner items in docs/port-notes/UI-10-5-needs-owner.tsv (33 texts with no free space, 6 with the letters whole, 6 self-sizing overlaps, 45 bounds differences that are a control's own layout). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?). (7) UI-10-4, text fit slice 4 (ui/ui10-4-1, merged 252a3883e): gallery `.git/od-tools/test-results/G-UI3-ui104-v2/index.html`; ranks 139 to 202 of the ranking, 277 fixes in 57 designer files (221 resized, 56 set to a fixed size instead of sizing themselves; ControlFamily, FormInsEditPatLog and FormRpPatPortionUncollected needed none); 115 needs-owner items in docs/port-notes/UI-10-4-needs-owner.tsv (40 labels, radio buttons and check boxes with no free space, 39 with pictures; one combo box whose height comes from the font; 75 parts of other controls such as grid scroll bars and ODDatePicker boxes). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?). (8) UI-10-6, text fit slice 6 (ui/ui10-6-1, merged c60c5d0ab): gallery `.git/od-tools/test-results/G-UI3-ui106-v2/index.html`; ranks 266 to 327 of the ranking, 117 fixes in 48 designer files (108 resized, 9 set to a fixed size instead of sizing themselves; 12 files needed none); 76 needs-owner items in docs/port-notes/UI-10-6-needs-owner.tsv (24 texts with no free space, with pictures; 52 parts of a control's own layout or another designer). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?). (9) UI-10-7, text fit slice 7 (ui/ui10-7-1, merged 03ce21374): gallery `.git/od-tools/test-results/G-UI3-ui107-v2/index.html`; ranks 328 to 387 of the ranking, 95 fixes in 48 designer files (82 resized, 13 set to a fixed size instead of sizing themselves; 12 files needed none); 69 needs-owner items in docs/port-notes/UI-10-7-needs-owner.tsv (15 texts with no free space, with pictures; 54 grid scroll bars). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?). (10) UI-10-8, text fit slice 8 (ui/ui10-8-1, merged 81bf8779f): gallery `.git/od-tools/test-results/G-UI3-ui108-v2/index.html`; ranks 388 to 449 of the ranking, 105 fixes in 53 designer files (88 resized, 17 set to a fixed size instead of sizing themselves; 7 files needed none); 65 needs-owner items in docs/port-notes/UI-10-8-needs-owner.tsv (15 texts with no free space, with pictures, among them FormRepeatChargeEdit label10, widened to the window's edge and still 24 px short; 37 grid scroll bars; 13 parts of other designers). Questions, recommended answers applied: the texts with no room are left as they are (wider group box, shorter caption, or accept?). (11) UI-10-9, text fit slice 9 (ui/ui10-9-1, merged 69e83fbaa): gallery `.git/od-tools/test-results/G-UI3-ui109-v2/index.html` (every picture shows as changed from anti-aliasing noise between the two runs; the summary says so); ranks 450 to 509 of the ranking, 42 fixes in 25 designer files (35 resized, 7 set to a fixed size instead of sizing themselves; 35 files needed none); docs/port-notes/UI-10-9-needs-owner.tsv: 5 labels with no free space, with pictures (FormClaimFormItemEdit.labelFormatString, FormDentalSchoolSetup.label3, FormDiscountPlanSubEdit.label5, FormDiseaseDefEdit.label3, FormEhrExportCCD.labelSections), and 43 grid scroll bars. Questions, recommended answers applied: the five labels keep the room they got (wider container, shorter caption, or accept?). (12) UI-10-10, text fit slice 10 (ui/ui10-10-1, merged 8d0978d7d): gallery `.git/od-tools/test-results/G-UI3-ui1010-v2/index.html` (17 windows changed, 42 the same); ranks 510 to 569 of the ranking, 26 fixes in 22 designer files (38 files needed none); docs/port-notes/UI-10-10-needs-owner.tsv: 4 labels with no free space, with pictures (FormEhrPatientConfidentialPrefEdit.label3, FormEmailCertRegister.labelAddressNote, FormMountDefGenerate.label5, FormMountDefs.label1), and 45 grid scroll bars. Questions, recommended answers applied: the four labels keep the room they got (wider container, shorter caption, or accept?). (13) UI-10-11, text fit slice 11, the last (ui/ui10-11-1, merged 6792a43d9): ranks 570 to 674 of the ranking (105 designer files), 97 fixes in 45 designer files (87 resized, 10 set to a fixed size instead of sizing themselves; 60 files needed none); docs/port-notes/UI-10-11-needs-owner.tsv: 10 texts with no free space, with pictures (FormPerioGraphicalSetup.label5, FormProcTools.checkProcButtons, FormProgramLinkHideClinics.label3, FormRepeatChargeEditMulti.label6, FormRxAlertEdit.labelMessage, FormScheduleEdit.labelOps, FormSupplyOrderEdit.label3, FormTaxAddress.label1, FormTestLatency.label3, FormInstallAllocator_Provider.rbIhaveNotRead), and 73 grid scroll bars. Questions, recommended answers applied: the ten keep the room they got (wider group box, shorter caption, or accept?). UI-10 COMPLETE: every one of the 675 ranked windows is fixed (3,004 rows in fit-fixes.tsv) or listed. THE UI-10 GALLERIES ARE REDRAWN (2026-11-21): the slices drew theirs with a test folder that could hold a stale copy of the program (found by UI-10-10); all eleven are redrawn from two fresh builds (main 5c81c4fb5 before UI-10 and 6792a43d9 after every slice, the test folder's copy checked identical) as `.git/od-tools/test-results/G-UI3-ui10<n>-v2`, and the published links show the redrawn ones (slice 11: G-UI3-ui1011-v2). Each page lists the windows whose designer was edited but whose picture at 100% is the same (55 in all): their fixes add height a transparent label does not show, keep a text box at today's size with AutoSize off, sit on a tab page the picture does not show, or matter only at 125% to 200%. Still owed from earlier: the UI-3 frame at 125% and 150% on the owner's desktop.
- **Galleries approved on 2026-11-20 (4)**: G-UI3 the other trees (UI-9b-3: tasks with the reminders grid, the security tree, auto notes, the email inbox buttons, the setup wizard; 24 pictures at 100/150/200%; commit b468014c1); rows in approved.tsv. As recommended: the task states (green check box done, empty box read, solid orange square new, solid orange list for a list with new tasks), the security tree (folder headings, empty box, green check box, filled green box for partly granted; rows 16 px instead of 15), the wizard info circle and its solid accent twin, chevrons for Skip/Next/Back, the email buttons (Edit, Sync, Reply, Reply All, Forward, Search), the email mailboxes list kept and the three unused setup wizard lists removed. Grid column pictures soft at 150/200%: fix in UI-9b-4 (GridOD takes a DPI-sized list).
- **Galleries approved on 2026-11-20 (3)**: G-UI3 the imaging module (UI-9b-2: its two image toolbars and the tree picture list, 9 pictures at 100/150/200%; commit 8ed4133c1); rows in approved.tsv. As recommended: the scanner picture Scan (a viewfinder frame), the memory stick Usb Stick, the scan pictures reusing the approved icons, and ControlImages.ImageListTree kept (no control uses it today; kept for plug-ins, the no-cut rule).
- **Galleries approved on 2026-11-20 (2)**: G-UI3 the main toolbar and the module toolbars (UI-9b-1: 18 pictures, 6 toolbars at 100/150/200%; commit 82525008b); rows in approved.tsv. The new icons as shown: Payment Money, Adjustment Add Subtract Circle, Appts Lists Document Bullet List, Rapid Call Call, Unsched Calendar Arrow Right, New Rx/eRx Pill, Perio Chart the custom dental PerioChart icon, the unused anesthesia picture Pulse; Statement Print, Update Fees Sync, New Claim and Add Insurance the umbrella; captions about 2 px further right. Icon sizes at 150/200% kept as shown (the largest Fluent design that fits, so sizes can differ on one toolbar); the owner answered "approve" to the question of one size per toolbar without choosing that, so the 3.5 rule stays.
- **Galleries approved on 2026-11-20 (1)**: G-UI3 the other programs (UI-9a-7: 34 pictures in Central Manager, the report designer, MsgBoxCopyPaste and ComboBoxMulti; commits 441138e13 and ada2dd54d); rows in approved.tsv. The owner asked to change the XML, HTML and MHT export pictures ("icon position is off": the wide pictures put the icon against the hidden buttons' text); they are 16 x 16 since ada2dd54d and approved as fixed. The 18 new icons as shown: Table, Line, Image, Rectangle, Subreport Document Multiple, List Text Bullet List, Chart Data Bar Vertical, Textbox, Matrix Grid, Save, Open Folder Open, New Document Add, Undo Arrow Undo, Cut, PDF Document Pdf, XML Code, HTML Globe, MHT Document Globe; Central Manager's reused icons as shown.
- **Galleries approved on 2026-11-19 (1)**: G-UI3 the modules and shared projects (UI-9a-6: 45 pictures in 18 windows and controls, 11 WPF buttons in five windows; commit c4ad3a0bc); rows in approved.tsv. The 14 new icons as shown: clear pinboard Pin Off, accounting Calculator, backup Database Arrow Up, deposit Building Bank, send claims Umbrella, tasks Clipboard Task List, move cell Arrow Move, the four dashboard table row/column icons, add chart Data Bar Vertical Add, Topaz Pen, digital sign Signature; the reused arrows, DeleteX, Sync, Preview and Edit as shown.

- **Galleries approved on 2026-11-18 (4)**: G-UI3 Forms R-S (UI-9a-4, 66 button pictures in 36 windows; commit 6a978f854) and G-UI3 Forms T-Z and Forms Reports (UI-9a-5, 77 button pictures in 35 windows; commit ad23a6bce); rows in approved.tsv. Icons as shown: Start recording as Record, the recall pinboard as Pin, the 20 px print preview as Document Search, remove/delete buttons as DeleteX; Excel export as Document Table, Query view as Table Search, copy and paste as the imaging toolbar's icons, the time card's previous/next as arrows, and the laser labels' 17 px icons unstretched.

- **Galleries approved on 2026-11-18 (3)**: G-UI1 part 2e (UI-4c-1, imaging and appointment chrome; commit 95f20d774), G-UI1 part 2f (UI-4c-2, dialogs, progress and the rest; commit 0111b3a82) and G-UI3 Forms M-Q (UI-9a-3, 68 button pictures in 30 windows; commit 97e7cc1cb); rows in approved.tsv. Answers: 2e: the provider slider's typing cursor stays Accent blue; the image selector's item icons move 2 px right, clear of the selection bar, and its category lines become StrokeStrong (darker; both changed after the approval at the owner's request, so those pictures show as changed since approval); the unmounted images' yellow/orange marks, the zoom slider's full-height dividers and the dock header's white Windows button stay as shown. 2f: all as shown (the no-colour swatch, the print preview surround #E0E0E0, the amber integrity triangle with a white mark, the colour button's input outline, and the undefined states: a disabled progress bar in TextDisabled, the indeterminate Accent segment, the swatch's hover/focus/disabled). M-Q: show/hide triangles as Fluent chevrons; Close Case/Plan as a door with an arrow, Dictate as a microphone, Zoom In/Out, Ortho Chart Setup's add as Add.

- **Gallery G-UI3, Forms D-L, approved on 2026-11-18** (UI-9a-2; 61 button pictures in 36 windows to icons; 93 pictures, commit 6065c1862), with the icons as shown: Definition Edit's clear-value red X as DeleteX, the eCW advanced query's green go circle as a plain ArrowRight, Fee Schedule Groups' add plus as Add; rows in approved.tsv.

- **Gallery G-UI1 part 2d approved on 2026-11-18** (UI-4b-3, calendars, date pickers and text boxes; 30 pictures, commit 3750b99d7), with the details as shown: text boxes square (as the approved design sheet draws them; combo boxes keep 4 px corners), the text box's blue focus line whenever it has the cursor (also after a mouse click, as Windows does), the calendar's hovered day SubtleHover, neighbouring months' days TextDisabled, a white inner ring when today is the selected day, and today's ring Accent also in a disabled calendar; rows in approved.tsv.

- **Galleries approved on 2026-11-18 (2)**: G-UI1 part 2c (UI-4b-2, tabs and splitters; 15 pictures, commit c1949bee6) and G-UI3's Forms A-C slice (UI-9a-1, 62 button pictures to icons in 30 windows; 92 pictures, commit 62385b329), with the icons as shown: mailing labels as Contact Card, print preview as Document Search, Update TSI with a refresh arrow (Sync, Fluent arrow_sync; the owner's answer the same day; Send to TSI keeps Send), and the 16 x 14 and 18 x 9 pictures as 16 px icons in their old bitmap size; rows in approved.tsv.

- **Galleries approved on 2026-11-18**: G-UI1 part 2b (UI-4b-1, combo boxes, pickers and lists; 25 pictures, commit 6a9a3f655), G-UI2's toolbar part (UI-6, toolbars, menus and the module bar; 45 pictures, commit 4b0b90736) and G-UI1 part 2's grids (UI-5; 5 pictures at 100-200%, commit 251560343); rows in approved.tsv. Answers with them: a toolbar **overflow button** for buttons past the right edge is **for a later package** (new behaviour, not a restyle; today the Chart toolbar is about 1348 px wide); the **module bar captions stay Arial 8 until UI-2b**; grids: cell gridlines stay 1 device pixel at every scale (only the border and the selection bar grow), the 2 px selection bar may cover the first 2 px of a picture in the first column, the progress notes grid (GridOld) keeps no hover, and **UI-2b drops the India Arial screen switch** of the grids (Segoe UI draws the rupee sign; the print switch stays).

- **Gallery G-UI1 part 4, the custom dental icons** (UI-8, [port-notes/UI-8.md](../port-notes/UI-8.md)). **Approved on 2026-11-17**: all 241 pictures (commit 790b97d50): the 20 dental icons, the module bar's Chart button as the new tooth (outline at rest, filled when selected; the medical layout as the medical chart), the 8 new default procedure-button pictures for new databases (Crown-PFM and Crown-Ceramic now differ). The procedure-code tools' "Set to default" for procedure buttons **also gives the new pictures** (owner, 2026-11-17).

- **Drop the India Arial grid font at UI-2b?** (UI-5, [port-notes/UI-5.md](../port-notes/UI-5.md) section 7). The grids (GridOD and GridOld) switch their screen font to Arial 8.5 when Windows is set to an Indian culture (en-IN and the other "-IN" cultures); upstream's comment does not know why ("Maybe MS not avail in India?"). The plan (section 5.1) says the switch goes if Segoe UI draws the rupee sign, the likely reason; it does, and so does today's Microsoft Sans Serif, on Windows 10 and 11 (a test checks it). UI-5 keeps the switch, since today's fonts stay until UI-2b. Should UI-2b drop the screen switch, so grids in India show Segoe UI 9 like everywhere else? Recommended: yes. The print switch (printouts in Arial in India) stays either way, since printouts keep their look. **Open:** until you answer, the switch stays.

- **UI-4a's questions** (core controls, [port-notes/UI-4a.md](../port-notes/UI-4a.md)), answered 2026-11-17: (1) the 12 default buttons that are not OK or Save (Print in 5 windows, Send in 2, Run Report, Create List, Check, Edit, Try Again) **stay blue** (the accent default button); (2) making the WPF Button, CheckBox and RadioButton focusable (so the focus ring shows; it changes tab order) is **for a later package**, not UI-4a (to be planned with UI-11); (3) the WinForms check box's focus ring cut at its unchanged bounds is **acceptable**; (4) PanelOD stays square, only its border colour changes: **acceptable**. **Gallery G-UI1 part 2 approved on 2026-11-17** (all 30 pictures, commit 896f2ccde; rows in approved.tsv).

- **Gallery G-UI1 part 3, the IconLibrary icons** (UI-7b, [port-notes/UI-7b.md](../port-notes/UI-7b.md)). **Approved on 2026-11-17**: all 688 pictures (commit 7a680318a), with the icon choices they show: the module bar's Account as Receipt, Tx Plan as Clipboard Text LTR and the medical Tx Plan as Heart Pulse (the plan's examples have no 32 px design); Tx Plan and medical Tx Plan drawn at 32 px in the 48 px slots at 150% and 200% (Fluent has no 48 px design); Chart32 as Clipboard Pulse until UI-8; Probe as Ruler, Mount / Acquire as Scan Camera, Set guarantor as Person Money. Rows in `tests/WindowChecksTests/UiApproved/approved.tsv`.

- **Gallery G-UI1 part 1, the design sheet** (UI-1, [port-notes/UI-1.md](../port-notes/UI-1.md)). **Approved on 2026-11-17**: all 19 pictures (colours, contrast, type, sizes, every control state at 100-200%, the UQ options, high contrast, and the four windows in both font options) answered "Approve" at commit ec88aae10. The one question on it, the selection bar of a grid or list without focus: **the darker grey #616161** (4.9:1 against the selection), not #8A8A8A. Every later package follows this look. The WPF window FrmProviderPick (the 20th picture, drawn at the connected session after UI-1b) approved the same day. All 20 are in `tests/WindowChecksTests/UiApproved/approved.tsv`; the contrast and controls pages redrawn with the darker bar show as "changed since approval" until the owner looks at them again.

- **The UI refresh** ([specs/ui-refresh-plan.md](../specs/ui-refresh-plan.md)). Asked on 2026-11-17 ("Do ui refresh. Modernize icons, buttons, styles. Keep it clean and professional"): restyle with every layout unchanged; the new look only (the classic look removed); Segoe UI everywhere (replaces net10-plan decision 9); Fluent UI System Icons. The plan's questions UQ-1 to UQ-9, answered the same day, each as recommended: Segoe UI 9 pt; grid rows follow the text (17 px); the program's blue title bar, with an office's own Misc Colors kept item by item; grey icons with a few role colours; printouts unchanged; the perio chart's drawing keeps Open Dental's look; new-style procedure-button pictures for new databases only; the appointment book's text unchanged; toolbar, menu and tab items grow with their text.

- **The launch checks' two scripts** (LAUNCH-3b, [launch-checks-3b.md](../reports/launch-checks-3b.md)). Answered on 2026-11-17: Windows Sandbox is not turned on, and will not be ("Don't want to turn on sandboxing"): the clean-install check is done by a person on a spare PC or VM without .NET ([launch-checks-3b.md](../reports/launch-checks-3b.md) section 3); `Test-CleanInstall.ps1` stays unused. `Test-MiddleTierService.ps1`'s client session stays manual (run without `-ClientSession`, the default), so no test certificate ever enters Trusted Root; the program's login through the service is checked by hand at a test PC.

- **When the .NET 10 branch merges into main** (net10-plan decision 25). Answered on 2026-11-16: "B": merge once the main merge and a Full x64 run are green; the gate's person checks become launch checks before a release (`docs/admin/launch-checks-3b.md`). Asked next: can the person checks be automated? Answered "yes" to the three that can (a WebView2 window check, `tools/Test-MiddleTierService.ps1` run elevated by the owner, `tools/Test-CleanInstall.ps1` in Windows Sandbox once the owner turns it on).

- **The elevated installer test on .NET 10** (S3b-7, [port-notes/S3b-7.md](../port-notes/S3b-7.md) section 6). `tools/Test-Installer.ps1` starts the installed connection settings tool briefly, with no arguments (it connects to nothing), to read which runtime it loaded, then closes it; it removes the `TWAINDSM.dll` the test installs only when the PC had none before, and an older one stays replaced by 2.5.1. **Answered on 2026-11-16: yes.** The same handling applies to the 32-bit TWAIN manager that S3b-8 adds.

- **Trojan's registry key names** (N64-A, [port-notes/N64-A.md](../port-notes/N64-A.md)). Trojan's install folder is now looked up under
  Software\TROJAN BENEFIT SERVICE (as before) and also under Software\Trojan (the name Open Dental's manual gives), in the 32-bit and then
  the 64-bit registry view. **Answered on 2026-11-15: keep both.**

- **Imaging camera and video: three choices made while building it** (IMG-P4b-1 to IMG-P4d, [port-notes/IMG-P4d.md](../port-notes/IMG-P4d.md)). Each
  can be overruled.
  - *The camera shortcut is Ctrl+Shift+P*, not the design's Ctrl+Shift+C, which already opens Lists > Contacts in the main window.
  - *Retake keeps the old photo* as an unmounted "Retake: <slot>" image in the same mount, as the X-ray session's Retake does: Open PMS has
    no image trash (design decision C7 asked for one). A real trash would be a feature of its own.
  - *Export of a trimmed video* writes the whole file; the trim plays in the module only. Writing the trimmed clip (design section 4) needs
    the MP4 remuxed or re-encoded: recommended as a small later package if videos are exported often.
  - **Answered on 2026-11-23:** all three approved as built (Ctrl+Shift+P; retake keeps the old photo; the trimmed export stays a possible
    later package; built on 2026-11-23 as IMG-TRIM, [port-notes/IMG-TRIM.md](../port-notes/IMG-TRIM.md): Export now writes the trim). Video
    sound: **not wanted at all** ("No need to capture sound at all"). Videos stay silent, and the design's sound setting (decision C6) is
    dropped, not postponed.
  - **Imaging galleries approved on 2026-11-23** ("Approve all"): every picture of G-IMG1 to G-IMG10. That covers the image viewer, the teeth
    picker, the adjust tools, the camera session and its problem states, recording, the video player and the camera settings.

- **Who can open unfiled patient images on a computer** (IMG-ACL, [port-notes/IMG-ACL.md](../port-notes/IMG-ACL.md)). Recommended, and built
  that way; it can be overruled. **Answered on 2026-11-23: no group by default**, as recommended; the administrator
  decides. The narrower access takes effect on any computer where the group is made.
  - *What changes:* three folders under `C:\ProgramData\OpenPMS-Dental\Imaging` hold patient images that are not filed yet. They are the
    camera photos and videos that could not be saved (`Photos\unsaved`), a recording in progress (`Video\recording`), and the X-ray
    capture journal and quarantine (`Capture`). Each now gets its own access list: SYSTEM, Administrators, and the people who use Open PMS.
  - *Who "the people who use Open PMS" are:* the members of a local group named **OpenPMS-Dental Users**, when an administrator has made
    it. When there is no such group, it is every local user (the Users group). Setup and the program never make the group or change who is in it.
  - *When to make the group:* where staff have their own Windows accounts. An administrator makes it (`net localgroup
    "OpenPMS-Dental Users" /add`), adds the staff accounts, and runs setup again so the folders change over.
  - *With the group, everyone who runs Open PMS on that computer must be in it,* and must sign out of Windows and in again after being
    added (a shared login that stays signed in too). Otherwise X-ray capture and unsaved photos on that computer stop with a message that
    names the group. The program never sets the list for a user it would lock out.
  - *Where it is set:* by the program when it creates one of these folders, and by setup, as administrator, on the folders that exist
    already. When a folder belongs to another Windows account and the program is not elevated, it cannot change the list. The folder then
    keeps its old access and works as before, and running setup again fixes it. Neither one changes a folder that is, or has inside it, a
    junction or link, so nothing outside these folders is ever changed.
  - *Not changed:* the rest of the Imaging folder (`capture.ini`, the settings), the patients' image folder (the A to Z folder or the
    database), and any other folder or Windows setting.

## Not asked again (already settled)

- How package migration levels are numbered (B-ACCT 2, B-PRINT 1, B-SHELL 6, M2-EST 1, M2-UDS 1, V-BRIDGE1 2, V-PEARL2 1, M2-SHELL's old question 4): decided on 2026-11-01 and done: the package steps now have dated levels 2026110101 to 2026110104, and new steps always go above the highest one.
- M2-01 5 (hide Employee Titles until the title feature ships): M2-EMP shipped employee titles, so it stays visible.
- M2-01's question about test databases with fixed names clashing in parallel runs: fixed on `port/int-4`.
- B-APPT's request that the integrator pick one approach for setting names that aren't confirmed yet: settled on the integration branch. All packages use the program's own setting rows.
- BIN-B 6 (the licence list still naming "Drifty", "Stdole", "Zxing" and "Tao_Freeglut"): REL-FILES removed those entries.
- REL-FILES 8 (build RdlEngine and RdlViewer from source before v0.0): done in RDL-SRC; the setup checks that both are the files built from this repository.
- REN-PROOF 1 (`TempFolderName`) and 2 (window sizes from the pre-rename folder), REL-FILES 6 (Benco values), BIN-A 1 (the four bridges) and BIN-A 4 (the DirectX runtime): now items 1, 2, 6 and 7 of "Decided by default for v0.0".
- M16-INTEGRATION has no questions of its own; the capture questions it points to are in `imaging-capture-owner-questions.md`.

## Ground rules and C# practices (2026-11-26)

- **Owner, 2026-11-26:** "look at what we've done and extract ground rules and get them captured in CLAUDE.MD. This is also a general c# windows app. We should also capture best practices for c#. We want to enable fast iterations. Builds were taking a long time." Done: CLAUDE.md sections "Fast iterations", "UI" and "C#", and [docs/develop/building.md](../develop/building.md) "Fast inner loop" (build only the edited project after one restore, targeted tests, a Full run after wide changes and before releases, measure with a binary log). Machine-level speedups (a Dev Drive, Defender performance mode) are recommendations, not rules.

## Design documents, office progress and the roadmap (2026-11-26)

- **Owner, 2026-11-26:** "Add standing rule: Always add design document before implementation and add them into the right dir." Done:
  CLAUDE.md, "Every change", "Design before code" (a design in `docs/specs/`, listed in the docs index, before any code; the port note
  links it).
- **Owner, 2026-11-26:** "26.2 porting work documentation is light and a lot of places don't mention it. Fix it and make it onpar with prior
  porting work." Done: [specs/features-26.2.md](../specs/features-26.2.md) (all 67 release-note items classified, as for 24.4 to 26.1),
  [specs/schema-changes-26.1-to-26.2.md](../specs/schema-changes-26.1-to-26.2.md), the 26.2 entries of
  [specs/schema-changes.json](../specs/schema-changes.json), milestone M3 in [specs/port-backlog.md](../specs/port-backlog.md), and the
  indexes.
- **Owner, 2026-11-26:** "don't mention office progress in the OSS repo. such as office switch-over. Make that true everywhere". Done:
  CLAUDE.md, "Product", "No office progress"; tracked files describe what the product does for any office, and a particular office's
  status and plans are kept in the private office repository.
- **Owner, 2026-11-26, on the roadmap's Linux item:** "This one should be Rust Middle Tier. Server component is just mariaDB." The roadmap
  now plans a Middle Tier written in Rust, on Linux; the only server component the program needs today is MariaDB. **Superseded on
  2026-11-28** (next item).
- **Owner, 2026-11-28, on the Rust Middle Tier:** "our plan today will replace the prior The Middle Tier plan." The roadmap's Middle Tier
  item is replaced by the OpenPMS API, an HTTP API with a published specification, reached through a new "API" mode in the program
  ([roadmap.md](../roadmap.md), "The OpenPMS API"). The Middle Tier's own protocol is not extended or written again in Rust.
- **Owner, 2026-11-26, new roadmap items:** "1. Add CRM functionality with lead tracking and in program VOIP calls (integrating with [the office's
  phone system]) and text 2. add some scribing features with OSS voice-to-text local model." Both are on the roadmap, each to start with a design in
  `docs/specs/`.

## The roadmap's smaller items (2026-11-26)

- **Owner, 2026-11-26:** "fix the code or test even if it's not your change". Failing tests are fixed where they fail, whoever made the
  change that broke them.
- **Owner, 2026-11-26:** "do the small items on the roadmap". Asked which, the owner chose "Only the three": the unique e-mail setting,
  removing tamper detection and sensor driver settings per device; the compressed DICOM decoders and the next release stay on the roadmap.
  Asked how to review the designs, the owner chose "A review agent, then build": each design is checked by a separate review agent, its
  findings are applied, then it is built.
- **Owner, 2026-11-26, on the unique e-mail setting** (the review found that it would add and drop a column and key of Open Dental's
  `patient` table): "This feature needs to be coordinated with [the patient portal's] project, so it doesn't break. Likely we'll need to move
  the patient._portal_active_email column out of the tables from OD schema. Let's defer this feature, but don't lose any work you've already
  done and capture your findings in doc". The setting is deferred; its design and the review's findings are kept in
  [specs/unique-patient-email.md](../specs/unique-patient-email.md).
- **Owner, 2026-11-26, on sensor driver settings per device:** "go with a "Shared" tick per row in Capture settings, defaulting to shared,
  with UsbDevice-style keys unticked." Asked whether the image keys `Bits`, `ByteOrder16` and `Polarity` should be shared too: "yes". Both
  are in [specs/sensor-settings-per-device.md](../specs/sensor-settings-per-device.md), "Owner decisions"; the design is ready to build.

## Releases: a tag, no release branch (2026-11-26)

- **Owner, 2026-11-26:** "do a 0.1.1 release of openpms via github action. [...] is cut release/<version> actually necessary if it's
  tagged already? I don't want redundent things. If it's not necessary, change standing rules and documentations". It is not: the tag
  `v<version>` names the released commit, and the workflow builds from it. A release is now the tag alone (CLAUDE.md, "Git";
  [develop/release-process.md](../develop/release-process.md), "Tag, no branch"); `release/<version>` is made from the tag only when a fix
  must ship for an older release after `main` has moved on. 0.1 had no release branch either. 0.1.1 is released this way.
- **Owner, 2026-11-26:** "is this repo's gh build free? If yes, setup a nightly build on main? Can nightly also make a setup file?" It is
  free (a public repository: the release builds bill 0 minutes). `.github/workflows/nightly.yml` builds `main` every night with the release
  build, setup included, and keeps it 7 days ([develop/release-process.md](../develop/release-process.md), "The nightly build"). This
  replaces, for the nightly build only, the earlier rule of no setup packages unless asked.
- **Owner, 2026-11-26:** "make the nightly also update a "nightly" pre-release on the Releases page". Each nightly build of `main` replaces
  the `nightly` pre-release, so the newest setup has one fixed link (release-process.md, "The nightly build"). Superseded on 2026-11-29
  (below, "The nightly build's pre-release"): the setup is the workflow run's download only.

## The OpenPMS API and other answers (2026-11-28)

- **Owner, 2026-11-28, on the CRM:** "Same thing: the CRM module uses the communication API; update the OpenPMS roadmap", and "OpenPMS has
  native softphone with local config to toggle. communication API is for call log, texting, etc". The roadmap's CRM item now builds on
  the OpenPMS API's communication part, with a native softphone turned on per workstation ([roadmap.md](../roadmap.md), "CRM: leads,
  calls and texts").
- **Owner, 2026-11-28, on CareCredit:** "Rebuild it (vendor-direct list is right)". The decoupling plan's "cut CareCredit" is superseded;
  the four 25.2/25.3 CareCredit items return to its vendor package ([specs/port-backlog.md](../specs/port-backlog.md)).
- **Owner, 2026-11-28, on the BCBS Georgia dial-up path:** "Cut it". Reconfirmed on 2026-11-29 ("Yes cut it. It still stands"; the reason: "it requires a modem. Modem is obsolete") after a look at Open Dental's public manual page for
  BCBS Georgia e-claims, which lists it as a direct carrier and says nothing of how claims are sent or of the service's status. This is a deliberate removal: the BCBS Georgia clearinghouse bridge
  and its dial-up terminal (`TerminalConnector`, the `SerialPort` use for it) are to be removed in a package of their own, with its tests
  and a full build. **Done (2026-11-29):** package BCBSGA-CUT removed them; a clearinghouse whose Comm Bridge is still BCBSGA loads and
  saves, and its sends are refused with a message ([specs/remove-bcbs-georgia-dialup.md](../specs/remove-bcbs-georgia-dialup.md)).
- **Owner, 2026-11-28, on Open Dental's local REST API:** the program's server component is the OpenPMS API, a published specification of
  its own ([OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API)); Open Dental's local API and API Service stay removed
  ([specs/decoupling-plan.md](../specs/decoupling-plan.md), ODApi row; [specs/port-backlog.md](../specs/port-backlog.md)).
- **Owner, 2026-11-29, on permissions for the OpenPMS API's features:** "Add fork-only permissions for each (contacts,
  recordings, workflow setup, analytics drill-down)". Four new fork-only `EnumPermType` values are to be added, in
  the fork's own number range: `CommContacts` (communication contacts, notes and the follow-up inbox),
  `CallRecordingListen` (call recordings; voicemail needs no permission, owner 2026-11-28, below), `WorkflowSetup` (the API's scheduled work) and
  `AnalyticsDrillDown` (the patients behind an analytics figure). The API's specification already names them
  ([OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API), `docs/decisions.md`). Added by
  package API-PERMS as `EnumPermType` 10200 to 10203 in the fork range 10200-10249, with the security tree and an upgrade grant step
  ([specs/openpms-api-permissions.md](../specs/openpms-api-permissions.md)); the owner is asked to confirm the upgrade grants of its
  section 5 (in particular, no grant of recordings). **Answered for recordings on 2026-12-05** (next item).
- **Owner, 2026-12-05, on who may listen to call recordings after an upgrade:** "Admin group should get it by default. fix this" (the
  owner had read that the new permission is granted to nobody, so nobody can play recordings until an administrator ticks it in
  Security). Fork step 2026120520 gives Listen to Call Recordings to every user group that has Security Admin, once per database, as the
  routine maintenance grants do; the other groups get it when an administrator ticks it
  ([specs/openpms-api-permissions.md](../specs/openpms-api-permissions.md), section 5).
- **Owner, 2026-11-28, on whether listening to voicemail needs the same permission as call recordings:** "Separate". Voicemail and
  call recordings are different permissions: voicemail audio was to come with CRM access (`CommContacts`); `CallRecordingListen` covers
  recordings of calls only. **Superseded the same day** (next item) for voicemail.
- **Owner, 2026-11-28, then:** "Everybody should be able to listen to voicemail." Voicemail needs no permission at all: any signed-in user
  can listen to it. This supersedes "voicemail comes with `CommContacts`"; `CallRecordingListen` still covers call recordings only.
- **Owner, 2026-11-28, on whether the OpenPMS API should write the security log's hash** (`securityloghash`, which the Audit Trail
  checks and which 0.1.1's removal of tamper detection kept): "Remove it for API. Add roadmap in openpms to also remove it." The API writes
  security-log entries without `securityloghash` rows, and the program is to remove the security log's hash too
  ([roadmap.md](../roadmap.md), "Smaller items").

## The database code on any system (2026-11-28)

- **Owner, 2026-11-28, on where the database code runs:** "For SQL, it shouldn't be window or Linux. It's just talking to Maria. Should
  work anywhere." Asked how, the owner chose **a cross-platform database library**: the schema, the database upgrade (Open Dental's frozen
  convert chain to 24.3.63, adoption, the fork migration steps), the new-database generator (`tools/DevDbTool --export-init-sql`) and the
  database tests move into plain .NET 10 libraries (`net10.0`, no Windows Desktop), which build and run on Linux, Windows or any system
  with MariaDB 10.11, and the Windows program keeps calling them. Designed in
  [specs/cross-platform-database.md](../specs/cross-platform-database.md).
- **Owner, 2026-11-28, on the design's questions:** Q1, a Unix socket counts as "this computer" in the connection rule: "yes" (asked what
  it is for: local development and tests on Linux). Q2, databases older than Open Dental 7.4.7 are upgraded by the Windows program only:
  "Yes, Windows only". Q3, DevDbTool framework-dependent, and Q6, a Linux check on GitHub Actions: yes (proposed as the default, not
  objected to). Q4, MariaDB on Linux: "It's okay. Just keep as is" (the distribution's 11.8 for development, the gate on 10.11, the
  default table-name case). Q5, the other database suites: "Don't use Windows only logic": the business library itself becomes portable,
  with what needs Windows Forms or GDI+ moved into Windows libraries; planned next, after XDB-7.
- **Owner, 2026-11-28, superseding the library design:** asked whether the program's .NET code should run on Linux at all, or database work
  should be plain SQL ("Why?"), the owner chose plain SQL: "yes, go with your recommendation. DO NOT try to run dotnet on linux". New fork
  steps are `.sql` files; `new-database.sql` and the database checks are made with MariaDB and small scripts; the existing C# upgrade code
  stays on Windows. Q1 to Q5 above were answers to the library design and no longer apply, except that development may use MariaDB 11.8 with
  the gate on 10.11. [specs/cross-platform-database.md](../specs/cross-platform-database.md) is rewritten for it.

## Analytics on the project site (2026-11-28)

- **Google Analytics on the project site.** **Decided (2026-11-28):** "set up google analytics for OpenPMS-Dental", then "the github
  page". The project site (`site/`, GitHub Pages) carries the Google Analytics (GA4) tag once the repository variable
  `GOOGLE_ANALYTICS_ID` holds the measurement ID; the deploy (`.github/workflows/pages.yml`) adds it, as it does the search engine
  verification tags, and leaves it out while the variable is empty. The program itself is unchanged: it never phones home.

## Security by obscurity (2026-11-28)

- **Owner, 2026-11-28:** "General security rule: remove security by obscurity. Openpms doesn't do this today, but we want to move towards
  it. Update everywhere". In the repository's rules (CLAUDE.md, Security); what the program relies on today is listed in
  [roadmap.md](../roadmap.md), "Remove security by obscurity", and removed over time, each item with its own design.
- **Owner, 2026-11-28, on when:** "security by obscurity: keep OpenPMS as-is for now. I'd be fixed when the client becomes a thin client.
  until then don't need to fix", then, clarified: "I meant for 3p credentials and secrets, leave it as is. 7, 10, 8, 9 don't fall into
  this." The stored credentials and secrets (inventory items 1 to 6) wait for the thin client; the signatures (7), the security log's
  hash (8), the permissions only hidden (9) and the permissions checked only in the client (10) are planned.
- **Owner, 2026-11-28, on the shared database account** (inventory item 11): "Every workstation holds the shared database account: this
  is fine". Not an item to remove.
- **Open question (HQPERMS, 2026-11-29): Edit Read Only Tasks.** Item 9 reserved 17 of Open Dental's HQ-only permissions; the 18th,
  `EditReadOnlyTasks`, guards something in every office (a holder may change, send and edit other users' tasks), and Set All grants it,
  though the Security window does not show it. Show it in the security tree (under Tasks), or reserve it too (administrators then lose
  that right)? **Answered 2026-11-29:** "Show it under Tasks": shown under Tasks after Task Edit and in the audit trail filter; nobody's
  rights change ([specs/reserved-hq-permissions.md](../specs/reserved-hq-permissions.md))


## The program's API mode (2026-11-29)

The five questions of [specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 9, answered by the owner on 2026-11-29:

- **Routing:** "Office-wide switch". An administrator turns each area on in Setup, only when the server serves it; it applies to every
  workstation, so a table never has two writers. Superseded on 2026-12-05: an area routes with its release, on every computer, with no
  switch ("Areas moved to the API switch with their release" below).
- **The API down:** "Unavailable until back". A routed area shows that the API is not answering; nothing falls back to writing the
  database; the rest of the program keeps working.
- **An edit saved first on another computer:** "Refuse with a message". The second save is refused and the user reopens the record (the
  API's `If-Match`/`412`); the last save no longer wins silently in a routed area.
- **Workflow alerts:** "All see, Setup acknowledges". Every user sees the alerts and the toolbar count; users with Workflow Setup
  acknowledge them.
- **Workstation certificates:** "All work stations share the same cert. Same as for db cert". The API connection uses the one shared
  client certificate the database connection already uses (owner decision Q2 of the database connection security,
  [admin/db-connection-security.md](../admin/db-connection-security.md), section 3), chosen by the same thumbprint; no second certificate.
- **Order of the move to the API:** "For switching to API settings ordering. We'll start with new features". The features built on the
  OpenPMS API, whose data the API owns from the start (workflow alerts, the CRM's communication, its other new parts), come first;
  moving existing tables to the API comes after them, in an order the owner confirms when the first move is planned. This changes the
  order of the API proposal's section 8 for the program ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), sections 1 and 8).
- **Front desk devices and tablet PINs:** "This should be in openPMS windows app. Crm webpage is only for crm function only.", and on
  moving the CRM, the website and the tablets onto the API: "Wait for the Windows app" (2026-11-29; recorded in the Architecture
  repository's decisions log, b63c85d, and relayed by the session building the API). Shared-device setup and tablet PINs become the
  program's Front Desk Devices window, through the API's `frontdesk` part; it is package API-1, after the API connection
  ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), sections 3.8 and 8).
- **Shared devices are the practice's:** "Tablet doesn't belong to each staff. The are a couple for the whole practice to use." (2026-11-29,
  relayed by the session building the API). A staff PIN belongs to the person and works on every shared device; the program says "your
  PIN for the shared devices", never "your tablet".

## The CRM and scribing designs (2026-11-29)

The questions of [specs/crm.md](../specs/crm.md) and [specs/scribing.md](../specs/scribing.md), section 9 of each, answered by the owner
on 2026-11-29. Where an answer named the office's own phone carrier, the name is left out here (tracked files stay practice-neutral).

CRM:

- **Where the CRM lives:** "New module".
- **Softphone credentials:** "Will generate a single one and all workstations share." One SIP account for the practice; every
  workstation's softphone registers with it. Superseded the same day (below, "The softphone's SIP devices").
- **Incoming calls:** "Every softphone".
- **Call recordings:** "[The phone system] handles it. It's out of your scope".
- **911 from the softphone:** "Out of your scope. [The office's carrier] has it set up already". The softphone dials emergency numbers like
  any other; emergency calling is the phone system's and its carrier's.
- **Texts:** "API should cover this. It has integration with [the office's carrier]". The provider is the API's integration.
- **The SIP library:** "Check reviews for these sip libs. Pick a solid one". Chosen: PJSIP (GPL v2 or later), built from source, called
  through a thin P/Invoke layer over its C interface ([specs/crm.md](../specs/crm.md), section 4).

Scribing:

- **What is recorded:** dictation only.
- **Summaries:** "Will use Anthropic API". A later package (SCRIBE-3), off until the office turns it on, designed before it is built.
- **Audio:** dropped after insert.
- **Installing the model:** "Should be part of the setup for openPMS". The default model ships in the program's setup package.
- **Hardware:** "GPUs available".
- **Voice perio charting:** "Move to Whisper later" (SCRIBE-4).
- **Third-party libraries, 2026-11-29:** "Declare as dependence if possible. Don't copy source" (on the softphone's and dictation's
  libraries), and "Use gh dependency". Whisper.net and its runtime become declared NuGet packages; PJSIP, which publishes no package,
  is a GitHub dependency: its official repository at a release tag pinned by commit SHA, fetched into the build's offline package folder,
  its source never committed
  ([specs/crm.md](../specs/crm.md) and [specs/scribing.md](../specs/scribing.md), section 4 and section 2). Added to CLAUDE.md as a standing rule
  for new dependencies; the existing `third-party/` submodules (PDFsharp, WeCantSpell.Hunspell) are references, not copies, and are unchanged.
- **Which dependencies come from GitHub, 2026-11-29:** asked "Can you use gh dependency for all?", the owner chose "Native via GitHub,
  .NET via NuGet": native libraries the program builds (PJSIP, whisper.cpp) are GitHub dependencies pinned by tag and commit; .NET packages
  stay on NuGet, locked by version and content hash; PDFsharp and WeCantSpell.Hunspell stay git submodules. Dictation then used
  whisper.cpp from GitHub (superseded the same day: Whisper.net from NuGet, below) ([specs/scribing.md](../specs/scribing.md), section 2).
- **The nightly build's pre-release, 2026-11-29:** the repository's releases became immutable and its tag creation restricted, so the
  nightly build could no longer replace its `nightly` pre-release (the run of 2026-11-29 built the setup but failed to publish it). The
  owner chose "Workflow download only": `nightly.yml` keeps building `main` every night and keeps the setup as the run's download for 7
  days; it no longer makes a pre-release ([develop/release-process.md](../develop/release-process.md), "The nightly build").
- **Dictation's safeguard, 2026-11-29 (superseded the same day, below):** asked about Whisper.net against whisper.cpp, the owner chose
  "Add a small C shim": the program's
  own short C file, compiled against the pinned `whisper.h`, exposes flat functions, so a whisper.cpp upgrade that changes its settings
  struct fails to compile instead of crashing; no whisper.cpp struct is declared in C# ([specs/scribing.md](../specs/scribing.md), section 2).
- **Dictation uses Whisper.net, 2026-11-29:** "If we are redoing the work of whisper.net. Maybe we should consider just use it". The
  program uses the Whisper.net NuGet packages (a .NET package, so NuGet under the dependency rule) with its Vulkan and CPU runtimes; the
  C shim over whisper.cpp from GitHub becomes the fallback if Whisper.net falls behind or stops being maintained
  ([specs/scribing.md](../specs/scribing.md), section 2). This supersedes the two entries above on whisper.cpp from GitHub and the C shim.
- **Click to call everywhere, 2026-11-29:** "Once softphone is in. Should do UI audit so we get click to call everywhere. This is enabled
  when softphine is enabled on the workstation." A package of its own, CRM-3c, after the softphone core (CRM-3a): every window that shows a
  phone number gets click to call, only on workstations whose softphone is on ([roadmap.md](../roadmap.md), "CRM: leads, calls and texts").
- **Shared-device PINs, 2026-11-29** (recorded in the Architecture repository's decisions log, relayed by the session building the API): a
  staff member's PIN is assigned by the API, never chosen (choosing could reveal another's through "PIN in use"); a random unique 6-digit
  PIN, returned once. "have a way for staff to get new pin if they forget it in openpms windows app": the program's User menu gets "Get a
  new PIN for the shared devices", shown once, the old PIN stops working and the person's device sessions end; an administrator can do the
  same for another user ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.8).
- **Behaviour values are settings, 2026-11-29** (a common rule in every repository's CLAUDE.md): "The 8 PM–8 AM setting should be extracted
  as settings in openPMS. Apply this type of extraction in the future too." For the program's API mode: the API's own settings (quiet hours,
  alert delays, shared devices, forms, scheduling rules, patient self-service) are edited in Setup > OpenPMS API > Practice settings
  through the API's settings operations, package API-SET ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.10).
- **The Workflow window, 2026-11-29** (the Architecture decisions log, relayed by the session building the API): "Open PMS Windows app would
  also show what workflow is on and settings associated with them." Package API-2, the Workflow window: the API's jobs on or off with their
  settings, preview, templates, the workflow settings, runs, history and alerts ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md),
  section 3.7); the separate Workflow Alerts window becomes its Alerts tab, with the toolbar count.
- **API-0's questions, 2026-11-29** ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 9, questions 6 to 9): the
  specification's licence: "Keep GPL-3.0-only" (superseded on 2026-12-05: AGPL-3.0-or-later, below); the shared certificate and who the user is: "These are different things. The cert is for
  openPMS to API auth. User perm is gated by ad cred"; the connection settings tool keeps saving the API address; "TLS 1.3 only" (API mode
  needs Windows 11 or Windows Server 2022 and later).
- **The API address, configured like the database, 2026-11-29:** "Setup > OpenPMS API: why not configure API endpoint the same way db is
  configured." The workstation's API address moves to where the database connection is set: the setup package's connection page (with
  `/APIADDRESS=`) and the connection settings tool's window (address, certificate fingerprint, Test); the program's Setup > OpenPMS API
  window, built in API-0, is removed (package API-0b; [specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.9).
- **The softphone's SIP devices, 2026-11-29:** asked to "Check [the phone system's] documentation": it documents one third-party device,
  with its own SIP credentials, per phone, ringing together through a ring group; several registrations of one account are not documented
  and may conflict, and a third-party phone that requires SRTP fails inbound calls. The owner chose "One device per workstation": a third-party
  device per workstation in a ring group, each workstation keeping its own credentials; SRTP optional by default (Off since 2027-01-01, below) and the transport a
  setting ([specs/crm.md](../specs/crm.md), section 4).
- **Sensor settings per device, DEVSET's calls, 2026-11-29:** all three confirmed as built: shared settings changed outside Open PMS (or
  unreadable) refuse capture until reviewed and saved ("Refuse until fixed"); every Capture settings save stores the device ("Yes, every
  save"); unticking Shared lets another computer's old value apply there, with a notice asking for a save ("Old value applies, notice asks
  for save") ([port-notes/DEVSET.md](../port-notes/DEVSET.md)).
- **The CRM module, CRM-1's questions, 2026-11-29:** refreshing (every 60 seconds, a setting) keeps a session alive "Only while active":
  after 10 minutes without keyboard or mouse (a setting) it stops, as the API mode design's sessions expect, and resumes when the user
  returns; and "Yes, add NAudio" (MIT, from NuGet) to play voicemails and call recordings ([specs/crm.md](../specs/crm.md), section 11).
- **The CRM's contacts: what the API derives, 2026-11-29** (the Architecture decisions log, relayed by the session building the API; on
  CRM-1's spec gaps): "Crm should know whether it's scheduled or not. Contacted, comm should go through openPMS anyways. Do we know
  contacted or not?" The pipeline stages stay as the API has them; each contact gets facts the API derives and staff never set: Contacted
  (not yet, tried, reached, with when) and Booking (none, scheduled, first visit done, with the appointment), both shown and filterable.
  Also decided there: a practice-set list of lead sources (filter, sort, counts for reports), an event stream for staff clients (polling
  stays the fallback), editing one's own note needs only Communication Contacts, calls and voicemails carry the contact's name, and list
  items carry their ETag ([specs/crm.md](../specs/crm.md)).
- **The merged packages' open points, 2026-11-29** (asked after CRM-1 windows, API-1, API-2, CRM-3a and SCRIBE-0 were merged into `main`):
  - SCRIBE-0 keeps `Microsoft.Extensions.AI.Abstractions` at 10.2.0, the version Whisper.net 1.9.1 was built and tested against, though
    11.0.1 is out: "2 ok", an exception to "newest stable" ([port-notes/SCRIBE-0.md](../port-notes/SCRIBE-0.md)).
  - The softphone's settings: "Setup > Softphone yes": they stay in the program's Setup > Softphone, saved by starting Open PMS - Dental as
    an administrator, not moved to the connection settings tool ([specs/crm.md](../specs/crm.md), section 4.1.4).
  - Windows Defender Firewall: "Add firewall too": the setup adds an inbound rule for the program on private and domain networks, so
    Windows does not ask on the softphone's first start; the uninstall removes it ([specs/crm.md](../specs/crm.md), section 4.1.4).
  - The office's own phone system, named in the CRM design, roadmap, how-to and release notes: "Yes move to private repo". The product
    describes any phone system that accepts a third-party SIP device; the office's system, its setup and what is known of its TLS and
    SRTP for third-party devices are in the office's private repository.
- **Microsoft 365, About and the API's certificates, 2026-11-29:**
  - Large messages: "ms 365 keep the setting". The setting **Large messages (Mail.ReadWrite)** comes back with its check box in Setup >
    Program Links > Microsoft 365 email, off by default (the vendor fix of 2026-10-19 that never reached `main`;
    [specs/vendor-direct/microsoft-365.md](../specs/vendor-direct/microsoft-365.md), 7.3 question 3).
  - Help > About: "about should have something to mention copyright to openpms". The program's own line reads "Copyright (C) 2026 Open
    PMS - Dental contributors" (a range from 2027), beside the attribution to Open Dental; the window's placeholder texts say the same, so
    a picture drawn without the program's start-up shows them too.
  - The API server's certificate: "for api server cert, shouldn't it be a file just like mariadb's?" It is: the API service reads its
    certificate and key from PEM files signed by the office CA, as MariaDB does; a workstation checks it against the same office CA file
    the database connection uses (`/DBCA=`) and presents the database's client certificate. No separate file is added.
- **Today's window galleries, 2026-11-29:** "rest of the UI approve" and "softphone approved": API-0b, API-1, API-2, SECLOGHASH and
  CRM-3a's window pictures are approved (104 rows in `tests/WindowChecksTests/UiApproved/approved.tsv`; DEVSET's pictures were lost and
  are not in it). The CRM module (CRM-1) is not: "For CRM UI. Make it close to the CRM website. That's what the staff is familiar with."
  Then: "doesn't have match 100%, but flow navigation should be very samiliar". Its windows are redesigned so the flow and navigation
  follow the office's CRM website (where things are, what leads to what, the words staff know); the look need not match it exactly. Then
  they are drawn and reviewed again.
- **CRM-1b's questions, 2026-11-29:** "All as recommended" ([specs/crm.md](../specs/crm.md), 12.15): the Calls and Voicemail tabs stay,
  after All; one **Add to Open PMS...** window replaces Make patient and Link to patient; lists page with **Previous** and **Next**, as the
  website does; **On a call now** is read every 10 seconds while the Inbox tab is on screen; the inbox's wait colours become a practice
  setting the OpenPMS API keeps and the website shares (Setup > CRM until the API serves it); no desktop notification for now; the inbox's
  Why and Assigned to filters stay, after the website's controls; the specification pin moves first, in a package of its own; and the
  program's own settings move out of Open Dental's `preference` table into a fork table of their own, starting with the CRM's (the other
  `Fork*` preference rows follow over time, listed on the roadmap).
- **The Microsoft 365 setup and About gallery, 2026-11-29:** "Ui approved": G-MS365-ABOUT's four after pictures (100% and 150%) in
  `approved.tsv`.
- **Scribing redesigned, 2026-11-30:** the transcription host: one computer with a GPU serves the practice: "On each workstation, it only
  records and save the recordings to the samba share and have metadata in API. Then a separate program on [that computer] calls API and
  retrieves recording. Then speech to text. Then Anthropic API to summarize." Structured uses: "Scribing has a few uses: perio charting ->
  this inputs structured data into openpms. Treatment plan too how to go from speech to structured data into openPMS". Dictation and
  ambient: "I think hybrid makes sense." Then: "Write design now given what we discussed." The model is installed with the transcription
  service, not in the program's setup (superseding "Should be part of the setup for openPMS"); ambient recording is opt-in for
  consultations, superseding "dictation only" ([specs/scribing.md](../specs/scribing.md), sections 2, 9 and 14).
- **Scribing's questions, 2026-11-30** (answered as cards): the default model large-v3 q5_0 ("large-v3 q5_0 (Recommended)"); unreviewed
  audio deleted after "7 days (Recommended)"; handheld dictation microphones first; ambient recording offered on consultations, new-patient
  exams and emergency or limited exams; the API's speech part requested "Send now (Recommended)". The answers about the office's own
  agreement with Anthropic, its transcription computer and its microphones are in its private records ([specs/scribing.md](../specs/scribing.md), 15).
- **The transcription service does one thing, 2026-11-30:** "Keep the program in this computer simple, all it does is process the speech to
  text queue". The service only claims jobs, transcribes and posts the text (and deletes closed jobs' audio); the rule-based readers run in
  Open PMS on the workstation, and Claude's drafts are made by the OpenPMS API, which holds the Anthropic key
  ([specs/scribing.md](../specs/scribing.md), section 2).
- **Priorities, 2026-11-30:** "Let's focus on getting crm done first". The CRM packages (CRM-1b, CRM-3c, CRM-3b, CRM-2) go first;
  scribing (SCRIBE-1 on) waits until after them.
- **Click to call everywhere, CRM-3c's questions, 2026-11-30** (answered as cards): "Yes, all numbers (Recommended)" for the call lists
  and the lists without a number; "Disabled, with reason (Recommended)" while the softphone is on but not connected; extensions "On a
  button press (Recommended)"; a dial prefix "Yes, optional setting (Recommended)" ([specs/click-to-call.md](../specs/click-to-call.md),
  section 14).
- **Who is calling, CRM-3b's questions, 2026-11-30** (answered as cards): the dial prefix's one home is "The API (Recommended)" (Setup >
  Softphone edits the API's per-workstation softphone record; CRM-3c keeps no local prefix); answering does not open the chart ("No, a
  button (Recommended)"); calls answered at a workstation's softphone are reported ("Yes (Recommended)") ([specs/crm.md](../specs/crm.md),
  13.12).
- **Typed numbers and the dial prefix, 2026-11-30** (card): "Don't double it (Recommended)": a typed number that already starts with the prefix is dialled with the prefix once ([specs/crm.md](../specs/crm.md), 13).
- **Texts, CRM-2's questions, 2026-11-30** (answered as cards): reply from the inbox by opening the contact ("Open the contact
  (Recommended)"); templates "Include"; "Asked not to be texted?" ("Yes (Recommended)"); pictures received "View and save to chart
  (Recommended)"; Open Dental's own patient text window: "Replace it with CRM-2's band"; with the send switch off, "Show why
  (Recommended)" ([specs/crm.md](../specs/crm.md), 14.18).
- **CRM-1b gallery approved, 2026-11-30:** "Approve gallery" (all 45 states at 100% and 150%, including the inbox's empty band under its
  buttons and the narrow Latest column cut with "..." and shown in full on hover); rows `G-CRM-1b` in `approved.tsv`.
- **CRM-2 gallery approved, 2026-11-30:** "approve text gallery" (all 31 states at 100% and 150%, including the contact window's History list
  filling down to its buttons); rows `G-CRM-2` in `approved.tsv`.
- **Click to call and who is calling galleries approved, 2026-11-30:** "window gallery approved" (CRM-3c's 60 states and CRM-3b's 30, at
  100% and 150%, including the softphone window's band rows kept empty when no call is up); rows `G-CRM-3c` and `G-CRM-3b` in
  `approved.tsv`.
- **A release with the CRM, 2026-11-30:** "Yes, after the fix (Recommended)". What comes next: API-SET, the Practice settings sections
  for forms, online scheduling and patient self-service ([specs/openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.10); a
  practice's OpenPMS API starts with its own values for them, so they are not needed in the program first.
- **Release 0.2, 2026-11-30:** "Yes, after the fix (Recommended)": a tag `v0.2` on `main`, built from the tag (no release branch).
- **New features take the API path, 2026-11-30** (a standing rule; the owner asked for it to be paraphrased here): for every new feature from
  now on, the program chooses the OpenPMS API over the direct database path, which is how it becomes a thin client over time. In
  CLAUDE.md ("New features take the API path") and the roadmap. Qualified on 2026-12-10 (below: "New areas go through the API;
  existing areas move to it whole").
- **Release 0.2 published without the elevated install test, 2026-11-30:** "publish without the test". `tools/Test-Installer.ps1` was not
  run for 0.2; the setup was built from the tag `v0.2` on GitHub and its SHA-256 checked against `SHA256SUMS.txt` before publishing.
- **Docs pictures for 0.2 approved, 2026-11-30:** "approve the gallery": the redrawn connection settings and adoption how-to pictures, and
  the project site's three new screenshots (the CRM inbox, a contact with texts, the incoming-call notice).
- **Where UI elements go, 2026-12-02:** "we want the UI to be more consistent. Just having everything show up everywhere in all modules
  defeat the purpose. should have an organization strategy"; "have a design yes. but don't change OD's existing stuff b/c we want to keep
  staff familariarty. This design the rule for future UI elements"; "future UI element and stuff we have added from OD". The design's
  questions, as cards: Workflow "Split (Recommended)"; toolbar counts "Yes, at most three (Recommended)"; CRM settings "Move to Setup > CRM
  (Recommended)"; visibility "Hide only if unusable (Recommended)"; the Communication button "Keep both"; moves staff of 0.2 notice "Yes,
  with a notes line (Recommended)" ([specs/ui-organization.md](../specs/ui-organization.md)).
- **No backwards compatibility for 0.2's places, 2026-12-02:** "staff haven't really used 2.0 yet. no backwards compatibities needed"
  (0.2): the program's own UI elements move to fit [specs/ui-organization.md](../specs/ui-organization.md) without a transition.
- **Practice settings with no section, 2026-12-02 (card, after UI-ORG-1 was built):** "Hide until API-SET (Recommended)": Setup > OpenPMS
  API > Practice settings is hidden until API-SET adds its first section, and Setup > OpenPMS API with it while that is its only item
  ([specs/ui-organization.md](../specs/ui-organization.md), question 8).

## The CRM's strips and counts, and where Workflow is found (2026-12-02)

- **The CRM's action strip and counts, 2026-12-02:** "UI improvements in CRM: 1. action tool bar on the bottom too hard to find. Move to
  top 2. count for each category doesn't get refreshed after action". Built as CRM-1c ([specs/crm.md](../specs/crm.md), 12.16;
  [port note](../port-notes/CRM-1c.md)): every CRM list's action strip sits directly above its rows, the boxes in place open under the list,
  the paging stays under the list; the practice's CRM website counts only its Inbox, so the program's one count (the Inbox tab and the
  toolbar's Inbox) is read again from the API right after every action. Its gallery waits for the owner's review (approved the same day,
  below).
- **Where the Workflow window is found, 2026-12-02:** "could there be a reason that the workflow button doesn't show up in manage module?",
  and "yes" to Setup > Manage > Workflow shown whenever an OpenPMS API address is set, plus a button in the Manage module.
- **No new entry points before a navigation design, 2026-12-02:** "we want the UI to be more consistent. Just having everything show up
  everywhere in all modules defeat the purpose. should have an organization strategy". So the Manage module button was not added and no
  other entry point is: only Setup > Manage > Workflow is shown whenever an API address is set (the window says why when the API cannot
  serve workflow), and the alert poll's first run is prompt after sign-in (API-2b, [specs/openpms-api-mode.md](../specs/openpms-api-mode.md),
  3.7.1). Where Workflow finally lives follows a navigation design the owner reviews first.
- **The CRM button covered by the signal lights, 2026-12-02:** "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc".
  The CRM button takes its slot when the CRM becomes available, after the main window's first layout, and the lights were not laid out
  again. Fixed in CRM-1c ([port note](../port-notes/CRM-1c.md)): the module bar raises `SlotsChanged` when a button takes or gives up its
  slot, and the main window lays out again, for any module button.
- **CRM-1c gallery approved, 2026-12-02:** "approve" (the action strip above each CRM list, the boxes in the strip's row, the left bar's
  signal lights under the CRM button, the Workflow window's empty state); rows `G-CRM-1c` in `approved.tsv`.
- **Staff requests may replace Open Dental's behaviour, 2026-12-02** (as cards, on five requests from staff): "Obey what staff wants.
  change my earlier rule. You can replace OD" (this changes the rule of the same day that kept Open Dental's own elements untouched:
  they stay as they are unless staff ask); "Design now, build after (Recommended)"; first: "all of them". The requests: blockouts dragged
  and edited by double-click on the schedule; images unmounted to single images and grouped into a mount; modules open side by side;
  chart notes edited in place in the Chart module, the edit window on the right-click menu; Edit Claim's payment and write-off per
  procedure in place, and Edit Claim not blocking the program (package FB-2).
- **FB-2's designs, 2026-12-02** (as cards): chart notes in a pane under the grid; the right-click menu with Edit, Auto Note, Add and
  Delete; double-click edits in the pane with an office-wide setting for the old window; save on leaving ([specs/fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md)).
  Blockouts: double-click on the top band edits, lower books; "Move blockout?" asked; dropping over appointments allowed after a warning;
  an emptied mount deleted unless it has a note or drawings ([specs/fb2-blockouts-and-mounts.md](../specs/fb2-blockouts-and-mounts.md)).
  Modules: "Own window (Recommended)", opened by "Right-click or Shift+click", reopened at sign-in, always the current patient
  ([specs/fb2-modules-side-by-side.md](../specs/fb2-modules-side-by-side.md)).
- **UI-ORG-1 gallery approved, 2026-12-02:** the WinForms half ("approve gallery") and the WPF half ("approve WPF"): Workflow split into
  its daily part and Workflow Setup, the toolbar's counts together, the CRM's setup in Setup > CRM, the fork's elements shown from
  sign-in; rows `G-UI-ORG-1` in `approved.tsv`.
- **The sensor's display image beside the 16-bit original (IMG-DISP), 2026-12-02** (as cards): the working image in the mount is the
  source's enhanced 8-bit image, the 16-bit original kept in a raw category ("Enhanced picture (Recommended)"); a rotated or mirrored
  display image is paired anyway, shown as the source made it ("Pair it anyway (Recommended)"); deleting either image deletes both
  ("Always delete both"); the two device settings are shared in the database ("Shared in the database (Recommended)")
  ([specs/xray-display-rendering.md](../specs/xray-display-rendering.md)). Design only; not built until the owner says so.
- **Signing happens on the tablet, 2026-12-02:** on the FB-2a mock: "the signature window is not useful b/c patient can't sign direclty
  on the openpms computer. They sign on the tablet. We should think about OpenPMS program and tablet, but not in this session today". The
  note pane's signature box is not settled; the program and the tablet are to be designed together later ([specs/fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), section 11).
- **No signature box in the chart note pane for now, 2026-12-02:** "remove the signature box for now" (FB-2a design and mock updated; a note
  that needs signing is signed in Edit Procedure as today).
  On 2026-12-02 the owner approved building it: "build it". Built as IMG-DISP-1 and IMG-DISP-2
  ([IMG-DISP-1](../port-notes/IMG-DISP-1.md), [IMG-DISP-2](../port-notes/IMG-DISP-2.md)).
- **IMG-DISP gallery approved, 2026-12-02:** "approve IMG" (Capture settings with the display image and the originals category, Test
  capture, the capture session, Image Info's link, the new-category prompt and the delete question); rows `G-IMG-DISP` in `approved.tsv`.
- **FB-2, round 2: staff's look at the mocks, 2026-12-02.** Chart notes: "the area to edit notes is too small"; "the notes are editable
  directly in the Default View area" (typed in the Progress Notes list itself, not a pane). Signing: "only one signature is needed and it's
  the doctors signature"; "patients don't need to sign any notes. patient only signs consents and other forms through the tablet. we can
  design openpms and tablet app intergration in the future"; as cards, the doctor signs with "Right-click > Sign (Recommended)", and Group
  Note's second signature box "Hide it by a setting (Recommended)". Main window: "most modules are only taking up half screen on the left,
  while the right side is empty space. I want the right side of the screen to show any of the other modules. Make it customizable"; as
  cards, the right side and the own window both ("Both (Recommended)"), the right side's module "Per left module (Recommended)". Blockouts:
  on "Move blockout?", "no i don't need another thing to click. just drag and drop is fine". Approved: "Progress notes right-click menu",
  "Claim payments typed into Edit Claim", "Edit Claim in its own window", "A blockout dragged on the schedule", "Double-click zones on a
  blockout", "Images out of a mount", "Several images selected, Group into Mount...", "The Group into Mount window", "Open a module in its
  own window" (each "- approved"), "A module that is in its own window approved", "Family and Account side by side approved"; the round 2 mocks (chart notes in the list, Sign Note on the menu, the Sign Note window, the right side of the main window): "all approve" ([FB-2a](../specs/fb2-chart-notes-and-claims.md), [FB-2b](../specs/fb2-blockouts-and-mounts.md),
  [FB-2c](../specs/fb2-modules-side-by-side.md)). Design only; nothing built.
- **Windows beside the program (FB-2d), 2026-12-02:** "can you apply what you did here 'Edit Claim in its own window' to other windows
  that open. such as perio chart."; as cards, all nine windows offered (Perio Chart, Lab Case, Anesthetic Record, Commlog, Insurance
  Plan, Edit Patient, Edit Procedure, Edit Appointment, Payment); on a patient change in the main window such a window "Closes, asks to
  save"; found from the taskbar ("Taskbar only (Recommended)") ([specs/fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md)).
  Design only. Also as cards: Edit Claim and the Ortho Chart follow the same rule on a patient change ("Yes, same rule (Recommended)"),
  which replaces Edit Claim's first answer (kept its patient) and Open Dental 25.3's Ortho Chart behaviour; more windows are added "When
  staff ask (Recommended)", with the owner's approval each time.
- **Perio Chart full screen, 2026-12-02:** "the periochart window is too small, hard to see. make the text bigger and the window full
  screen" (FB-2d, section 3.1: opens maximised, the chart and its text grow to fill the height; design and mock only). Then: "I want
  the the squares where numbers are entered in the perio chart to be winder and the font bigger" (the squares fill the width, about twice
  as wide; the typed numbers about 13 point instead of 7). Approved: "approve perio chart design".
- **Release 0.2.1, 2026-12-02:** "do 0.2.1 release now": a tag `v0.2.1` on `main`, built from the tag (no release branch).
- **Release 0.2.1 published without the elevated install test, 2026-12-02:** "Publish now". The setup was built from the tag `v0.2.1` on
  GitHub and its SHA-256 checked against `SHA256SUMS.txt` before publishing.

## Edit Claim: one person at a time (2026-12-03)

Asked what Save Payment should do when another workstation changed a claim's procedures while someone was typing a payment into Edit Claim
(FB-2a.5), the owner answered: "do not allow another person to edit claim, while someone is already editing claim." A claim open for editing is by that user until the window closes; the design of that hold comes with Edit Claim's own window (FB-2d-1,
[fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md)) and goes to the owner before it is built.

Asked whether a group note can be edited in Progress Notes (it could only be edited in the Group Note window), the owner answered: "yes, i
want group notes to be edited in the progress notes, same as individual prcedures". Designed as section 3.6 of
[fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), with mock 7, for the owner's approval before it is built.

On the mock of a long group note, whose box scrolled past half the list's height, the owner: "i don't want a scrolling box. it shoud grow
to it's full size. only the main Progress Notes should scroll". Built for every note typed in its row (procedure and group notes share
the box): section 3.2 of [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md).

Shown mock 7 (a group note typed in its row, growing to its full size), the owner: "ok, looks good". Then, to the open questions (a new
group note in its row or in the Group Note window; the second signature only in the window; Edit Claim's staged payment shown by shaded rows,
an italic Received status, or both; the Signed column's wording): "A new group note: open it for typing in its row. sign it only in the
Group Note window. Edit Claim, both. Change to unsigned." So a new group note opens for typing in its row (Esc removes it, as the window's
Cancel did); the second signature is signed only in the Group Note window; Edit Claim shades the staged rows and shows the claim status as
an italic Received until Save Payment or Undo; the Signed column says "Unsigned" for a note nobody signed.

Asked as cards how Edit Claim's one-person-at-a-time lock should work (design section 3.2 of
[fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md)), the owner chose: the second person gets the claim
read-only with a band naming who has it, and **Edit now** once it is closed ("Read-only (Recommended)"); a computer that stops without
closing the claim frees its lock after 5 minutes without checking in, a setting ("Free after 5 min (Recommended)"); users with Security
Admin may release a lock by hand, logged ("Security Admin (Recommended)"); the lock is kept in the program's database, for every office,
not through the OpenPMS API ("Program's database (Recommended)"). The last answer is an exception to "new features take the API path" for
this lock, which guards Edit Claim's own direct writes.

## FB-2: build the rest (2026-12-03)

Shown where FB-2 stood (FB-2a built; FB-2d-1 part A built; FB-2d-1 parts B and C, FB-2d-2, FB-2d-3, FB-2b and FB-2c approved and not
built), the owner answered: "build all". Every approved FB-2 design is built, step by step as each design's steps say.

**Perio Chart full screen (FB-2d-1 part B), gallery approved (2026-12-03).** Shown the chart at today's size and full screen at 100% and
150%, and the whole window opened full screen on a 1920x1080 and a 1366x768 screen (on the smaller screen the window, already larger than
the screen before this change, is cut at the bottom), the owner answered: "loks good". The pictures' hashes are in
`tests/WindowChecksTests/UiApproved/approved.tsv` (gallery G-FB2D-PERIO).

**Edit Claim's read-only band (FB-2d-1 part C), gallery approved (2026-12-03).** Shown Edit Claim read-only while another user has the
claim, the band in the bottom row naming them, and the band offering Edit now, at 100% and 150%, the owner answered: "approve". The
pictures' hashes are in `approved.tsv` (gallery G-FB2D-CLAIMLOCK).

**FB-2d-2 and FB-2d-3 as built (2026-12-03).** Asked, after FB-2d-2 and FB-2d-3 were built:
- whether Insurance Plan and Edit Patient beside the program should keep counting any edit or button use as an unsaved change (switching
  patients may then ask about a window where nothing really changed) or compare every field, the owner chose "Keep as built (Recommended)";
- whether Commlog beside the program should open centred on the main window rather than on the screen, the owner chose "Leave it centred
  (Recommended)";
- whether Payment should stay beside the program only for a plain payment (the Payment button and a payment's double-click), with
  prepayments, income transfers and Transworld payments still blocking, the owner chose "Yes, keep the split (Recommended)";
- what to build next, the owner chose "FB-2b, then FB-2c (Recommended)": blockouts and mounts, then modules side by side, then the how-to,
  the full build and the full test run.

**FB-2c-5, the right side of the main window, as built (2026-12-04).** Shown the gallery (Family and Account side by side at 100% and 150%,
Appointments and the Chart, the narrow case and the module bar), with the "Beside *module*:" chooser as a row above the right module
instead of in its toolbar row as mock 4 showed (at that width the toolbar row has no free end), the owner chose "Approve (Recommended)".
The pictures' hashes are in `approved.tsv` (gallery G-FB2C-5); [port note FB-2c-5](../port-notes/FB-2c-5.md).

## Discount plan years (2026-12-04)

Found while fixing a legacy test that failed in December: `DiscountPlanSubs.GetDateEffectiveForAnnualDateRangeSegment` and
`GetDateTermForAnnualDateRangeSegment` put a procedure dated earlier in its year than the subscription's anniversary in the plan year one
year too late (effective 1 Mar 2020, 1 Feb 2023 in the year from 1 Mar 2023). Asked whether to design a fix first, fix it directly or
leave it, the owner chose "Fix it directly": the plan year is the latest anniversary on or before the date, still stepped a year at a
time so Open Dental's leap-year behaviour (a 29 February start becomes 28 February) is kept.

## Rx Setup: importing prescription templates (2026-12-03)

The owner asked for a way to load a list of about a hundred prescription templates at once, rather than typing each into Rx Setup. Asked
where the import should be, the owner chose "Import in Rx Setup (Recommended)": an **Import...** button in the program's Rx Setup window
that reads a file and adds the templates. Asked how it should write them, since Rx templates are not yet an area routed to the OpenPMS
API, the owner chose "Same as Add, direct (Recommended)": the import adds each template as Rx Setup's Add New does, so `rxdef` keeps one
writer, and it moves to the API with the Rx area. This is an exception to "new features take the API path" (2026-11-30) for this feature.
Design: `docs/specs/rx-setup-import.md` (removed with the feature; in git history). Shown the design, the owner answered "Approved"
(2026-12-03): build it as designed.


**Gallery approved (2026-12-03).** Shown Rx Setup before and after (the Import... button) and the import preview with a synthetic file, at
100% and 150%, the owner answered: "rx import approved". The pictures' hashes were in
`tests/WindowChecksTests/UiApproved/approved.tsv` (gallery G-RX-IMPORT).

**Removed (2026-12-07):** the import went against the rule of no importers for a practice's reference data; see
[Rx Setup's import removed](#rx-setups-import-removed-2026-12-07).

## Camera photos' category and extra X-rays in a layout (2026-12-03)

Two requests from staff, quoted exactly: "When clicking on Camera (in Imaging), the photos should automatically be taken in the photo folder
(not the first available folder alphabetically)" and "When taking xrays in a layout, allow extra xrays to be taken without clicking
“retake”. Just keep taking xrays and extra xrays to go into the unmounted bar on the bottom. Right now, in a layout, you're only limited to
the slots."

Asked, as cards:
- which category camera photos go to (today: a photo mount's default category, else the quick photo category in Setup > Imaging, else the
  category selected in the image list, which with nothing selected is the first in the list), the owner chose "Photo setting, ask once
  (Recommended)": every camera photo, quick photos and photo mounts, goes to one camera photo category set in Setup > Imaging; when it is
  not set, the first Camera click asks for it and keeps it; the selected category is never used;
- whether, once every slot of a layout has an X-ray, further exposures should go into that mount's unmounted bar with the sensor staying
  ready until End (today they go to unassigned captures), the owner chose "Yes, to unmounted bar (Recommended)";
- when to build them, the owner chose "Right after blockouts (Recommended)": after FB-2b-1, before FB-2b-2, each with a short design first.

**The two designs (2026-12-03).** Asked, as cards, on [imaging-camera-photo-category.md](../specs/imaging-camera-photo-category.md) and
[imaging-extra-xrays-in-layout.md](../specs/imaging-extra-xrays-in-layout.md):
- who may keep the category chosen at the first Camera click, the owner chose "Setup permission (Recommended)";
- whether photo mounts started from Camera ignore the mount definition's default category, the owner chose "Yes, one category
  (Recommended)";
- the label of an extra X-ray in the unmounted bar, the owner chose "Extra 1, Extra 2 (Recommended)";
- whether both designs are approved to build, the owner chose "Approve both (Recommended)".


## Maintenance: step pictures, Yes/No results, corrective actions, work days (2026-12-04)

The request, quoted exactly: "In the manage module, for maintenance, in the checklist, allow to include photos. Some maintenance instructions
are visual, such as a color gradient, and I want the checklist to show a picture of what we're looking for. Also, in the results field, add a
Yes/No option, and a Fill in Field for "Corrective actions" if some maintenance check fails. In the Repeats section, nothing should ever fall
on the weekend. The next due date should always be a weekday, specifically a work day, based on the work schedule."

Asked, as cards:
- what a work day is, the owner chose "Schedule + holidays (Recommended)": a day someone (provider or employee) is scheduled and not a
  practice holiday; past the last scheduled day, a working-weekdays setting (Monday to Friday by default) minus holidays;
- which way a due date on another day moves, the owner chose "Earlier work day (Recommended)";
- how Corrective actions works, the owner chose "One box, required (Recommended)": one box per completion, shown and required when any check
  fails;
- how many pictures per checklist step, the owner chose "One per step (Recommended)".

**The design (2026-12-04).** Shown [routine-maintenance-2.md](../specs/routine-maintenance-2.md), the owner chose "Approve (Recommended)";
for the OpenPMS API, "Direct, move later (Recommended)": the changes extend the maintenance windows, which write the database directly, and
move with the maintenance area to the API. This is an exception to "new features take the API path" (2026-11-30) for this feature. For
mocks, "Build, then galleries (Recommended)".

**The gallery (2026-12-04).** Shown gallery G-MAINT2 (the maintenance windows at 100% and 150%, before and after, and the new states),
the owner chose "Approve (Recommended)"; its 24 pictures are in `tests/WindowChecksTests/UiApproved/approved.tsv`.

## Maintenance on the OpenPMS API (MAINT-API, 2026-12-04)

After MAINT-2, asked what next, the owner chose "Maintenance to the API (Recommended)": maintenance becomes the first area routed to the
OpenPMS API, ahead of the API mode design's order of table moves. Design: [maintenance-api.md](../specs/maintenance-api.md). The four
questions, answered as cards:

- saving an item through the API, the owner chose "One request (Recommended)": one new API operation saves the item with its checklist and
  fields, all or nothing, with one audit entry;
- reading the work days, "Maintenance operation (Recommended)": a maintenance work-days operation any signed-in user may read;
- who works out due dates, "The program (Recommended)": the program, from the API's data;
- where the specification's changes are made, "API's own work (Recommended)": in the API's own repository; the program's half is built
  meanwhile and waits for the specification's pin.

**The API's part written from here (2026-12-04).** The owner superseded "API's own work (Recommended)" the same day: "write API spec
into the API repo and add doc API service repo for new features", and, as the work started, "You don't have rust tool chain. Just write
docs. other session will build it". The specification's maintenance additions went into OpenPMS-Dental-API (commit 69f9d67) and a design
for building them into the API's implementation repository, whose own session builds it. Standing rule from it: a new feature's API part
is written into the specification, with a design document in the implementation's repository; the implementation's session builds it.

**Build every step (2026-12-04).** "Go build everything on OpenPMS for all steps. You don't need my go ahead": MAINT-API-1 was built
whole on the program's side (port note [MAINT-API-1](../port-notes/MAINT-API-1.md)).

**Setup > OpenPMS API > Areas approved (2026-12-05).** Shown its gallery (four states at 100% and 150%), the owner answered "Approve
(Recommended)"; its pictures are in `approved.tsv` as G-MAINT-API-1.

## Schema steps applied by the OpenPMS API; the patient e-mail index (2026-12-05)

Made in the organization's architecture record and confirmed here with cards on 2026-12-05.

**The API applies the schema steps.** The owner's card there: "API applies them". Confirmed here: "Record it (Recommended)". The OpenPMS
API runs this repository's SQL schema steps at deploy, from a pinned commit, and records them as `ForkMigrationRunner` does; the program's
runner stays the fallback until every area goes through the API. Every SQL step must run in a plain client and be safe to run twice
(already the SQL-step rules). Recorded in [CLAUDE.md](../../CLAUDE.md), the [fork migrations README](../../OpenPmsDentalBusiness/Misc/ForkMigrations/README.md)
and the [release process](../develop/release-process.md).

**The patient e-mail index stays, as a schema step.** The owner's card there: "A: keep the index". Confirmed here: "Build it
(Recommended)", and for a save that hits it, "Own message (Recommended)". `patient._portal_active_email` and its unique key
`portal_active_email_uniq` become a fork schema step, the one recorded exception to "never change Open Dental's tables". It supersedes the
deferral of UNIQUE-EMAIL of 2026-11-26 and its design's on/off setting ([unique-patient-email.md](../specs/unique-patient-email.md)).

Asked next about the consequences (cards, 2026-12-05): for "same for family" and Add Family, "Copy phones only. expand to all patients,
not just active", clarified as "Unique for all" (no two patients share an address, whatever their status); for a database where patients
already share an address, "prompt which patients share. correct it before upgrade". The design: [unique-patient-email.md](../specs/unique-patient-email.md).

The design's open points (cards, 2026-12-05): the report before the upgrade, "Add the report (Recommended)"; the merge, "Move it
(Recommended)"; the design, "Approve and build (Recommended)".

Built ([port note UNIQUE-EMAIL](../port-notes/UNIQUE-EMAIL.md)). The gallery (Edit Patient's "Phones same for entire family", the report in
Reports > Standard > Lists, Add Family's e-mail setting shown unavailable, and the new window as the update and as the report shows it, at
100% and 150%), card, 2026-12-05: "Approve (Recommended)" (G-UNIQUE-EMAIL in approved.tsv).

**Narrowed the same day** (2026-12-05). The owner, in the OpenPMS API session, relayed here: "rule change: allow nonpatient and deleted
patient", then "rule change: allow nonpatient, deleted and archived patient". Confirmed in this session (cards): "Yes, edit 2026120501
(Recommended)" (the step changes in place, as no release carries it yet) and "Yes, exempt 1, 3 and 4 (Recommended)". Charts whose status is
Non-patient, Archived or Deleted may share an address; every other status is covered. A merge archives the chart it merges from, so a merge
settles a duplicate; the address still moves to the chart kept ("Move it").

## Main menu widths (2026-12-05)

The owner asked: "smaller UI changes: the phone on top menu is wider than others, is that intended? also top menu. tools setup have space from the left side. is that intended?", then "not the menu bar, but menu after clicking the menu item", and in a card, "it's the space on the right side. the box is wider than the text in dropdown". Neither was intended: MenuOD did not measure an item's changed text again (Phone kept "Phone (not registered)"'s width), and a drop-down was its longest text, hidden items included, plus a fixed 85 pixels. The gallery also showed the bar's words spread at 150% (measured at the screen's scale, then scaled again); asked, the owner chose "Fix it (Recommended)". Cards, 2026-12-05: the Phone fix and the drop-down widths with the bar at 150%, "Approve both (Recommended)" and "Approve (Recommended)" (G-MENU-PHONE and G-MENU-WIDTH in approved.tsv).

## Areas moved to the API switch with their release (2026-12-05)

Told that maintenance waits for the office to turn it on in Setup > OpenPMS API > Areas, the owner said: "Don't need a flag to turn it on. Can you make it switch at the next release?" Asked in cards which computers then use the API, "Every computer, API required" (not only those with an API address; a computer or practice without the API cannot use maintenance); and the Areas window, "Remove it (Recommended)". Then, for every later area: "this applies for future migrations too. When something is moved from db to API. it's auto switched at next release. No need for extra configuration." This supersedes the office-wide switch of 2026-11-29 ("Office-wide switch", [openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.1) and the switch in [maintenance-api.md](../specs/maintenance-api.md).

## AGPL for the fork's code and the API specification (2026-12-05)

The owner said: "I like to change oss license to agpl the latest to provide protection for using it in cloud and not contributing. same for
the API repo", and then "make it so that any of our changes from opendental is agpl". Told that Open Dental's own code stays under its
GNU GPL v2 or later (only its copyright holders could change that) and that every contributor to the fork and to the API repositories must
agree, the owner answered in cards: the contributors "they already agree", and "they both belong to the same org"; the version,
"AGPL-3.0-or-later (Recommended)"; and for the API, "just the API repo. the other one is private anyways".

What it means:

- Every file the fork added, and every change it made to Open Dental's files, is under the GNU Affero General Public License, version 3 or
  (at the user's option) any later version. `LICENSE` holds the AGPL text; the fork's headers say "GNU Affero General Public License,
  version 3 or later". Open Dental's code keeps "GNU GPL version 2 or later" wherever it is (`LICENSE-GPL-2.0.txt`), and every Open Dental
  copyright line and notice stays as it is. The AGPL combines with the GPL version 3, not version 2, so Open Dental's code is conveyed in the
  program under the GPL version 3 (`LICENSE-GPL-3.0.txt`), and the AGPL's network clause (section 13) applies to the program as a whole: a
  changed version offered to users over a network must offer them its source ([NOTICE](../../NOTICE)).
- The attribution sentence the owner chose (Help > About, NOTICE) is unchanged: it describes Open Dental's license.
- The OpenPMS API specification (OpenPMS-Dental-API) moves from GPL-3.0-only (API-0, 2026-11-29) to AGPL-3.0-or-later; the generated client
  types in this repository carry the same licence ([openpms-api-mode.md](../specs/openpms-api-mode.md), "Licence"). The private
  implementation repository is not changed.
- Releases already published keep the licences they were published under.

## Merge Patients keeps the kept chart's ortho placement date (2026-12-05)

Merge Patients (`PatientNotes.Merge`) copies four fields of the patient note from the merged chart only when the kept chart has none, but
the test for the ortho placement date override was inverted in Open Dental's code (24.3): a kept chart's own date was overwritten by the
merged chart's, or cleared when that chart had none, and a kept chart without one never received the merged chart's. Asked whether to fix
it so that the kept chart's date stays and only a missing one is filled, the owner answered: "Fix it (Recommended)". The OpenPMS API's
MergeDuplicateCharts job, which copies the program's merge, follows the same rule.

## Release 0.3 (2026-12-05)

The owner said: "cut the release and send the tag to the API. how much changes since the last one? should it be a minor release?"
Since 0.2.1: 79 commits, 3,009 files changed, the new features of FB-2a to FB-2d, MAINT-2, MAINT-API, RX-IMPORT and UNIQUE-EMAIL, the
AGPL licence, five database steps and the OpenPMS API updated first: a minor release, 0.3 (not 0.2.2), released from the tag `v0.3`
built on GitHub Actions, unsigned, as 0.2.1. The OpenPMS API's session gets the tag to repin its database steps to.

## Capture settings without hex numbers (2026-12-05)

The owner: "in capture ini settings, the values are still hex code. I thought we worked to change them human readible form instead of
hex." Eight rows of Capture settings per device (the custom capabilities SafeDisableCap, RedeliverCap, NoActivateCap, ContinuousCap,
SettingsCap and SettingsSchemaCap, the RefusedDisableCodes and the DisplayItem) still take numbers from the TWAIN source's contract; FB-1
named them only from a list typed into each computer's capture.ini, so they showed in hex. Asked how they should become readable, the
owner chose "Driver labels them (Recommended)": the sensor driver names its own capabilities through TWAIN's standard label messages
(MSG_GETLABEL and MSG_GETHELP; twain-contract 1.6, built by the source's own project), the program reads the names when it opens the
source and shows them in Capture settings as lists; capture.ini keeps the numbers. Design:
[specs/capture-capability-labels.md](../specs/capture-capability-labels.md) (package IMG-CAPLABEL).
- **IMG-CAPLABEL gallery approved, 2026-12-05:** "Approve gallery" (Capture settings at 100% and 150%, with a source that names nothing
  and with one that names its capabilities: names in the grid, the capability list and the source's help); rows `G-IMG-CAPLABEL` in
  `approved.tsv`.

## 271 frequency limits: fix the reader (2026-12-06)

The eligibility (271) import read a procedure's frequency limit from the HSD segment's quantity and time period only, never its number of
periods, so "1 every 5 years" was imported as one a year, and limits the program cannot store were imported wrong without notice. Given the
choice, the owner said: "go with option 1, fix the reader in Open PMS." (relayed by the API's clearinghouse session; recorded first in the
Architecture repository's decisions, 2026-12-06). The reader now imports a limit only as one of the four frequency forms of Open Dental's
manual, stored as a person enters it; any other limit stays in the 271 window without a benefit. Design:
[specs/eligibility-frequency-import.md](../specs/eligibility-frequency-import.md) (package ELIG-HSD).

## Predeterminations decided by the provider (2026-12-06)

The owner: "the provider decides whether a Predetermination is needed. need ux for that with openPMS". Of the places offered for the
decision (a window after charting, a checkbox in the Treatment Plan module, a question for every procedure), the owner chose the
checkbox in the Treatment Plan module. Of what follows a yes, the owner chose the fully automatic path: created, sent, answered and
posted with no staff step. On scheduling while the answer is out, the owner: "predeter can take up to a week or so, need to consider
this". On the proposed answer (an expected date from the payer's own history, 7 days until there is one; booking earlier allowed with a
note; a task when the patient's portion rises by more than a tolerance, proposed at $50, or when no answer is back 2 working days before
the appointment; a warning past the estimate's lapse date), the owner: "higher than 50, change to 300. looks good". Design: [specs/predetermination-decision.md](../specs/predetermination-decision.md)
(package PREDET).

On PREDET-2 and PREDET-3's questions (2026-12-09), the owner chose from the options offered:
- A preauthorization the program cannot send: "API workflow alert" (not the program's own alert). The OpenPMS API raises it from the
  program's report, as its other workflow alerts; this supersedes the program's own alert of PREDET-2.
- A secondary plan: "Primary only (Recommended)": a secondary predetermination stays the PreAuthorization button's, by hand.
- The payer's figures on the schedule: "Window is enough (Recommended)": the Treatment Plan's column and Edit Appointment show them.

The owner approved gallery G-PREDET on 2026-12-09: "Approve" (34 pictures at 100% and 150%, drawn at 59c25af5d: the Predet column and its
hover texts, Setup > Family / Insurance > Predeterminations, Edit Appointment's notes and tag; `approved.tsv`).

## The office CA from Group Policy by default (2026-12-06)

The owner: "I think we can make openPMS more convient to setup. The default is use gpo for office cert, with an option to supply the
office ca". A computer with no office CA file set now uses the root certificates that Group Policy put in its Trusted Root Certification
Authorities, and only those, never every root Windows trusts. A CA file, where one is set, is used as before. Design:
[specs/office-ca-from-group-policy.md](../specs/office-ca-from-group-policy.md) (package CA-GPO). Q5 (the server's certificate must chain
to the office CA and name the host) is unchanged; only where the office CA comes from changes.

The owner approved the settings window's gallery G-CA-GPO on 2026-12-06: "Approve gallery" (twelve pictures at 100% and 150%, drawn at
73c02daf9; `approved.tsv`).

## Release 0.3.1 (2026-12-06)

The owner said: "Release 0.3.1 now." Since 0.3: the office CA from Group Policy (CA-GPO), the 271 frequency limits (ELIG-HSD), Capture
settings without hex numbers (IMG-CAPLABEL) and the Edit Claim closing fix; no database step and the same .NET runtime, so the OpenPMS API
needs no new tag. Released from the tag `v0.3.1` built on GitHub Actions, unsigned, as 0.3.

## Claims, reports and eligibility through the OpenPMS API (2026-12-06)

Relayed by the OpenPMS API's clearinghouse work: Open PMS uses the API as its clearinghouse, in the places every clearinghouse connection
already plugs into (the API's proposal, section 7.3). On the name, the owner: "Why do they call it the bridge? It's just open pms calling
the API right?" Text people read says Open PMS sends claims, gets reports and checks eligibility through the OpenPMS API ("the clearinghouse
connection to the API"); "comm bridge" stays only in the code that already has that name. Design:
[specs/clearinghouse-openpms-api.md](../specs/clearinghouse-openpms-api.md) (package CH-API).

The owner approved its gallery G-CH-API on 2026-12-07: "approve G-CH-API too" (two pictures at 100% and 150%, drawn at c7cec43a5;
`approved.tsv`).

## Held claims: each sent by a person (2026-12-06)

Relayed by the OpenPMS API's clearinghouse work. The owner: "Staff will manually trigger claims until there's enough confidence in the
automation. The workflow will be enabled when it's proven working." A claim to a payer the API reaches through the payer's website waits,
held, until a person sends it; each payer's setting makes its claims automatic once trusted. Design:
[specs/held-claims.md](../specs/held-claims.md) (package HELD-CLAIMS).

The owner approved its gallery G-HELD-CLAIMS on 2026-12-07: "approve gallery" (eight pictures at 100% and 150%, drawn at 37006649e;
`approved.tsv`).

Send by Fax in Held Claims (package HELD-FAX, [held-claims.md](../specs/held-claims.md) section 7): the owner approved its gallery
G-HELD-FAX on 2026-12-07: "Gallery approve" (Held Claims at 100% and 150%, drawn at 420b80e1e; `approved.tsv`).

## Clearinghouse follow-ups (2026-12-10)

The owner: "Finish clearinghouse follow-ups". Design: [specs/clearinghouse-followups.md](../specs/clearinghouse-followups.md) (packages
CH-MAIL, CH-PAYERS, CH-INTERVENE, API-EVENTS, CH-270, CH-ATTACH, CH-RETRY). Its five questions, asked as cards on 2026-12-10; the owner
chose the recommended option each time:

- Retrying a failed claim from the program: "Later (Recommended)": Failed stays read only until staff have seen real failures and
  trust the reasons; CH-RETRY waits for the owner's word.
- Where the claims to mail are printed: "One window (Recommended)": Held Claims becomes Claims to Send, showing Held, To mail and
  Failed.
- Where a payer's site that needs a person is answered: "From the alert (Recommended)": Respond... on the workflow alert in the
  Workflow window.
- Payers the practice adds: "Allowed (Recommended)": Add in Clearinghouse Payers, with the Carrier Edit permission.
- Claim attachments through the API: "Claim window (Recommended)": for the OpenPMS API connection only, the claim window's
  attachments fill the attachment ID and their images go with the claim. This approves the change to that Open Dental window for
  that connection.

The owner approved gallery G-CH-ATTACH on 2026-12-10: "approve" (Edit Claim's Attachments tab for the API connection and another
connection, 4 pictures at 100% and 150%, drawn at b998ed67c; `approved.tsv`).

API-EVENTS opens the program's OpenPMS API session at sign-in on every computer with an API address, so that the event stream runs
from the start (closed while the user is idle). Asked as a card on 2026-12-10, the owner: "Yes, at sign-in (Recommended)" (not only
when something first needs the API).

The owner approved galleries G-CH-MAIL (Insurance Claims, Claims to Send showing Held and To mail, Clearinghouse Payers; 8 pictures at
100% and 150%, drawn at d215fbd0f; they replace those of G-HELD-CLAIMS and G-HELD-FAX for these windows) and G-CH-PAYERS (Clearinghouse
Payers and Edit Payer; 8 pictures, drawn at 18a929af5) on 2026-12-10: "approve both" (`approved.tsv`). The print preview and the Mark
Mailed and Cancel Mailing prompts were not in G-CH-MAIL (drawn on a connected desktop later).

The owner approved galleries G-CH-INTERVENE (the Workflow window's Alerts tab with Respond..., and Payer Site Needs a Person with and
without the code box; 8 pictures at 100% and 150%) and G-CH-MAIL-2 (the Mark Mailed and Cancel Mailing prompts and the print preview
with a packet; 6 pictures), both drawn at ccaa24a4b, on 2026-12-10: "approve both" (`approved.tsv`).

The owner approved gallery G-CH-CLAIMSEARCH (Select Patient with the new Claim Number box, empty and with a number typed; 4 pictures at
100% and 150%, drawn at 4aa3c6362) on 2026-12-10: "approve" (`approved.tsv`).

**New areas go through the API; existing areas move to it whole, 2026-12-10** (a standing rule, in the common rules and CLAUDE.md). Asked
whether the payer's claim number from a 277 or an ERA (CH-PAYERNUM, written to `claim.OrigRefNum` by the import) breaks "New features
take the API path", the owner: "I want to keep it consistent. I don't want some parts of the claim business logic going via the API and
some via the db." And: "If it's adding a whole new area. It's going via API, crm, maintenance." So a whole new area reads and writes
through the OpenPMS API from the start; an addition to an existing area follows that area's path (claims are on the database path, so
CH-PAYERNUM stays as built); an area moves to the API whole, in one release. This qualifies the 2026-11-30 rule.

Asked on 2026-12-10 whether the program should keep the payer's claim number (`REF*1K`) on the claim when it imports a 277CA, rather
than only in the 277, the owner: "Yes, plan it" ([roadmap](../roadmap.md), "The clearinghouse through the OpenPMS API: what follows").

**CH-RETRY scheduled (2026-12-12).** The owner: "Do ... retrying a failed claim delivery from Claims to Send (CH-RETRY)", which ends the
wait of 2026-12-10 ("Later (Recommended)"). The design's question to the API side (whether a failed part can say, as data, that the
claim may have reached the payer) was answered the same day by an agreement between the program and the API's service, recorded in the
specification (OpenPMS-Dental-API 36a5866): a failed delivery part carries `MayBeWithPayer` (true when the API cannot rule out that the
payer holds the claim, so a retry could make a duplicate; false when it never went or the payer refused it; null in other states), and
the delivery's is true when any failed part's is. The program reads the delivery before each retry; when `MayBeWithPayer` is true, or
null on a failed part, its question warns "The payer may already have this claim. Sending it again could reach the payer twice. Check
the payer's site first." with No as the default answer, and still allows the retry, on the same channel or another
([clearinghouse-followups.md](../specs/clearinghouse-followups.md#10-ch-retry-retrying-a-failed-delivery), section 10).

## Practice settings kept by the OpenPMS API (API-SET, 2026-12-07)

Design: [specs/api-practice-settings.md](../specs/api-practice-settings.md). The owner answered, 2026-12-07:

- Order: "1, 2, 3 as listed": API-SET-1 (the patient app and the forms settings), API-SET-2 (forms due rules), API-SET-3 (online
  scheduling).
- Placement: online scheduling beside the appointments' setup and the patient app in Practice settings ("1 sounds good, but let's talk about
  eforms. Eforms in opendental was data. How we having settings there"); forms in their own Setup entry, Patient Forms, with Open Dental's
  eForms window unchanged ("1 is good. Again do these need to be settings?"). (Replaced the same day: see "The program's UX designed as a
  whole (2026-12-07)", below.)
- Permission: "we've decoupled from od. It's not eServices anymore. We need to invent our own concept"; then "One: Patient Services Setup",
  granted at upgrade to "Groups that hold Setup".
- Settings and constants: "Also thinking about what needs to be settings what would be just constants"; on the proposed constants: "We might
  add more in the future. Think about a design that's more extensible." The design sorts every value into a setting, a value derived from
  Open PMS's own setup, or a constant, and proposes a settings catalog (its sections 2 and 3), for the owner's review.
- The catalog and the sorting, asked as cards: "Catalog for every part now" (all seven parts' settings move to the catalog in API-SET-1,
  the existing settings screens with them) and, on the sorting of forms, patient app and online scheduling values, "Accept as designed".
  The other five parts' sorting is in the design's section 2.4, for the owner's review.
- The other five parts' sorting (design section 2.4), asked as cards for front desk devices, speech and communication: "Yes, as designed"
  to each. The design was decided; API-SET-1 came next (API-SET-1 to API-SET-3 are now built).
- Gallery G-API-SET-3 (Setup > Appointments > Online Scheduling and Edit Rule Set's eight tabs, 32 pictures at 100% and 150%, drawn at
  be9258daf): the owner, 2026-12-09: "Approval" (`approved.tsv`).

## Declined treatment plans: their own columns (2026-12-11)

Asked whether a declined plan is a state or text in its heading (it is a record of its own, `treatplandecline`; the first build showed it as
a second line under the heading), the owner answered on 2026-12-11: "Have it as its own column. Same for other data too instead of jamming
everything to the heading". The Treatment Plan module's plan list shows the decline in its own Declined and Chose columns and the responsible
party, which Open Dental added under the heading, in a Resp Party column; a column shows only when the patient's plans have its data, and
the list scrolls sideways when there are more than Open Dental's four ([declined-treatment-plans.md](../specs/declined-treatment-plans.md)).
The same day, seeing the gallery: "You can make the section wider too": the plan list is 200 px wider (626 instead of 426 at 100%), and the
buttons, the Show/Sort/Printing tabs and Pre Authorizations beside it move 200 px right, into the module's empty space (the module's design
width, 1195, is unchanged).

The owner approved gallery G-TP-DECLINE (the Treatment Plan module and its plan list for a fictional patient who declined two options: the
list 200 px wider, the Declined, Chose and Resp Party columns, scrolled to the start and the end; 6 pictures at 100% and 150%, drawn at
39b759ad5) on 2026-12-11: "Gallery G-TP-DECLINE approve" (`approved.tsv`).

## The program's UX designed as a whole (2026-12-07)

The owner, 2026-12-07, after the API-SET placements were decided: "Overall rule: approach ux holistically. Don't make it an addon to opendental. Find opportunities to consolidate when makes sense."

Recorded as CLAUDE.md "One program, designed as a whole" and [ui-organization.md](../specs/ui-organization.md) rule U12; rule U11 (Open
Dental's elements stay unless staff ask, 2026-12-02) now lets a design consolidate Open Dental's elements too, with the owner's approval.
Applied first to API-SET ([api-practice-settings.md](../specs/api-practice-settings.md), section 4), the same day, on three cards:

- Patient forms, offered one window (Setup > eForms extended with the due rules and the settings) or the two decided earlier: "1 is good.
  You can keep the name as eforms. Question: forms are data in OD, not part of the schema. Minor age maps to fields in the form. How are we
  modeling this?"
- Online booking and the patient app: "Beside their work (Recommended)": online booking stays in Setup > Appointments, the patient app's
  settings become a tab of Setup > eForms, and Setup > OpenPMS API > Practice settings goes.
- Minors, after the answer that the minor age is the practice's rule about the signer, not part of a form: "Link to the form
  (Recommended)": the eForm designer gets a built-in condition "Patient is a minor", and fields marked as the signer's name and relationship
  supply the signature's signer (design section 4.1).

## Scheduling releases in the program (SREL, 2026-12-07)

The feature (a provider lets a planned visit be booked online from given options, or hands it to staff with preferences) was designed in
the organization's architecture documents, with the owner's answers there; the program's part asked three questions under the rule that the
program is designed as a whole ([scheduling-releases.md](../specs/scheduling-releases.md)):

- Where the release is edited, offered a window of its own (recommended) or inside the appointment window: "Inside the appointment window".
- A staff release's urgency and Open Dental's appointment priority (the ASAP List): "One concept (Recommended)". The API sets the planned
  appointment's priority from the urgency (OpenPMS-Dental-API `aec6844`).
- Where a provider's defaults are set: "In the provider's window (Recommended)".
- Gallery G-SREL-2 (the rule set's Releases tab and Edit Provider's Online Scheduling tab, 50 pictures at 100% and 150%, drawn at
  009d72e63): the owner, 2026-12-09: "Approval" (`approved.tsv`). SREL-2's three questions (its port note) were not part of it.
- SREL-2's three questions, asked as cards on 2026-12-09:
  - A provider's defaults when several rule sets cover the provider: "One set, copied (Recommended)": the provider has one set of
    defaults, and Save writes it into every rule set that covers the provider.
  - A release made by hand and the provider's latest date: "Yes, the provider's (Recommended)": a release with no latest date takes
    the provider's, else the rule set's, as automatic releases do.
  - "Any time" for one release while the provider has defaults: "Add 'Any time' (Recommended)": the release gets a choice of any time
    in the provider's schedule, overriding the defaults for that release.
  Package SREL-3 builds the three (API specification, the service's design, the program).
- Gallery G-SREL-3 (Edit Provider's one set of defaults in its states, Edit Appointment's "Patient books online, any time", 20 pictures
  at 100% and 150%, drawn at b816a96bd): the owner, 2026-12-10: "Approve" (`approved.tsv`).

## Parallel tracks (2026-12-07)

While SREL-1 was being gated, the owner said: "You will need to manage, parallel tracks. Use sub agents for parallel work. Make sure builds
don't step on each other", and then, asked whether it should be a standing rule: "Add to standing rule". It is in CLAUDE.md, "Fast
iterations": the lead session manages the tracks and gives each to a subagent in its own worktree; builds stay in their own tree with
`-nodeReuse:false`; gates and database test runs take one lock in turn; one track at a time changes the generated API client.

## Rx Setup's import removed (2026-12-07)

The owner made a standing rule (CLAUDE.md, common rules: "No importers for a practice's reference data"): lists a practice loads into its
database, prescription templates among them, are kept by the practice as reviewed SQL and applied as data steps outside the product; no
feature imports them, and an importer the program added is removed. On Rx Setup's import (RX-IMPORT, 2026-12-03, shipped in 0.3) the
owner said: "There was a medication feature added to openpms which didn't agree with this rule. It was adding import directly from open
pms. Converge to the rule and revert that feature."

Removed: the **Import...** button of Rx Setup and its handler, the import preview window (`FormRxImportPreview`), the reader and checks
(`OpenPmsDentalBusiness/Misc/RxDefImport.cs`), the test assembly `RXIMPORTTests`, the gallery hook `RxImportGallery` and the window's
rows in the layout data and approvals (gallery G-RX-IMPORT), the design (`rx-setup-import.md`), the port note, the how-to and its
screenshot. Rx Setup's Add New and editing are unchanged; templates already added stay in `rxdef`. `NoHqTests` checks that the import
stays gone. The 0.3 release notes keep their description of the shipped feature.

## API-SET-1, part 2: two questions (2026-12-07)

Asked after part 2 (a685a0f00) was built:

- Which permission changes the user the Workflow jobs act as (`Workflow.ActsAsUserNum`), which the settings catalog had given Workflow
  Setup (before, Security Admin only): "Security Admin (Recommended)". The catalog entry carries its own permission, Security Admin
  (OpenPMS-Dental-API-Service's catalog design, f9e1d49, for that repository to build); the program follows the catalog.
- Setup > eForms on a computer without an OpenPMS API address: "No tabs (Recommended)": the window is Open Dental's list of forms, and the
  Settings and Patient App tabs appear only with an address, as built.

The owner approved its gallery G-API-SET-1 on 2026-12-07: "Approve" (112 pictures at 100% and 150%, drawn at 5ffd5b798: Setup > eForms'
tabs and Edit Setting, the windows that read the settings catalog, and the CRM and Workflow grids' wrapped rows no longer cut;
`approved.tsv`).

The owner approved gallery G-API-SET-2 on 2026-12-08: "Approve" (42 pictures at 100% and 150%: Setup > eForms' Due Rules tab,
Edit Due Rule and the Forms tab's Due when column, drawn at 78b0889b5; the eForm designer's "Patient is a minor" and "Used as", the field
picker and Fill eForm for a minor and an adult, drawn at 2276300a3; `approved.tsv`). The choices the design left open, listed in
[API-SET-2](../port-notes/API-SET-2.md), were shown with it; the approval names the pictures only.

The owner approved gallery G-SREL-1 on 2026-12-08: "G-SREL-1: approved" (12 pictures at 100% and 150%, redrawn at 101d0a89a: the
appointment window's Scheduling tab for a planned appointment, the Chart's Scheduling column, Treatment Plan's Plan + Release and the tracker's
Released filter; [SREL-1](../port-notes/SREL-1.md); `approved.tsv`).

## FB-3: the staff's second round (2026-12-11)

The requests are quoted in [fb3-revisions.md](../specs/fb3-revisions.md), with the owner's words. The owner first asked for pictures:
"do not build yet, just give me a gallery of the changes first." Answers on the way, as cards and in words:

- Recall in the Family module: "move the recall table under the family members."
- What Procedure Info keeps once notes are typed only in group notes: "everyhting it used to do, besides notes".
- Where the second module goes beside the narrower Family: "Right, as today (Recommended)".
- The Chart's layout: a new layout was proposed (the tooth chart above, wider; answered "New default, old ones selectable (Recommended)")
  and then replaced on seeing its mock: "Keep as it was before, but allow the tooth chart itselt to be resized with a cursor in the lower
  right corner of the tooth chart. If the tooth chart is large, then the procedure buttons area and the procedure notes are moved to the
  right to make room for the bigger tooth chart. if a user selects to open anohter module on the same screen, the tooth chart goes back to
  it's original size." Then: "the window #2 (with procedure buttons) should be the same width as the procedure notes below."
- Edit Procedure Button: "make sure the window is big enough to contain all information. no overlapping boxes and text, etc"
- "does it autosave when getting out of the group note?": answered that leaving the row, the patient or the module saves, as do closing
  and log off; a click on the tooth chart, the toolbar, Enter Treatment or Images keeps the draft; Ctrl+Enter saves and Esc drops it.
  Saving on every click outside the note was offered; the design keeps the rule as built.

The owner approved the gallery of FB-3a to FB-3f on 2026-12-11: "looks good, build it". The calls the design made, shown with the mocks
and approved with them, are in its section 12: visits are Tx Plan's priorities in list order, the missing ones added; the double-click
setting removed; default notes kept on completion and Procedure Info's Auto Note prompt gone; the tooth chart never smaller than today
and remembered per user; Delete only from the active plan, Chart's Delete asking Yes/No the same way; a button's visits counted after the
patient's highest treatment-planned visit, a code without one using Chart's Priority box.

After the build, the owner asked to rename group notes (2026-12-11): 'Replace the words "Group note" with "Clinical Note".' Asked how far
the rename should go (it reaches the menu, the window, the Progress Notes row, Preferences, Security's permission, alerts and Database
Maintenance, and the `~GRP~` code's own description is a row of Open Dental's table, which the program may not change), the owner answered:
"don't change it then, keep as is". Group notes keep the name "Group Note".

Then the owner asked about Procedure Info's read-only note (2026-12-11): "since individual note for each code is now read only, is it in
any circumstance where the note can be added? if it's perpetually greyed out, wouldn't it make sense to then remove it from the UI?" It was
explained that the program still writes a code's default notes into the procedure when it is completed or planned. Asked what to do, the
owner chose moving them into the group note: "Ok, I like opition B.  make a mock gallery for it". The design is
[fb3g-default-notes.md](../specs/fb3g-default-notes.md); the read-only box stays for notes written before. Shown the mocks, with four
decisions marked as proposed (the program makes the visit's group note; a visit is one date and clinic; treatment-planned default notes go
in at completion; a code with no default note makes no group note), the owner answered: "ok, build it".

## A claim's Initial or Replacement: one record (2026-12-11)

Reported by the owner: "When a claim has a crown/bridge/denture, I need to select of its initial or replacement. I already selected initial,
but it still says I need to select initial or replacement." Edit Claim kept the choice on the claim, which the paper form prints, while the
electronic claim reads each procedure's own. Asked whether one should copy the other: "having 2 places is a problem. Can the 2 always be
insync?" Offered the procedure or the claim as the one record, the owner answered: "can we converge to electric claim only? it's the same
prodcure. paper or electric is just the mechanism of how it's sent". The procedure's choice is the only record; Edit Claim shows and sets it
for the claim's prostheses, and the paper form prints what they say ([claim-prosthesis-choice.md](../specs/claim-prosthesis-choice.md)).

The owner approved its gallery G-CLAIM-PROSTH on 2026-12-11: "Approve" (`approved.tsv`).

## The consistency audit: eight answers (2026-12-11)

The owner asked: "spin subagent to find things are not consistent in design or implementation. and a plan to fix". Two audits (data and
behaviour; documents against code) found 10 and 17 findings; the ones needing no decision were fixed the same day (the documents, F5 the
payer's claim number kept by an Edit Claim already open, F3 ASAP as the appointment's priority; F8 needs no change: the API closes the release
of a deleted planned appointment). Eight questions were asked with a recommended answer each; the owner answered: "all recommended for the
fixes". So:

1. F1: Edit Claim and the outstanding claims show the OpenPMS API's delivery state (Held, Failed, To mail), with Send again on a failed claim.
2. F2: Edit Carrier is the one place for a payer's address and tax ID (typed in Edit Payer only for a payer with no carrier); a carrier's
   Send Electronically and the payer's channels are linked, not merged.
3. F4: the [PreAuth] marker still shows a code only the secondary carrier lists, as Open Dental does.
4. F6: the API runs its daily insurance check at the time set in Scheduled Processes.
5. F9: one alert list, in the Alerts menu.
6. F10: one payer list, Clearinghouse Payers, when the API is the clearinghouse.
7. The UI inventory ([ui-organization.md](../specs/ui-organization.md)) has one row per staff-request package too (FB-2a, FB-2b, FB-3).
8. The blockout how-to names the Replace Existing Blockout preference as Open Dental keeps it; no control is added.

The owner's screenshot of Edit Claim's Attachments, NEA/Manual page cut at the right showed the cause, in the layout released in 0.3 and 0.3.1: the inner tab control
671 px wide with the Attached Images box running to 784 (UI-12 pilot round 3 grew the boxes); CH-ATTACH (b998ed67c, unreleased) widened the
tab control to 912, so the next release has it whole.

## The consistency fixes' design: five answers (2026-12-11)

The design [consistency-fixes.md](../specs/consistency-fixes.md) asked five questions, each with a recommended answer; the owner answered
"all recommended":

1. F1: **Send Again** puts a failed claim back to Waiting to Send; staff then send or print it.
2. F6: with no Ins Verify Batch time in Scheduled Processes the API runs no scheduled check, and a workflow alert says the time is missing.
3. F9: the API's alerts are seen by every user, not filtered by Alert Categories (as decided 2026-11-29).
4. F2: when a payer's typed address or tax ID gives way to its carriers', one workflow alert per payer shows the dropped values.
5. Scheduled Processes says that Open PMS does not run its Recall Sync and Statements rows (part of INSCHECK-TIME), and the roadmap gets an
   item for where those jobs belong.

## Gallery G-UI-EDGE approved; the Dashboard windows' look (2026-12-11)

The owner approved gallery G-UI-EDGE (the layout rule's fixes: Payment's charge, treatment plan and split grids, Dashboard Edit Cell's
print preview button, the Chart's eCW panel; [UI-EDGE](../port-notes/UI-EDGE.md)): "approve everything else". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv). The owner added: "edit cell window style doesn't match the theme";
the Dashboard's own windows (Edit Cell and its siblings) are plain Windows forms without the program's look, to be fixed as package
DASH-THEME with its own gallery.

## Gallery G-PREDET-F4 approved (2026-12-11)

The owner approved gallery G-PREDET-F4 (one rule for a predetermination's need; the Chart reminder names the practice's predetermination
list when a procedure is there by it; [predetermination-decision.md](../specs/predetermination-decision.md) section 7): "approve F4". The
approved pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-CH-DELIVERY approved (2026-12-11)

The owner approved gallery G-CH-DELIVERY (consistency fix F1: Edit Claim's Delivery row with Claims to Send and Send Again, the questions
before resending a claim the API still holds, Outstanding Insurance Claims' Delivery column, Claims to Send's corrected Failed line;
[CH-DELIVERY](../port-notes/CH-DELIVERY.md)): "G-CH-DELIVERY approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-PAYERS-ONE approved (2026-12-12)

The owner approved gallery G-PAYERS-ONE (consistency fix F10: one payer list. While the OpenPMS API is the dental clearinghouse,
Setup's Payer IDs opens Clearinghouse Payers, with a Search box, a Medicaid column and the other clearinghouses' payer IDs; Insurance
Plan's Search IDs picks from it; Edit Payer's Medicaid payer box; Payer IDs' line for other clearinghouses;
[PAYERS-ONE](../port-notes/PAYERS-ONE.md)): "G-PAYERS-ONE approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Alerts that open a setup window, an appointment or a patient; the Alerts window's tabs (2026-12-19)

The owner asked the OpenPMS API's session to "Improve alert messaging so they are more actionable by staff"; that session proposed three
new actions for the Alerts window (OpenSetup, OpenAppointment, OpenPatient; specification OpenPMS-Dental-API `7b3811e`, corrected in
`b63bd9c`). Asked on cards in this repository's session whether to build them as [alert-open-targets.md](../specs/alert-open-targets.md)
maps them, the owner answered: "Build all 3 can those be different tabs in the alert window?". Whether an alert's details keep their line
breaks: "Keep line breaks (Recommended)". Asked which split the tabs follow, the owner chose "By what to do (Recommended)": All, Claims,
Patients and appointments, Setup, Jobs and system, each with its count, an alert on the tab of the window its Open button opens, Mine a
check box over every tab. Mocks come first; the build is in the release after 0.5.

## G-ALERT-OPEN approved; a secondary's EOB not warned as unprintable (2026-12-19)

The owner approved gallery G-ALERT-OPEN (the Alerts window's tabs, the Open targets and the line breaks, f67cf6f41) as it is, the list
ending 15 px short of the details box: "Yes approve build it. Pull first". Its six after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv). The same answer goes ahead with the first of the three program
changes the OpenPMS API's printing of a primary's EOB in a secondary's mail packet (specification `90f10ed`) leaves: Send Claims no longer
warns that a secondary's attached EOB cannot be printed, since the API prints it in the packet. The other two (an "attach primary EOB"
choice in Edit Claim, and "Did every packet print?" naming the EOB) were not asked for at first; the button was decided next (below).

## A secondary claim's primary EOB: the API finds it; a button for a bulk check; the next release is 0.5.1 (2026-12-19)

The API recognises a primary's EOB among a secondary claim's attachments by the shown file name (starting `PrimaryEOB_` or `MedicalEOB_`,
or the word EOB), but Edit Claim's Attach Images always names a file by the patient and a number, so staff could not give one that name.
The OpenPMS API therefore finds the EOB itself, for a secondary claim it sends: the primary's ERA, or else the EOB scan of the primary
claim's insurance payment when that payment pays only this patient's claims; its work list asks staff only when neither gives one. A bulk
check's scan shows other patients and is never sent by itself. Asked whether Edit Claim should get an "Attach primary EOB" button for
that case, staff picking this patient's pages, the owner chose "Yes, add the button (Recommended)"; its design and mocks go to the owner
before it is built, with the Send Claims warning above. Asked the next release's version (it ships ALERT-OPEN), the owner: "0.5.1, but
don't release yet". The owner chose pictures of the pages ("Click page pictures"), drawn by the PDFium library ("PDFium library
(Recommended)"); the design is [primary-eob-attach.md](../specs/primary-eob-attach.md). Asked whether a bulk check's secondary claims
need a stopgap until 0.5.1 (they wait on the work list until then), the owner: "No, just get all done then deploy at once". So the
build follows its mocks without a separate review, and the owner approves the built gallery with release 0.5.1, which is deployed in one
step. The release was approved with the galleries
([G-PRIMARY-EOB and G-PROC-ATTACH-UX approved; release 0.5.1](#g-primary-eob-and-g-proc-attach-ux-approved-release-051-2026-12-19)).

## G-PRIMARY-EOB and G-PROC-ATTACH-UX approved; release 0.5.1 (2026-12-19)

The full run over main passed after one fix (b00dd6273), and the OpenPMS API's side was finished (API-Service e7af1a5, its full test run
green). Shown both galleries on one page, before and after at 100% and 150%, with the two points to judge (Attachments for the Claim's grid
does not highlight the row the lower half shows; the grid's text is small at 150%, as before), and asked, as a card, to approve both and
release 0.5.1 (the version, the tag and build, the commit to the API session, both installed together), the owner chose "Approve and
release". The galleries' rows are in approved.tsv (G-PRIMARY-EOB at 2aa7fba88, G-PROC-ATTACH-UX at 26224aeac).

Release 0.5.1 holds everything built since 0.5: the staff's follow-up FB-4e, NAMES (with NAMES-API and NAMES-WITHHELD), ALERT-OPEN,
PRIMARY-EOB with PDFium, and PROC-ATTACH-UX. No fork migration step (the level stays 2026121651); the program and the OpenPMS API
(specification `78577c9`, service `302ca0f`, its database steps pinned to the release commit fab9340f0) deploy the same evening ([v0.5.1.md](../release-notes/v0.5.1.md)).

## pdfium.dll carries Microsoft's C runtime linked in (2026-12-19)

The licence texts of the libraries compiled into pdfium.dll were added to THIRD-PARTY-NOTICES.txt; the file was then found to carry
Microsoft's C runtime linked in statically (it imports only KERNEL32, ADVAPI32, GDI32 and USER32), unlike the program's own native library,
which loads it from Windows. Asked, as a card, whether to accept it (the compiler's runtime, a System Library under GPL v3; Microsoft allows
programs to ship it; its source is not open), build PDFium ourselves, or drop the PDF page pictures, the owner chose "Accept, state it
(Recommended)". THIRD-PARTY-NOTICES.txt says so in its opening paragraph and the PDFium entry.

## The OpenPMS API names the records in its alerts, run items and refusals (2026-12-19)

Relayed from the specification session, where the owner said, of NAMES' rule that no patient names leave the API: "No patient names leave
the API: this is unnecessary. We'll replace db with all API eventually." and, of the API's refusals, "Names in refusals too." Confirmed in
this session, as cards: asked which permission keeps a user from seeing a name ("What permission doesn't allow user to see names?"), the
answer was the permission each record's window checks (a patient's: the Account module); then "Yes, with the permission rule
(Recommended)", "In 0.5.1 (Recommended)" and "Confirm: names in refusals". The API sends each reference's name, absent for a user without
that permission; the program shows it, and builds its own only where none is sent; no name is logged or stored. The design is
[record-names.md](../specs/record-names.md), sections 3 and 8.

## Scribing: diagnoses and treatment by CDT and the provider's words (2026-12-19)

The owner: "Make the design for scribing more concrete for the part for recording diagnosis and treatment. If there are standards, use
standard". Asked, as cards, after the standards were set out (CDT for procedures; ICD-10-CM, public domain, on dental claims; SNOMED CT's
General Dentistry Diagnostic set; SNODENT under the ADA's licence):

- How the spoken findings are coded: "Use CDT code and human language" (no diagnosis code from dictation).
- A finding with no treatment planned: "Both" (a condition on the tooth chart and a line in the clinical note).
- Whether every planned procedure needs an ICD-10-CM diagnosis: "No, need CDT because that's what claims send".
- "Completed" said with no matching planned procedure: "This is an observation. Record it as a state in the chart." (existing work, never
  a billed procedure).

The design is [scribing.md](../specs/scribing.md), section 7.1 (section 14, decisions 15 to 18).

## Scribing refined: quote-checked drafts, fast output, caching, the model (2026-12-19)

The owner asked the specification session to "refine the scribe design and see if there are new Anthropic APIs we can leverage for voice.
We are going to work on it next." Its findings (Anthropic's Messages API still takes no audio; which features may carry patient
information) and the choices made there were confirmed in this session, as cards:

- Each draft item carrying the transcript words it rests on, checked by the API and marked verified or not, never dropped, the review
  marking an unverified item and Play jumping to it: "Confirm".
- Fast output for the treatment plan and completing-procedure drafts, a setting for each kind: "Confirm".
- The model: "Opus 5.5 only" (relayed as "Opus 5.5, measure cheaper"; changed here: no cheaper model is measured).
- The drafting instructions and the practice's lists cached, the transcript last, and when the scribe work starts: "Confirm; after 0.5.1
  (Recommended)".

Not chosen there: refusing other models in the model setting, and keeping inference in one country. The design is
[scribing.md](../specs/scribing.md) (section 7; section 14, decisions 11 to 14).

## The provider's pictures and narrative for the claim (2026-12-19)

The owner: "While you are on this, revisit the experience of provider picking X-ray as attachments and write narrative for the claim. Make
sure the flow is intuitive." Asked, after a review of Attachments for the Claim (CH-AUTO-3):

- Procedures on the same tooth completed together sharing one choice of X-rays and one narrative: "Share, can separate (Recommended)".
- Two buttons in place of Complete, Save Draft and Later with the question on closing: "Keep all three".
- The provider's own saved phrases (Quick Paste) and spell check in the narrative: "Yes, Quick Paste (Recommended)".
- In release 0.5.1 with PRIMARY-EOB, or after it: "In 0.5.1 (Recommended)".

The design is [procedure-attachments-flow.md](../specs/procedure-attachments-flow.md) (PROC-ATTACH-UX).

## The image viewer maximised with an enhance bar; an image dropped into a mount (2026-12-18)

Staff request: "in the imaging module, allow to drag and drop a single image into an existing mount. In the imaging module, when double
clicking an image in the mount, make it go full screww, and add enhance bar on the side, with the zoom, contract etc". Asked how (cards):
full screen: "Open maximised (Recommended)" (an ordinary maximised window, replacing the rule of 2026-11-22 that the viewer never opens
maximised); the bar's changes: "Saved, as Enhance (Recommended)"; a drop on a filled slot: "Old to unmounted area (Recommended)". Design:
[imaging-viewer-enhance-and-mount-drop.md](../specs/imaging-viewer-enhance-and-mount-drop.md).

## The X-ray in its slot while capturing (2026-12-18)

Staff request (2026-12-17): "In the Imaging module, when taking xrays, the mount currently shows Yellow, then turns Green when xray is taken
in that space. I want to see the xray taken in that space, at the time of capture. Allow to take extra xrays. Even if the mount is full, can
keep taking xrays". Extras were already taken after a full mount (IMG-EXTRAS), but the window did not show them. Asked whether to build
[capture-slot-pictures.md](../specs/capture-slot-pictures.md) (each slot shows its X-ray when taken; the extras in a strip under the slots
with a next tile) or show mocks first: "Build it (Recommended)".

## Any period on every report (2026-12-18)

Staff request: "In OPen PMS, in the reports, I want to be able to do daily or very customized reports. RIght now can only do weekly, monthy,
not very felxibnle with reports." Asked (cards) where the limit was met: "Didn't know these existed" (the daily reports and Production and
Income's More Options); what "customized" means: "Any dates on every report". Design: [report-periods.md](../specs/report-periods.md).
Asked to build or see mocks first: "Mocks first"; the first day of the week: "Windows' setting (Recommended)". Shown the mocks
([rpt-period-mocks](../specs/rpt-period-mocks/README.md)): "Build it (Recommended)".

## Records named the way staff know them, not by their number (2026-12-19)

The owner: "program refers to claim numbers, but it's hard for staff to figure out which claim it actual is. Fix this UX", then "in
alerts", then "not limited to alerts, look broarder. Make it easier for staff to connect things. based on ID is not ideal". Asked on cards
how a claim is named: "Patient name, Date of service, Carrier and which insurance, Claim amount and status"; whether the internal number
still shows: "In the details only (Recommended)"; whether a named claim opens: "Yes, double-click opens"; mocks or build: "Build it".
Design: [record-names.md](../specs/record-names.md). Built in a3aac03c5; the gallery G-NAMES (the Alerts window before and after, at 100%
and 150%), asked on a card: "Approve".

## FB-4h: what is not valid (2026-12-19)

The owner: "In the Claim Edit window, when it says "The request is not valid", it need to provide more information about what's not
valid." No card: the request says what to do ([fb4-revisions.md](../specs/fb4-revisions.md#11-fb-4h-what-is-not-valid)).

## CH-SENDNOW: Send Later and Send Now (2026-12-21)

The owner asked: "In Edit Claim, when i click "Send Again" why is it trying to send the old iteration of the claim, instead of the new saved
claim?", then "Whats the point of having that "send again" button?" Send Again only put the claim back to Waiting to Send (the owner's
choice of 2026-12-11, consistency-fixes question 1); Claims to Send's Retry sends the failed claim file again as it was. Asked on a card
how Send Again should work, the owner answered: "Can you rename the button to what it actually does, and add another buttons to trigger
immediate send". Send Again is renamed **Send Later**, doing the same; **Send Now** beside it saves the claim with the window's changes and
sends it at once, as Send does; Claims to Send's Failed line says Retry sends the claim as it was sent
([consistency-fixes.md](../specs/consistency-fixes.md#ch-sendnow-send-later-and-send-now-2026-12-21)).

## CLAIM-FILES: PDF, Word and other files attached to a claim (2026-12-20)

The owner, with a picture of Attach Images refusing a file ("The file does not have a valid format"): "Unsupported attachement file in Edit
Claim. Make sure PDF, JPG, PNG, Word doc, all the most common types are supported." Asked on a card how PDFs and Word documents reach the
payer when the OpenPMS API mails or faxes the claim (it printed images only), the owner chose "API adds PDF pages (Recommended)": Attach
Images takes PDF, Word, text and the common images for every claim; the OpenPMS API adds a PDF's or TIFF's pages to the packet (its
specification and a design for its implementation written from here); a text file becomes a PDF when attached; a Word file goes as it is
where the connection sends files, and on the OpenPMS API route the program asks to save it as a PDF first
([claim-attach-files.md](../specs/claim-attach-files.md)).

Asked next on a card whether, until the API adds a PDF's pages, the program should attach a PDF's pages as pictures itself, the owner
answered: "Why don't you rename it to "Attached files", and allow not just images but also PDF, TIFF, etc to eb attached?" So Edit Claim's
**Attached Images** box is now **Attached Files** and **Attach Images** is **Attach Files**; a PDF or TIFF is accepted on every connection and
never refused: on the OpenPMS API route, until the API lists the feature, the program attaches its pages as pictures, and once it does, the
file as it is.

## Gallery pictures without a desktop (2026-12-20)

The owner: "For making galleries for review, why does some screenshot doesn't need desktop but some need? can you close this gap?" WPF
pictures need a display, which a disconnected Remote Desktop session lacks; a route through XPS and Windows' XPS rasterizer draws them
without one. Asked on a card whether to build it, the owner: "no, capture your invetigation". Recorded in
[the report](../reports/2026-12-20-gallery-pictures-without-a-desktop.md); nothing built.

## G-PATNUM: the patient number first in Family (2026-12-20)

On the gallery's approval card, the owner: "patinet number needs to be more obvious, should be the first one, then patient last name and so
on". Family's Patient Information starts with the patient number, in bold, for every practice
([patient-number-shown.md](../specs/patient-number-shown.md)). The second round, on its card: "Approve (Recommended)"; its pictures are in
the approved list (G-PATNUM).

## Patient number in place of the chart number; the claim number in Account (2026-12-19)

The owner: "I want to use PatNum everywhere, instead of Chart number. Whenever it's showing chart number, switch it to patient number. For
claims, each unique claim has a claim number, i want that claim number to be show in the acount module under the claim. Just like how
Payment has payment number." Asked on cards: where, "Everything staff see (Recommended)" (the chart number stays a field; integrations
keep what each one's setting sends); the claim number, "With payment numbers (Recommended)"; the design's list
([patient-number-shown.md](../specs/patient-number-shown.md)), "Build it (Recommended)". This changes NAMES' "In the details only" for
Account's claim rows and NAMES' chart number in image capture recovery and the camera bar.

## FB-4g: the Chart flickers (2026-12-19)

The owner: "Whenever I add treatmetn via the quick buttons or procedure buttons or single click, the chart flickers. Find out why, nad make
everything smooth, no flickering of the chart when going between pages, or selecting checkmarks or clicking buttons." No card: the request
says what to do. Measured, then fixed: [fb4-revisions.md](../specs/fb4-revisions.md#10-fb-4g-the-chart-flickers).

## FB-4f: a print crash and the tooth chart's drag (2026-12-19)

The owner: "I was clicking around the chart, and openpms crashed. Also, when draggin the tooth chart to be bigger or smaller, it lags,
why?", with a picture of the error window (Print Progress Notes, "Parameter is not valid" from the printer). Asked on cards: the print
crash, "Fix it (Recommended)" (catch the printer's refusal, show a message, keep running); the drag, "Outline, then lay out
(Recommended)" (a frame shows the new size while dragging; the module is laid out once when the grip is let go). Design:
[fb4-revisions.md](../specs/fb4-revisions.md#9-fb-4f-a-print-crash-and-the-drag). Built in 2907d5c69; the gallery G-FB4F (the grip held,
before and after at 100% and 150%, and the real program), asked on a card: "Approve".

## FB-4e: G-FB4E approved; no fix release (2026-12-19)

The staff's report after 0.5 ([fb4-revisions.md](../specs/fb4-revisions.md#8-fb-4e-the-staffs-follow-up), a35cdc504). Asked on cards
whether to make a fix release for the Treatment Plan crash: "Wait for the next version" (the fix ships with the next release). The gallery
G-FB4E (the tooth chart at its largest, the group note menus, before and after at 100% and 150%): "Approve". Its six after pictures are
rows of approved.tsv.

## Prosthetic claims dated on the seat (SEAT-DATE) (2026-12-19)

The owner, in the OpenPMS API's sessions (relayed, and confirmed here on a card the same day): the payer "pays for Crowns, Bridges, and
dentures and such on the day of delivery, not on the day of preparation. So, for crowns and bridges, the CDT code I use as preparation
(day 1), and a no fee code for Crown Seat (Day 2). Technically, The claim for these types of procedures, specifically that code, needs to
be submitted on the 'seat date', not the 'preparation date'." Then: "What you should do, is use the no fee code date as the procedure date
in these cases". On cards there: which date "Claim only" (the chart and ledger keep the preparation date); until the seat "Hold, then
auto-send"; payers "[the payer] only"; when "Always"; the code groups, all four offered; never seated, "No seat booked, or missed"; past
claims "Leave them". The design's seven questions, each "(Recommended)": a [the payer's] secondary behind another payer's primary "Wait for the
seat"; two units seated on different days "Each when seated"; a seat code with no tooth "All of its group"; the code lists "Accept all";
a held claim's status changed by hand "Refuse; use Send on Prep Date"; New Claim with a held part "Open both claims"; the rule turned off
while claims wait "Keep waiting".

Asked here whether to confirm the seven answers: "Confirm all seven (Recommended)". Asked when to do the program's part: "Design and
coordinate with the clearinghouse session for building". Design: [seat-date-claims.md](../specs/seat-date-claims.md); the API's part is in
OpenPMS-Dental-API-Service `docs/seat-date-claims.md` (specification OpenPMS-Dental-API 003f1f2, 29d54a2).

## The Camera button opens Quick photos (2026-12-20)

The owner, in the OpenPMS API's session (relayed): "In the image module, when clicking directly at camera, I want the setting to be: open
quick photos, can you change it for me". Confirmed here: a practice-wide setting, **Camera button opens**, with three choices: Quick
photos; the last session used (the button's behaviour until now); a particular photo mount layout. Asked on a card which choice every
practice starts with, also after an update: "Default to Quick photos". A selected photo mount of today with an empty photo slot is still
continued by a plain Camera click. Design: [imaging-camera-button.md](../specs/imaging-camera-button.md).

## Names in place of numbers, everywhere staff look (NAMES-2, 2026-12-20)

The owner, in the OpenPMS API's session: "The idea is to make things more actionable for staff. If IDs are being referred, staff don't
know how to associate that information. Look across the board ... don't look just in alerts. Look at everything", in release 0.5.2.
Confirmed here on a card that said what it means for the program (every place staff see an internal number shows what they recognise:
patient, date, code, tooth, carrier, amount; the patient number and the claim number stay, with the name beside them, by the decision
"Patient number in place of the chart number" of 2026-12-19; the CRM window's "Chart #" becomes "Patient #"): "Confirm, in 0.5.2".
Inherited Open Dental texts that change are deviations, recorded in the package's port note.

Stored text: asked on a card about the API session's one-time database script that writes names into saved tasks, task history, notes
and Audit Trail entries, which the common rule of 2026-12-19 (a record's name is never logged or stored with the text) and the Audit
Trail's purpose argue against: "Rewrite all as planned". **Superseded the same day:** with both sessions' plans side by side in the
OpenPMS API's session, the owner asked "What's a consistent plan then?" and chose "Yes, this plan (Recommended)"; confirmed here on a card
that restated it: "Confirm this plan (Recommended)". The plan: new text is written with record references (the program: the record's
number in a fixed form, never a name); every screen that shows stored text (Alerts, Workflow, Tasks, task history, Audit Trail) names the
numbers when it shows them, so old rows read right too; the one-time rewrite (the OpenPMS API session's work) changes only working text
that other screens and printouts show: tasks, the few notes, and the API's alerts and run items; the Audit Trail and task history stay
exactly as written. The common rule holds; no exception.

## Standing rule: know as much as possible before the patient's visit (2026-12-20)

The owner: "Add standing rule: find out as much information as possible before the patient visits so the clinic can be
transparent with parents and prevent write offs". Added to this repository's [CLAUDE.md](../../CLAUDE.md) (Product).

## Why a procedure's insurance is $0, and the Appointments module's marks (PAYER-FREQ, 2026-12-20)

Two additions to PAYER-FREQ for release 0.5.2, given by the owner in the OpenPMS API's session and confirmed here on cards.
- "Any procedure over a limit shows $0 insurance: make sure program shows why so staff understands": confirmed "Confirm,
  in 0.5.2"; where the reason goes on a Treatment Plan row: "In the description" (as Open Dental's discount-plan rows, so
  it also prints). A deviation from Open Dental, which shows the reason only for discount plans.
- "Also close the gap in the ux" and "We want that info available and ready to act on before patients visits to prevent
  future write offs": a mark on each appointment the payer's limits affect, a line in its bubble, a double-click to where
  staff act; confirmed "Confirm, in 0.5.2"; how the mark appears: "Always, in the corner".
- "It should also be reflected in the estimates that we give to patients directly" (also relayed): covered by the answer
  "In the description", whose card said the reason prints on the patient's treatment plan as the discount-plan text does.
Design: [payer-history-frequencies.md](../specs/payer-history-frequencies.md) sections 1.5 and 1.6.

## PAYER-FREQ confirmed; release 0.5.2 carries SEAT-DATE and PAYER-FREQ (2026-12-20)

The owner's answers for the program's part of the payer's history and frequency limits, given in the OpenPMS API's session
(2026-12-19, "Leave (a), button now"), confirmed here on a card that said what they mean: the Treatment Plan's estimate and its Show
Max/Ded stay as they are; Edit Appointment gets a "Read Payer History" button now; the API's new alerts open the Treatment Plan or Setup
> Preferences > Treatment Plan: "Confirm". Design: [payer-history-frequencies.md](../specs/payer-history-frequencies.md). The owner, in
the API's session: "I want those 3 features to be in before the release" (the API's seat-date claims, a plan's amounts from the payer
and the payer's history); asked here whether program 0.5.2 waits for PAYER-FREQ too, so it ships with SEAT-DATE: "Both in 0.5.2".
0.5.2 is released after both are built, their galleries approved and one full test run, with the API release that has all three.
Release 0.5.2 (2026-12-20) holds everything built since 0.5.1: FB-4f to FB-4h, CHART-PATNUM, SEAT-DATE with SEAT-DATE-3, IMG-CAMBUTTON,
PAYER-FREQ, NAMES-2 and TOOLBAR-ROWS, each gallery approved, after one full test run over `main`. No fork migration step (the level stays
2026121651); the OpenPMS API (specification `a120e06`, the service `0b923e9`) deploys first, the same evening
([v0.5.2.md](../release-notes/v0.5.2.md)).

## G-NAMES2 approved (2026-12-20)

After the link to the gallery, on a card that quoted a task's text named in full ("Call Sampleton, Alex, Patient #1 about the claim of
Sampleton, Alex, 06/30/2026, Example Dental Benefits (primary), $168.00, Sent 07/01/2026 (claim #1)") and offered a shorter form: "Approve
as drawn (Recommended)". G-NAMES2, names in place of numbers where staff look ([port note NAMES-2](../port-notes/NAMES-2.md), f2d26a7b8):
its 14 after pictures are rows of approved.tsv. The CRM contact window (WPF) is drawn when the desktop session is connected.

## G-SEAT-DATE-3 and G-NAMES2-CRM approved (2026-12-20)

With a desktop connected ("You have desktop now"), the two WPF galleries were drawn and, after the links on two cards, both answered
"Approve (Recommended)". G-SEAT-DATE-3 ([port note SEAT-DATE-3](../port-notes/SEAT-DATE-3.md), 810a9a2a5): the code groups editor, the
carrier picker and its filter, the seat-date settings by name, and the Workflow settings' Edit... buttons drawn whole; its 18 after
pictures are rows of approved.tsv. G-NAMES2-CRM ([port note NAMES-2](../port-notes/NAMES-2.md), b99aad888): the CRM contact window names a
linked patient ("Casey Example, Patient #601"), also with click-to-call off, ready and not registered; its 10 after pictures are rows of
approved.tsv.

## Standing rule: names where staff look, ids where Claude reads (2026-12-20)

After the NAMES-2 answers: "Things that staff see directly should have names, and IDs are too opaque to understand for staff. But for
things like audit trail, mostly is consumed by you, Claude. Those can be IDs. Keep this as a rule." It refines the common rule "Staff see
records by what they recognise, not internal numbers" of the same day: text staff see directly (screens, tasks, alerts, Workflow,
messages, printouts for staff) names the record; records read mostly by Claude or by tools (the Audit Trail, logs) store and may show ids,
and need not be named on display.

## G-PAYER-FREQ approved; a frequency limit's $0 shows in both modes; task boxes show names (2026-12-20)

After the link to the gallery, on cards: "Approve (Recommended)". G-PAYER-FREQ, the payer's history before a visit in Edit Appointment,
the Alerts window, the Treatment Plan rows and the Appointments module ([port note PAYER-FREQ](../port-notes/PAYER-FREQ.md), cbcf6b340):
its 26 after pictures are rows of approved.tsv.

Asked whether the Treatment Plan, with "Use Ins Max and Deduct" unchecked, should show the API's $0 override for a payer's frequency limit
as $0 (it showed the plan's base estimate; the program's own "Frequency Limitation" already showed $0 in both modes): "$0 in both modes
(Recommended)". Primary and secondary both show $0 for an override of 0 with a frequency limit's note, whatever the checkbox says.

NAMES-2, asked how the Edit Task and Edit Task Note boxes, where staff type, show the record numbers that new task text stores: "Names,
saved as numbers (Recommended)": the box shows each record's name as one protected unit, and saving writes it back as its number.

NAMES-2, asked whether the about 50 Audit Trail texts inherited from Open Dental that store a patient's name in the entry (for example
"Delete for patient: <name>, $120") should write "patient #N" instead, the Audit Trail naming it when shown, the owner asked "I think we
want to hang patient name everywhere for easy consumption. Why use patient number?". Told that every screen shows the name and only the
stored text holds the number (a name that changes reads right in old entries, the text is copied to exports, printouts and logs, and the
screen shows a name only to a user who may see that patient): "Audit trail store ids". New entries store "patient #N"; old entries are
never rewritten; employee, referral and user names stay. A deviation from Open Dental, recorded in the package's port note.
Then: "You can change existing od behavior to store ids": every text inherited from Open Dental that stores a record's name (Audit Trail,
tasks, notes) may be changed to store its id in the same form, each a deviation recorded in the port note.

## G-SEAT-DATE and G-IMG-CAMBUTTON approved (2026-12-20)

After the links to both galleries: "Approve both". G-SEAT-DATE, Edit Claim's strip for a claim waiting for its seat, its released line
and Claims to Send's Waiting for Seat ([port note SEAT-DATE](../port-notes/SEAT-DATE.md), 668ed9f90): its 8 after pictures are rows of
approved.tsv. G-IMG-CAMBUTTON, Setup > Preferences > Imaging - General's Camera button opens ([port note
IMG-CAMBUTTON](../port-notes/IMG-CAMBUTTON.md), 80d30be3d): its 4 after pictures are rows of approved.tsv. The links named one point:
in the pictures dated on the seat, the sample claim's date of service is still the preparation day.

## No button alone on a toolbar row (TOOLBAR-ROWS, 2026-12-20)

The owner: "Redo tool bars to avoid having a single button taking a whole row" and "Ex the refresh button taking a whole row in CRM". A
button that would stand alone on a row of actions above a window's or module's content joins the nearest row where it belongs, and the
row is freed; a dialog's bottom row and a column of buttons beside a list are not toolbar rows. Added to the layout rules
([UI-12](../port-notes/UI-12.md), section 1). Design: [toolbar-rows.md](../specs/toolbar-rows.md).

**G-TOOLBAR-ROWS approved**, on cards after the gallery's link (11 windows shown, 128 pictures changed): "Approve (Recommended)"; its 128
after pictures are rows of approved.tsv. On the same cards: Select Patient's Keyboard button, beside its group's title, "Leave it"; a
button that ends a group or sits beside a group's title is not a toolbar row, "No, keep as is"; on a filtered contact tab, Filter, Clear,
Open and Add a number on a third filter row, "Acceptable".

## G-RPT-PERIOD and G-FB4 approved (2026-12-18)

Asked on a card what "ok, build it" meant after the links to both galleries: "Approve both galleries". G-RPT-PERIOD, any period on every
report ([port note RPT-PERIOD](../port-notes/RPT-PERIOD.md), 4bcc46772): its 84 after pictures are rows of approved.tsv. G-FB4, the
staff's third round ([port note FB-4](../port-notes/FB-4.md); FB-4a and FB-4b 7174ea6ef, FB-4c abe1c16fd): its 16 after pictures are rows
of approved.tsv.

## G-IMG-VIEW2 approved (2026-12-18)

The gallery of the image viewer with its enhance bar and an image dragged into a mount ([port note IMG-VIEW2](../port-notes/IMG-VIEW2.md),
9f90637fe), asked on a card: "Approve". Its six after pictures are rows of approved.tsv.

## G-IMG-SLOTPIC approved (2026-12-18)

The gallery of the X-ray in its slot while capturing ([port note IMG-SLOTPIC](../port-notes/IMG-SLOTPIC.md), 41263f168): "G-IMG-SLOTPIC
looks good". Its eight after pictures are rows of approved.tsv.

## FB-4: the staff's third round (2026-12-15)

The requests are quoted in [fb4-revisions.md](../specs/fb4-revisions.md). Asked whether to build the design as written or show mocks
first (2026-12-16): group notes (always ready to type, the bar selects, procedures above their note, a new group note opens the Group Note
window): "Build it (Recommended)"; the tooth chart (the columns on its right narrow down to what they need): "Build it (Recommended)"; claim
attachments as pictures: "show indiviadual pictures, not as mounts, I don't need to ever attached mounted images. Make sure they're dated and
show tooth numbers under each thumbnail." Which folders Attach Images shows is chosen in Setup, per image folder (the owner's own request:
"or make it customizable which folders are seen there in the Setup"; none chosen: every folder). The new group note's window brings back the
step FB-2a 3.6 replaced (2026-12-03).

## Galleries G-FB3 and G-FB3g approved (2026-12-12)

The owner approved both galleries: G-FB3 (FB-3 as built: group notes opened by a click, the Chart's right-click menus, Procedure Info,
the resizable tooth chart, Family's Recall and plans, deleting from the treatment plan, visits on procedure buttons, the Setup menu's
submenu marks; [FB-3](../port-notes/FB-3.md)) and G-FB3g (a code's default notes in the visit's group note, Procedure Info's pointer,
Edit Procedure Code's captions; [FB-3g](../port-notes/FB-3g.md)): "All approved". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Every window in the new look (2026-12-11)

The owner reported: "edit cell window style doesn't match the theme" (Graphic Reports, a cell's Edit Cell window), then asked: "are there
more that didn't get to the new theme? fix all of them". So every window staff can see gets the program's look: the graph library's charts
on screen (printouts unchanged), the imaging capture windows, the Topaz signing window and the windows made inline; a test fails for a new
window without the look. The windows found and how each gets the look: [dash-theme.md](../specs/dash-theme.md),
[port note DASH-THEME](../port-notes/DASH-THEME.md).

## Galleries G-DASH-THEME, G-PREDET-F7, G-ALERTS-ONE, G-CH-PAYERCARRIER, G-INSCHECK-TIME and G-CH-PAYERCARRIER-2 approved (2026-12-12)

The owner approved six galleries at once: "Approve all".

- **G-DASH-THEME:** every shown window in the program's look, the dashboard's charts in the theme's tokens, printouts unchanged
  ([DASH-THEME](../port-notes/DASH-THEME.md)).
- **G-PREDET-F7:** consistency fix F7, procedures only declined treatment options hold need no predetermination; the Predet cell
  shows "Declined" ([predetermination-decision.md](../specs/predetermination-decision.md)).
- **G-ALERTS-ONE:** consistency fix F9, one alert list in the Alerts menu, program and workflow alerts together
  ([ALERTS-ONE](../port-notes/ALERTS-ONE.md)). The Workflow window's Alerts tab is gone, so its six pictures (workflow-alerts,
  workflow-alerts-no-setup and workflow-alerts-respond, at 100% and 150%) were removed from approved.tsv.
- **G-CH-PAYERCARRIER:** consistency fix F2, Edit Payer shows the address and tax ID its carriers give, read only, with Edit Carrier
  buttons; Edit Carrier's Tax ID box and payer line ([CH-PAYERCARRIER](../port-notes/CH-PAYERCARRIER.md)).
- **G-INSCHECK-TIME:** consistency fix F6, the insurance check runs at the Scheduled Processes times; Workflow Setup shows a
  practice job's schedule read only ([INSCHECK-TIME](../port-notes/INSCHECK-TIME.md)).
- **G-CH-PAYERCARRIER-2:** Edit Payer shows the address and tax ID in use as the OpenPMS API gives them, with notes for carriers not
  saved yet and for an older API ([CH-PAYERCARRIER](../port-notes/CH-PAYERCARRIER.md)).

The approved pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Scheduled Processes' rows run by the OpenPMS API; periodic work goes to the API (2026-12-12)

Nothing runs Scheduled Processes' Recall Sync and Statements rows (Open Dental's service is not shipped), and its Create Adjustments and
Change Ins History boxes wait for the OpenPMS API's insurance check ([INSCHECK-TIME](../port-notes/INSCHECK-TIME.md)). The owner was asked
four questions (the recommendation first in each) and answered:

1. **Statements: how are they sent?** Options: one program computer sends them automatically (recommended); the API raises an alert and
   staff send them; the API makes and sends them itself. The owner: "3. In the future, avoid using a program computer to periodic task.
   This should go to API. Add standing rule". The OpenPMS API makes and sends statements, and the standing rule "Periodic work runs in
   the OpenPMS API" is in CLAUDE.md. It replaces O-11 of [net10-plan.md](../specs/net10-plan.md) (2026-11-08: a runner in the program
   on one workstation), which was never built; the HIE export goes to the API the same way.
2. **Recall Sync: who runs it?** Options: the program on one computer (recommended); the API triggers the program; the API runs it itself.
   The owner: "API runs it itself".
3. **Create Adjustments and Change Ins History: write their API part now?** The owner: "Yes, write it now (Recommended)": their
   operations go into the API specification, with a design for the API's implementation.
4. **Order.** The owner: "All in one design (Recommended)": one design for the four rows, then Recall Sync and the API part, and
   Statements as its own package.

## Scheduled Processes in the OpenPMS API: the design's four answers (2026-12-12)

The design [scheduled-processes-api.md](../specs/scheduled-processes-api.md) asked four questions (the recommendation first in each);
the owner chose the recommendation in all four:

1. **Recall Sync: the recalls area moves to the API whole, or only the nightly job?** "Whole area (Recommended)": one recall rule in
   the API and one writer of `recall`, `recalltype` and `recalltrigger`; the program's recall writes go through the API in one release.
2. **Mail statements: does the job make them too?** "Yes, print batch (Recommended)": one print-ready PDF per run and an alert, as the
   claim mailings; staff print it and mark it mailed.
3. **The statement's layout in the API?** "Practice's layouts (Recommended)": the API draws the practice's statement sheet layouts.
4. **Create Adjustments?** "Match the payer (Recommended)": the benefit year's adjustment row is set to match the payer's figures,
   less the practice's own claims, replacing it, instead of a new row each verification.

## The program's other periodic jobs; the Open Dental Service monitor removed (2026-12-12)

A sweep of the program for periodic work under the new rule (periodic work runs in the OpenPMS API) found practice-wide jobs that run on
every program computer, jobs that run on one chosen computer, and jobs set up in the program that nothing runs since Open Dental's
service is not shipped (the list is in the [roadmap](../roadmap.md)). The owner was asked two questions:

1. **Every program computer checked Open Dental's service heartbeat, which nothing writes, and raised "No instance of Open Dental Service
   is running."; remove the monitor and its alert?** The owner: "Remove it (Recommended)". The E-mail Inbox's Refresh, which needed that
   service for a POP3 address, downloads the address's new mail in the window itself, as for Gmail and Microsoft 365 addresses.
2. **How should moving the other periodic jobs to the API be planned?** Options: one design after the Scheduled Processes packages
   (recommended); only the jobs nothing runs, first; later. The owner: "One design, after SP (Recommended)".

## Open Dental's service jobs in the OpenPMS API: seven answers, and the next release's batch (2026-12-12)

The owner: "Close gaps from open Dental's service". The design [od-service-jobs-api.md](../specs/od-service-jobs-api.md) asked seven
questions (the recommendation first in each); the owner answered:

1. **Billing jobs (repeating, payment plan and recurring charges, Family Balancer, automatic ERA posting): move each now, or wait for
   the billing engine?** "Move each now (Recommended)": each job's rule, runs and manual run live in the API, which writes that job's
   billing rows; one ordered billing run.
2. **E-mail: the area moves to the API whole, or the inbox is checked only when the window opens?** "Area moves whole (Recommended)".
3. **Alerts: the API raises maintenance, inventory, clock, radiology and connections alerts, with recipients and the Reminder and Stock
   kinds?** "Yes, API raises them (Recommended)".
4. **Meanwhile, the program keeps running the jobs that work today until each API job ships?** "They will be deployed together": each
   program timer is removed in the release that ships its API job.
5. **Automation an adopted database left on: off until turned on in Open PMS, or run at once with Open Dental's catch-up?** "Run at once".
6. **Other clearinghouses' reports: an API adapter per clearinghouse when turned on, or all ten now?** "Skip making changes to the
   built-in clearinghouse": the program keeps retrieving them as today.
7. **ITRANS carrier list: read by the API from a shared folder, or kept on one program computer?** "Actually skip this work for now".

**The next release** (asked with these): "SP + all OS packages": the Scheduled Processes packages (SP-INS, SP-RECALL, SP-STMT) and
OS-ALERTS, OS-DATA, OS-VENDOR, OS-EMAIL and OS-BILLING are built, program and API, before the next release, and deployed together.

The owner confirmed it the same day: "Let's release when this batch of changes are built", and "Parallelize work if you can".

## The recalls area in the OpenPMS API: three answers (2026-12-12)

Writing SP-RECALL's API part ([scheduled-processes-api.md](../specs/scheduled-processes-api.md) section 3) raised three questions; the
owner chose the recommendation in each:

1. **Procedure Code Tools' "Recall Types" reset** (writes built-in default recall types, triggers and recalls; in the API it would be a
   reference-data importer, which the rule forbids; in the program a second writer): "Remove it (Recommended)". A deliberate removal:
   recall types are the practice's reference data, kept as reviewed SQL.
2. **Database Maintenance's two recall repairs** (temporary recall types for orphaned recalls; deleting triggers with bad codes): "Move
   them to API (Recommended)": API operations that Database Maintenance calls.
3. **The Recall Sync job on upgrade** with no time set in Scheduled Processes: "Enabled, with alert (Recommended)", as the insurance
   check.

## The alerts the OpenPMS API raises: three answers (2026-12-12)

Writing OS-ALERTS' API part ([od-service-jobs-api.md](../specs/od-service-jobs-api.md) section 3; specification `6791178`, `816c76d`,
`7951d4d`; service design `32ae5d9` `docs/practice-alerts.md`) raised three questions:

1. **A maintenance item assigned to a user group:** "One per group (Recommended)": one shared alert for the group; any member's
   acknowledgement counts for all (the program gave each member their own alert).
2. **Inventory alerts from a job every 5 minutes** (the program refreshed them at once after each stock change): "Yes, 5 min is fine
   (Recommended)"; the interval is the job's setting.
3. **Who sees inventory low-stock and expiring alerts:** "Inventory users only": the users who hold the InventoryAdjust permission (not
   everyone; the specification addresses an alert to a permission's holders).

Also in the specification, as written: the checks' values (4 hours, 5 seconds, 24 hours, 6 failures, 50%) are the jobs' settings; the
clock check runs from the API's host against the database server's time; radiology orders raise one alert per user linked to the
provider; these alerts resolve themselves when their condition goes. A person acknowledges them; maintenance reminders and stock
alerts cannot be resolved by hand (the API answers 409 `resolves_itself`; corrected 2026-12-12 to match the specification at ac7d8a4).

## CareCredit's connection and two OS-DATA answers (2026-12-12)

- **CareCredit** ([od-service-jobs-api.md](../specs/od-service-jobs-api.md) section 5): the staff screens called Synchrony from the
  program with the credentials, which the decided design puts in the API's key store. The owner: "Whole connection in API
  (Recommended)": the API is the only component that talks to Synchrony; the program asks it for the pages and opens them.
- **Claim snapshots** (OS-DATA; specification `437b82d`, service design `4832ff5`): Preferences hid the trigger and time unless the
  trigger was already Service, with Enabled read-only. The owner: "Always show them (Recommended)".
- **The HIE export's Medicaid-only filter** checked the carriers of all queued patients at once. The owner: "Each patient's own plans
  (Recommended)".

## The e-mail area in the OpenPMS API: four answers (2026-12-12)

Writing OS-EMAIL's API part ([od-service-jobs-api.md](../specs/od-service-jobs-api.md) section 6) raised four questions; the owner chose
the recommendation in each:

1. **Credentials sealed under a new key-store key** (`email-credentials-key`), taken over from the practice database at deploy: "Yes,
   new key (Recommended)".
2. **The Recall List's and Confirmation List's e-mails honour unsubscribes and do-not-contact**, as the API's own e-mail does: "Yes,
   honour them (Recommended)".
3. **The API's Gmail service-account sender** once the practice's addresses are signed in: "Retire it (Recommended)".
4. **Direct certificates move to one practice-wide store at the API** and are imported once more: "Yes, import once (Recommended)".

## Statements in the OpenPMS API: two answers (2026-12-12)

Writing SP-STMT's API part ([scheduled-processes-api.md](../specs/scheduled-processes-api.md) section 4) raised two questions; the owner
chose the recommendation in each:

1. **The e-statement vendors' sign-ins** move from the practice database to the API's key store (a new key), taken over at deploy by a
   script the owner runs: "Yes, to key store (Recommended)".
2. **Merge Patients** moves statement, recall and e-mail rows itself, while the API already has a merge: "Merge through the API
   (Recommended)". The program's Merge Patients asks the API, so each table keeps one writer.

## The API's service is private; references to it; e-mail follow-up (2026-12-12)

- **The OpenPMS API's service repository is private** (owner, 2026-12-12: "Clearinghouse is actually in private repo. The API service is
  private"). Public documents keep naming its commits and design files as they do: the owner, "Keep as they are". On how it relates to
  Open Dental's code, the owner: "The service is written in rust. It's a new implementation. The code is not copy and pasted".
- **OS-EMAIL's follow-up** (specification `1db2b33`, service design `7d0053d`): bulk e-mail to patients (recall, confirmation, reminder,
  general) honours unsubscribes, chart opt-outs and do-not-contact through one rule in the API, and the list windows show who is skipped;
  statements and payment-failure notices are account e-mail and are never skipped for an unsubscribe. The Gmail service-account sender
  retires. A statement set to e-mail for a patient whose chart opts out of e-mailed statements: the owner, "E-mail anyway (as today)".

## Statements can't be opted out (2026-12-12)

The owner: "Statement can't be opt-out". Asked what happens to the chart's Statements e-mail opt-out (which also stopped the recurring
charges' failure e-mail): "Remove it; failures always go (Recommended)". The communication opt-out window no longer offers it, existing
ticks are ignored (Open Dental's table is unchanged), and statements and payment-failure e-mails always go to the patient's address
(OS-EMAIL).

## The program links in the OpenPMS API: three answers (2026-12-12)

Writing OS-VENDOR's API part ([od-service-jobs-api.md](../specs/od-service-jobs-api.md) section 5; specification `081468b`, `9abcae8`,
`7d9e965`; service design `a253c20`, `0bce656`) raised three questions:

1. **PaySimple's key and Transworld's SFTP password**, also used by staff actions that were to stay in the program (charges, A/R Manager
   sends): "Move the staff actions now". No credential is kept in two places: those staff actions go through the API in this release,
   and the same holds for every processor whose credentials the API's billing jobs need (OS-BILLING).
2. **Vendor identifiers** (Podium's integration name and CareCredit's partner code were Open Dental's own): "Practice's own, as
   settings (Recommended)". The practice enters what each vendor issues it; nothing is sent under Open Dental's identity, and the link
   stays unusable until it is set.
3. **Transworld's first run** after the release, with its backlog since Open Dental's service last sent: "Run at once".

Also: EdgeExpress's reconcile job (every 2 minutes on the program's vendor job host) is periodic work, so it moves to the API with
OS-BILLING.

## Desk card charges stay in the program; Open Dental's name no longer sent (2026-12-12)

Changed on 2026-12-28 for the calls that need no workstation: [the server calls the connected programs](#the-server-calls-the-connected-programs-itself-where-it-can-2026-12-28).

- **Card data and the API.** Asked whether card numbers should pass through the API (PCI scope) for PaySimple's desk charges, the
  owner: "One time transactions still stay with the client. Are we storing cc numbers? Do we have periodic charges?" The answers: no
  full card or bank number is stored (masked numbers and processor tokens only; Open Dental's `StoreCCnumbers` is forced off), and the
  periodic charges (Recurring Charges, from saved tokens; Repeating Charges, ledger only) move to the API with OS-BILLING. For where
  the processors' credentials live: "Both, encrypted (Recommended)". Desk (one-time) charges, refunds and voids for every processor
  stay in the program with its encrypted copy of the credentials; the API keeps its own encrypted copy for the periodic work and status
  checks. Card and bank numbers never reach the API. This narrows the earlier answer "Move the staff actions now" to the actions that
  carry no card data (Transworld's A/R Manager sends and status updates).
- **Open Dental's name sent to outside parties:** "Open PMS's name; CDAnet as is (Recommended)". EHG statement uploads, Direct mail
  acknowledgements and HL7 messages name Open PMS (HL7's sending application becomes a setting, so an interface expecting the old name
  can be set); CDAnet's certified software ID stays until Open PMS has its own certification (until [2027-01-01](#canadas-claims-go-out-without-the-certification-2027-01-01): the practice types in
  the one its network gives it).

## Recurring charges in doubt (2026-12-12)

Writing OS-BILLING's API part ([od-service-jobs-api.md](../specs/od-service-jobs-api.md) section 7): a recurring card charge whose
processor answer is lost and cannot be looked up. The owner: "Wait for a person (Recommended)": never retried; an alert asks staff to
check the processor and resolve it in the Recurring Charges window.

## Change Ins History: which history row a payer's line updates (2026-12-12)

SP-INS reads the dates in a payer's eligibility answer (EB13 procedure codes) into Insurance History. As built, a line updated a row only
when its code was exactly that row's History Proc Code, so lines for D0274, D0330, D0150, D1120, sealants and fluoride were skipped. The
owner: "Match the row's code group (Recommended)": a line also counts for a row whose code group includes its code; a code in no history
row's group is still skipped with its reason.

## Testing parallel tracks: one full run for the batch (2026-12-12)

Seven tracks of one batch each ran the whole test run (`-Mode Full`) behind the one machine-wide test lock, so they queued for hours. The
owner: "each track runs only its build and related suites, with one full run after they all land. Make this the standing rule". Each
track's gate is its build and the suites its change affects; the lead runs one full run over `main` after the batch's tracks have
landed (CLAUDE.md, "Fast iterations").

## Gallery G-OS-ALERTS approved (2026-12-12)

The owner approved G-OS-ALERTS (the alerts the OpenPMS API raises: the Alerts window with a maintenance reminder and a stock alert,
Time Synch's check box and Chart > General's radiology text; [OS-ALERTS](../port-notes/OS-ALERTS.md)): "Approve". The approved
pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Patient merge moves recalls through the OpenPMS API, in this batch (2026-12-12)

With the recalls area routed through the API (SP-RECALL), Merge Patients still moved `recall.PatNum` itself. The owner: "API
operation, this batch (Recommended)". Merge Patients through the API (`mergePatients`, spec 1d7ec5c; the SP-STMT answer above) leaves
the merged chart's recalls in place and syncs the kept chart's recalls through the API, so it ships in the same release as SP-RECALL
and the program no longer writes recall rows in a merge (corrected 2026-12-12: Open Dental never moved recalls in a merge).

## Gallery G-SP-RECALL approved (2026-12-12)

The owner approved G-SP-RECALL (the recalls area through the OpenPMS API: Scheduled Processes' Recall Sync line, Recall Types' Sync
following the API's run, Procedure Code Tools without the Recall Types reset; [SP-RECALL](../port-notes/SP-RECALL.md)): "Approve". The
approved pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Statement production rows from Billing (2026-12-12)

Given in the OpenPMS API service's session and reported here by it. Open Dental's Billing sends never wrote `statementprod` rows (the
statement data built for a batch never lists them, so the batch sync wrote nothing), so Late Charges never reached statements sent from
Billing. The owner: "Fix the bug, consistently". The API's Billing sends write the rows, also with DocNum 0 for electronic statements sent
without a PDF; every statement path in the program writes them the same way (SP-STMT). Late Charges may now reach accounts it did not reach
before.

## Merge Patients moves the EHR record (2026-12-12)

When only the merged patient has an `ehrpatient` row, Open Dental's merge means to move it to the kept patient ("bring the patfrom entry
over"), but its update keys on the new PatNum, so nothing moves. The owner: "Move it (fix the bug) (Recommended)". The merge through the
OpenPMS API (`mergePatients`, SP-STMT) moves the row; a documented bug fix. Recalls are not moved, as in Open Dental (they would duplicate):
they stay on the merged chart and the kept chart's recalls are synced again.

## Gallery G-OS-EMAIL approved (2026-12-12)

The owner approved G-OS-EMAIL (the e-mail area through the OpenPMS API: Edit Email Address, Email Addresses, Register Certificate,
Setup > CRM with the unsubscribe page, and the new Patients Not E-mailed window; [OS-EMAIL](../port-notes/OS-EMAIL.md)): "Approve email".
The approved pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Recurring Charges: bold rows and cards in doubt (2026-12-12)

The OS-BILLING build had reused bold for a card in doubt. The owner was first asked as if Open Dental showed bold rows for an amount that
differs from the family's balance, and answered "Keep both (Recommended)". The facts were wrong: Open Dental's window ticks Hide Bold and
hides the box when it opens, so that bold never shows. Asked again with the facts corrected, the owner: "As Open Dental: no bold
(Recommended)". Hide Bold stays ticked and hidden; the bold code is kept and never shows (the OpenPMS API returns its input,
`CanChargeWhenNoBal`). A card in doubt is not bold: it is marked by its own row colour, the Note column and the counts line.

## Gallery G-OS-DATA approved (2026-12-12)

The owner approved G-OS-DATA (claim snapshots and the HIE export run by the OpenPMS API: Preferences' Claim Snapshot group, HIE Setup's
line and folder check, the two jobs in Workflow Setup; [OS-DATA](../port-notes/OS-DATA.md)): "Approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-OS-BILLING approved (2026-12-12)

The owner approved G-OS-BILLING (repeating, recurring and dynamic payment plan charges and the Family Balancer run by the OpenPMS API:
Recurring Charges with its in-doubt row colour and no bold, as Open Dental, Repeating Charges, the Family Balancer and the Account
module's preference pages; [OS-BILLING](../port-notes/OS-BILLING.md)): "Approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-OS-VENDOR approved (2026-12-12)

The owner approved G-OS-VENDOR (Podium, CareCredit, PaySimple ACH and Transworld through the OpenPMS API: their setup windows with the
credentials kept by the API, and HL7 Defs naming Open PMS; [OS-VENDOR](../port-notes/OS-VENDOR.md)): "Approve". The approved pictures are
in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-SP-STMT approved (2026-12-12)

The owner approved G-SP-STMT (statements, aging and Merge Patients through the OpenPMS API: Billing List, Electronic Billing setup and
Preferences > Account - General; [SP-STMT](../port-notes/SP-STMT.md)): "Approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Build speed: WFO2001 off, a fixed build stamp in Debug (2026-12-12)

Measured on a new worktree of `main` (`fb8dd410c`, 16 logical processors, Debug x64, analyzers on): a cold build of `OpenDental.Local.slnf`
took 292 s, a build with no change 26 s, and a one-line change in OpenPmsDentalBusiness or in a window about 240 s. Two causes: compiling
the program took 165 s, 244 of its 290 analyzer-seconds in Windows Forms' WFO2001 (a Task passed to `InvokeAsync` without a
CancellationToken), which reported nothing in the whole build; and `ForkWriteBuildStamp` wrote a new `ForkBuildUtc` whenever an input of
the program changed, so a change to OpenPmsDentalBusiness (through ImagingCapture's output) compiled the program and about 30 test projects
again. With the stamp held fixed, the business change took 63 s. The owner: "Fixed stamp in Debug (Recommended), Turn off WFO2001
(Recommended)". WFO2001 is off in `.editorconfig`; a Debug build writes the stamp only when its file is missing and keeps it after that,
while a Release build (the release and nightly builds) still writes a new one whenever an input changed. After the change: cold 127 s,
no change 27 s, the business change 61 s, the window change 63 s, the program alone after a window change 28 s (was 172 s); the table is in
[building.md](../develop/building.md#fast-inner-loop). A shared build cache (MSBuildCache) was not chosen for now: it would save only a new
worktree's first build.

## FORK-ROWS (2026-12-12)

The roadmap item of 2026-11-29 ("All as recommended", [crm.md](../specs/crm.md) 12.15, answer 9): the program's own other rows in Open
Dental's tables. The owner: "Do the program's own permission numbers and release rows still in Open Dental's tables". Design:
[fork-rows.md](../specs/fork-rows.md) (package FORK-ROWS, decided 2026-12-12): the grants of the program's permissions (every `PermType` from
10000, not only 10150 and 10200 to 10203) move from `grouppermission` to the fork table `forkgrouppermission`, and the release channel's
`documentmisc` rows (types 100 to 103) to `forkreleasepart`; the migration bookkeeping rows stay in `preference`, as decided on
2026-11-29. The questions asked, each with its recommendation (section 10 of the design):

1. How long the release rows are also written where older releases look for their update. Recommended: one release (FORK-ROWS-2 then
   deletes them; a computer off for that whole release is updated with the setup).
2. The other fork-only numbers in Open Dental's columns (audit entries, alerts and their categories and subscriptions, a view preference,
   the OpenPMS API as a clearinghouse). Recommended: leave them, stated in the migrations README.
3. The OpenPMS API's shape for the program's grants. Recommended: a resource of their own, `/forkgrouppermissions`, with
   `/grouppermissions` keeping Open Dental's numbers.

**The owner's answers (2026-12-12):**

1. Release rows in `documentmisc`: "One release (Recommended)". FORK-ROWS-1 publishes the release to both `forkreleasepart` and
   `documentmisc`; FORK-ROWS-2, the next release, stops writing `documentmisc` and deletes its rows of types 100 to 103. A computer off
   for that whole release is updated with the setup.
2. Other fork-only numbers in Open Dental's columns: "Leave them, state the rule (Recommended)". The program's values in Open Dental's
   columns (`securitylog.PermType`, the alert types in `alertitem`, `alertcategorylink` and `alertsub`, `userodpref.FkeyType` 114,
   `CommBridge` 111) stay as values; only rows of the program's own move. The rule is stated in the migrations README.
3. The API's shape: the owner asked "Elaborate this. Give me context", then "What are pro and cons", and was given a table of them (one
   call or two for a Security window; the client picking where to write; one event stream or two; generated or hand-written; paging
   across two tables; keys that change form if the storage changes again). The owner chose "One resource, table in the key", against
   the lead's recommendation of two resources (a generated `/forkgrouppermissions` beside `/grouppermissions`, because the two tables
   number their rows independently and two generated resources need no hand-written code). Decided: one `/grouppermissions` over both
   tables, keyed by the string `GroupPermKey` (`grouppermission-345`, `forkgrouppermission-12`), written by hand in the specification;
   design section 3.2.

## UPDATE-CHECK (2026-12-12)

The owner reported: "In program update still doesn't work, why?", and said how it should work: "It should check the db for the version.
Update if newer version exist". The owner then asked "Why starts it as an administrator?" and "Investigate the update server's first
start after an install. Is this needed?". Design: [update-check.md](../specs/update-check.md) (package UPDATE-CHECK).

- **Why it did not work** (measured, design section 2): since the .NET 10 releases (0.1 to 0.3.1) the program starts the update copier
  with its destination folder ending in a backslash before the closing quote; the copier gets a broken command line, copies nothing and
  closes. Publishing and the decision to update work.
- **The first start on the update server needs no Windows administrator** (measured from a read-only program folder as a standard user:
  backups, fork steps and publish all succeed); the documents no longer say to start it as one.
- **Help > Update** becomes the database's version check, as the owner described it: this computer's version and build time, the
  published one, and Update (the startup pull's own code), Publish This Build (Recopy's rules) or "up to date". Open Dental's download
  controls (Check for Updates, Download, Website Path, Update Code, and the Install and Download msi buttons of the build, stable, beta
  and alpha groups) did nothing in this program ("not available in this build"); the redesign consolidates them away as part of this
  answer. "Nothing is cut" protects features, and these are the dead controls of the download feature removed with Open Dental's servers.

The questions asked, each with its recommendation (design section 11):

1. At startup, update without asking. Recommended: yes, a progress window only.
2. While the program is in use: an alert in Alerts (n) checked every 30 minutes (a setting), and the update when the computer becomes
   active again after being idle. Recommended.
3. Updating without an administrator: (a) an updater service (recommended, its own package), (b) a scheduled task, (c) Users may modify
   the program folder, (d) keep UAC.
4. With (a): the copier registers the service during one update (recommended), or the setup runs once on each workstation.
5. Logs: `%LOCALAPPDATA%\OpenPMS-Dental\Logger` per user (recommended), or one folder under `%ProgramData%` opened to every user.

**The owner's answers (2026-12-12):**

- Questions 1 and 2: **"Auto + alert (Recommended)"**. At startup and when the computer becomes active again the program updates without
  asking, with a progress window only. While someone is working it never updates; a check every `UpdateCheckMinutes` (a program setting,
  default 30, 0 = off, edited in Update Setup) puts "A new version is available" in Alerts. Built in UPDATE-CHECK.
- Questions 3 and 4: **"Updater service (Recommended)"**: option (a), a LocalSystem service, installed by one update with one administrator
  prompt per computer, ever: the copier registers the service during that update. The service applies only the exact hash-checked build
  published in the database, into its own folder, then starts the program again as the user; no paths or passwords pass to it. Its pipe
  accepts only "update" and "status"; it writes only the manifest's files inside its own folder; it never runs a downloaded program as
  SYSTEM. Built as package UPDATE-SVC after UPDATE-CHECK.
- Question 5: **"One shared folder"**: logs go to `C:\ProgramData\OpenPMS-Dental\Logger`, one folder per computer, writable by every user.
  The lead had recommended `%LOCALAPPDATA%` per user, for privacy (one user cannot read or change another's logs) and because it needs no
  ACL. The folder's ACL (Users may create and modify files) is set by the setup on new installs, and on installed computers by the elevated
  step that registers the updater service; until then the program falls back to `%LOCALAPPDATA%\OpenPMS-Dental\Logger` when it cannot
  write there. The My Documents switch and `LoggerDirOverride` still win, ParseLogs follows, and the web branch is unchanged.

## CH-RETRY: a same-channel retry when the payer may have the claim, and gallery G-CH-RETRY approved (2026-12-12)

Asked whether Retry on the same channel stays allowed when the OpenPMS API says the payer may already have the failed claim
(`MayBeWithPayer` true), the owner answered "Allow after warning (Recommended)": the question warns first, with No as the default answer,
and staff who have checked the payer's site may still retry; Retry by Mail or by Fax gets the same warning. The specification's
`retryClearinghouseDelivery` wording (a client offers a same-channel retry only when `MayBeWithPayer` is false) is changed to say a client
warns. The owner approved G-CH-RETRY (Claims to Send's Failed view with Retry, Retry by Mail and Retry by Fax, and the two retry
questions; [CH-RETRY](../port-notes/CH-RETRY.md)): "Approve". The approved pictures are in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Statements: products matched by number and kind (2026-12-12)

Given in the OpenPMS API service's session and recorded there (its statements-area design, section 16): the program's
`StatementProds.CreateManyForStatement` removed earlier rows by `FKey` alone, so a procedure and an adjustment with the same number on one
statement removed each other's product. The owner chose "Keep API; bug fix": the API matches the number and the kind. The program needs
no change: since [SP-STMT](../port-notes/SP-STMT.md) it no longer writes statement products.

## PERF-FIX (2026-12-12)

The owner said: "program can be very sluggish. Find opportunities to improve performance". After the
[performance study](../reports/2026-12-12-performance-study.md), asked which of its four proposals to build, the owner chose "Faster startup
(Recommended), Fewer queries (Recommended), API calls don't freeze (Recommended)". The fourth, Claims to Send's report retrieval moved to a
job of the OpenPMS API, was not chosen. Design: [performance-fixes.md](../specs/performance-fixes.md) (package PERF-FIX); it asks no
question.

## The next release waits for the OS-BILLING service (2026-12-13)

The OpenPMS API's service had built only part of OS-BILLING (repeating charges posting procedures only; payment plan charges, the
Family Balancer, ERA posting and recurring card charges not yet). The program has no fallback for an area moved to the API (rule of
2026-12-05), so a release before the service is complete would stop repeating charges, dynamic payment plan charges, the Family Balancer,
recurring card charges and EdgeExpress pay-page reconciling at a practice; ERA posting falls back (the program imports the 835s as
before). Asked whether to hold the release until billing is built or to release with the billing windows on the old code, the owner
answered "Hold until billing built (Recommended)": no release until the service has built and tested every OS-BILLING feature; the
program and the API then deploy together as planned ([OS-BILLING](../port-notes/OS-BILLING.md)). The hold ended with
[Release 0.4](#release-04-2026-12-13).

## UPDATE-SVC signature, Update Setup, and galleries G-UPDATE-CHECK and G-PERF-FIX (2026-12-13)

- **The updater service needs a signature.** Any program user can write the release rows, so a service that installs whatever is
  published would let any user run code as SYSTEM on every computer ([update-service.md](../specs/update-service.md)). The owner chose
  "Project code signature (Recommended)": the service installs only builds carrying the project's code signature, and it is built once
  releases are signed; until then updates keep the copier and the administrator prompt. **Superseded the same day** by "Office key +
  attestations (Recommended)": [UPDATE-SVC: office release key and attestations](#update-svc-office-release-key-and-attestations-2026-12-13).
- **Update Setup is consolidated.** Its Open Dental update settings that nothing reads (server address, website path, web proxy, msi
  buttons, simultaneously update other databases) and the empty band they leave go; Notification Time, Recopy, the check interval and the
  update server name stay. The owner: "Consolidate (Recommended)".
- **Galleries approved:** G-UPDATE-CHECK ([UPDATE-CHECK](../port-notes/UPDATE-CHECK.md)) and G-PERF-FIX
  ([PERF-FIX](../port-notes/PERF-FIX.md)): "Approve" for each. The approved pictures are in
  [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Gallery G-UPDATE-SETUP approved (2026-12-13)

The owner approved G-UPDATE-SETUP (Update Setup consolidated; [UPDATE-SETUP](../port-notes/UPDATE-SETUP.md)): "Approve". The approved
pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## UPDATE-SVC: office release key and attestations (2026-12-13)

Design: [update-service.md](../specs/update-service.md), revised to these answers. **This replaces the answer "Project code signature"** of
the entry "UPDATE-SVC signature, Update Setup, and galleries G-UPDATE-CHECK and G-PERF-FIX".

- **How releases are signed.** The owner asked "The administrator prompt stays until releases are signed: let's talk about options here. We
  are currently using gh to build, how can it use an office key?". Shown the options, the owner chose **"Office key + attestations
  (Recommended)"**: GitHub builds unchanged, with no secrets, and adds a build attestation; the administrator verifies the setup with
  `gh attestation verify`; Publish signs the release manifest with the office's key (non-exportable, on the update server); the service
  installs only office-signed releases; one admin prompt per release on one computer. It works now; SignPath can be added later.
- **Where a release may be published and signed.** The owner answered **"One computer publishes+signs (Recommended)"**: the key holder is
  the update server named in Update Setup (`WebServiceServerName`, edited in Preferences: below); it installs each new version, and Publish signs in the same step.
  Another computer may still publish unsigned, as today's rules allow; workstations then use the copier and UAC. No "Sign Published
  Release" step. Update Setup shows the key's fingerprint beside the update server's name. The other options shown and not chosen: "Publish
  anywhere, sign separately" (sign only if the published release matches an attested file list from GitHub's build) and "Both".
- **How many signing keys.** The owner answered **"Exactly one key"**, against the lead's recommendation of a short list of up to three
  keys (the reason given: losing the one key computer means a step at every workstation). The service trusts exactly one office public
  key; replacing the key (a new update server, or the old one lost) needs one administrator step per workstation to trust the new key,
  designed to be as small as possible (design, section 4.5: one UAC prompt and one Yes, at the next update or ahead of it from Help > Update).
- **The update server's name.** Asked whether to move "Update Server" (`WebServiceServerName`, Setup > Preferences > Main Window -
  General > Miscellaneous) into Update Setup beside the release key, the owner answered **"Leave it in Preferences"**, against the
  recommendation to move it. The name stays edited only in Preferences (it also names the computer that runs the automatic ITRANS update);
  Update Setup shows it read-only, with a pointer to where it is set, beside the key's fingerprint.
- **SignPath later.** Asked "We won't need this if we use SignPath right?", the owner was told that a SignPath project signature plus a
  signed catalog of every file would replace the office key, and was offered three choices: wait for SignPath, office key now and SignPath
  later, or design for SignPath now. The owner answered **"Office key now, SignPath later"**. The service's trust (the signature check, the
  trusted-key store and their refusal codes) is behind one interface, so the project signature later changes only that; the rule that the
  service installs only a known newer build stays whatever the trust (design, sections 6.8 and 12).
- **No taskbar icon.** Asked "Now there's an update service. Does it make sense to have a task bar icon?", the owner was told that the
  service has no window and acts only when the program asks; that an icon would be a third program running all day on every computer; that
  the program already shows the update state (the Alerts row, Help > Update, the restart and fallback messages); and that an icon would only
  make sense for updates while the program is closed. The owner answered **"Ok leave it out"**. No tray or notification-area icon and no
  per-user status process; all update status stays inside the program (design, section 13).

## Code signing through SignPath Foundation: design now, apply after reputation (2026-12-13)

Design: [code-signing.md](../specs/code-signing.md). It answers the follow-up "Code signing (needs the owner)" of the first clinic run
(above) and picks up the entry [UPDATE-SVC: office release key and attestations](#update-svc-office-release-key-and-attestations-2026-12-13),
whose answer "Office key now, SignPath later" leaves the project's signature for later.

- **The SignPath route, in parallel.** The owner asked "Lets do the sign path route in parallel. What do I need to sign up for?". Shown
  SignPath Foundation's conditions, the owner answered **"Yes"** to "Shall I start that track (the design, the site's code-signing-policy
  and privacy pages, and draft answers for your SignPath application)?".
- **Not yet.** The owner then said **"Don't apply yet. We need to build some reputation"**. So the policy pages say only what is true
  today (releases are unsigned; a download is checked with `SHA256SUMS.txt` and, once releases carry one, a GitHub build attestation; the
  privacy statement), and claim no application: SignPath's wording and the team roles are added only when the owner applies (design,
  section 7.3). The design lists the reputation steps with a check for each (section 4), nothing artificial; the owner decides when to
  apply. The draft application answers are kept outside the repository for the owner.
- **Prep now.** Asked "Code-signing prep that also builds reputation: which should I do now (each is a small track)?", the owner chose
  **"SECURITY.md (Recommended), Build Direct from source (Recommended), Product metadata (Recommended)"** (Q9, Q5, Q7): the security policy
  ([SECURITY.md](../../SECURITY.md); the owner turns on GitHub's private vulnerability reporting), the Direct Project's DLLs built from their
  source, and the product name and version on every file the project builds (CODESIGN-0).
- **The fork's review (Q1).** Asked how to meet SignPath's fork condition "code reviews for all changes of the upstream code base", when
  changes go straight to `main` with an AI review only, the owner chose **"State it, approver reviews (Recommended)"**: before approving each
  signing, the owner reviews the release's build-file changes and its package list; the application describes the AI-assisted workflow
  plainly; SignPath decides.
- **Open:** the design's questions Q2 to Q4, Q6, Q8, Q10 and Q11 (section 9), settled when the owner applies.

## PAYPLAN-PROJ: a dynamic plan's missed periods and nth-weekday plans (2026-12-13)

Building the payment plan charges, the OpenPMS API's service asked the owner two questions about dynamic payment plans (recorded in the
specification, `77a8e5c`, its `decisions.md`). The owner decided:

- **Missed periods** are charged at the next run, each on its own date, never more than the plan's total.
- **A plan whose first payment is the nth weekday of its month** is charged on every period, on the nth-weekday dates of its schedule:
  **"Charge them; bug fix"** (the program's period count walked first weekdays and never charged such a plan after its first period).

With package PAYPLAN-PROJ the dynamic payment plan window shows the API's schedule, so it follows the same rules
([payplan-projection.md](../specs/payplan-projection.md)).

## CARD-DESK: four card-code bugs fixed (2026-12-13)

Building the billing runs, the OpenPMS API's service found four bugs in the card code the program and the service share (B1 to B4 in
[card-desk-fixes.md](../specs/card-desk-fixes.md), section 2). Asked about each in the service session on 2026-12-13, the owner answered
**"fix"** for all four:

- **B1:** no response code is treated as in doubt, not approved.
- **B2:** a PaySimple validation error is reported with the card untouched.
- **B3:** EdgeExpress's decline status, failed card save and approved amount are fixed.
- **B4:** the card's expiry is left unchanged when the answer has none.

The desk (front-desk card payments) stays in the program, so the program's copy gets the same fixes (package CARD-DESK); at the desk, an
answer with no response code is an error staff see, which says to check the card processor's portal before trying again.

## CATCHUP-PROG: the program's periodic work catches up (2026-12-13)

An audit of the program's own periodic work against the common rule "Periodic work catches up after downtime" (2026-12-13) found three
open questions ([catch-up-program.md](../specs/catch-up-program.md)). Asked on 2026-12-13, the owner answered:

1. "A task reminder that came due while the computer was idle never pops up. What should happen when the user returns?"
   **"Pop up once on return (Recommended)"**.
2. "A deferred predetermination (sent 15 minutes after the provider's decision) waits until someone reopens that patient if the program
   closed first. Catch up how?" **"At next sign-in (Recommended)"**.
3. "Remove the empty per-minute job scheduler (VendorJobHost) from the program, so no periodic work can return to practice computers?"
   **"Remove it (Recommended)"**.

Claim report retrieval at a time of day, which ran once per sign-in, follows the rule without a question: it retrieves at the set time
every day and once at sign-in after a missed day.

Asked on 2026-12-13 after the first three answers, the owner answered:

4. "Deferred predeterminations at next sign-in need a new API operation (list waiting decisions across patients) before the program can
   catch them up. When?" **"This release"**. The operation is `listDueWorkflowPredeterminations` (OpenPMS-Dental-API `44db44e`, its descriptions final in `f29ce4c`); the
   program's part is built by PREDET-CATCHUP ([catch-up-program.md](../specs/catch-up-program.md#4-deferred-predeterminations-at-the-next-sign-in)).

## Galleries G-UPDATE-SVC and G-PAYPLAN-PROJ approved (2026-12-13)

The owner approved G-UPDATE-SVC (the updater service and the office's release key; [UPDATE-SVC](../port-notes/UPDATE-SVC.md)) and
G-PAYPLAN-PROJ (the dynamic payment plan window's schedule from the OpenPMS API; [PAYPLAN-PROJ](../port-notes/PAYPLAN-PROJ.md)): "Approve"
for each. The changed pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Release 0.4 (2026-12-13)

The owner said: "We want a release today". Asked what goes in, the owner answered "Everything"; for the ERA paths, "Everything, maybe
late". Release 0.4 holds everything built since 0.3.1: the Scheduled Processes packages and Open Dental's service jobs in the OpenPMS API
(SP-INS, SP-RECALL, SP-STMT, OS-ALERTS, OS-DATA, OS-VENDOR, OS-EMAIL, OS-BILLING), the clearinghouse follow-ups and the consistency fixes,
the patient services' settings, scheduling releases and predeterminations, staff feedback FB-3, FORK-ROWS-1, UPDATE-CHECK, UPDATE-SVC,
CATCHUP-PROG, PAYPLAN-PROJ, CARD-DESK and PERF-FIX. Eight fork migration steps (level 2026121351); the program and the OpenPMS API
(specification `f29ce4c`, service `01a1ca2`, which is `1d5fb5e` with one of its tests fixed, its database steps pinned to the release commit) deploy together, as the entry "SP + all OS packages" of 2026-12-12 planned; this ends the hold
of [The next release waits for the OS-BILLING service](#the-next-release-waits-for-the-os-billing-service-2026-12-13). Released from the
tag `v0.4` built on GitHub Actions, unsigned, the first release with a GitHub build attestation
([v0.4.md](../release-notes/v0.4.md)).

Asked whether API-RECONNECT (below) goes into 0.4 or a 0.4.1 after it, the owner chose **"In 0.4, deploy ~18:30 (Recommended)"**. The
first release build of the tag (on `182218c81`) stopped in Inno Setup's compiler: three comments in the setup script's code named
`{app}` and `{commonappdata}`, whose `}` ended the comment (fixed in `31b4a670e`). Nothing had been built or published from the tag, so,
asked whether to move it or release 0.4.1, the owner chose **"Move v0.4 to the fix (Recommended)"**: `v0.4` is on `31b4a670e`, and
the GitHub release was published from its build.

## API-RECONNECT: the API connection comes back without a restart (2026-12-13)

The owner, 2026-12-13: **"crm needs program restart for api connection. Can you reconnect automatically?"** A staff session of the OpenPMS
API lasts at most 12 hours and ends sooner after the practice's log-off-after-inactivity; the program treated every end as final for the
sign-in, so the CRM and every routed area waited for a log off or a restart. Now a session that timed out is opened again for the same
signed-in user at the user's next activity, and the CRM, the event stream and the routed areas carry on; a session the API ended early
(revoked, signed out elsewhere, the user locked) stays ended, so a revocation is never undone. The program concludes a time-out only when
it is certain, from the session's `ExpiresAt` and `IdleTimeout` and its last request of any kind (cautious: the API does not count
requests marked `Openpms-Background`, so some idle ends read as early). This replaces the rule of [openpms-api-mode.md](../specs/openpms-api-mode.md) 3.5 that the program never
opens another session for the same sign-in ([3.13](../specs/openpms-api-mode.md#313-api-reconnect-a-session-that-timed-out-reopens-on-the-users-activity);
[port note API-RECONNECT](../port-notes/API-RECONNECT.md)).

## API-SESSION-END: the API says how a session ended (2026-12-14)

The owner, 2026-12-14: **"do all of the post deploy tasks now"**, for the follow-up API-RECONNECT left (above); the specification's side is
OpenPMS-Dental-API `b258ec8` (its decision of the same day) and the service's `65dfd01`. Then, for this program's side: **"the program's side
of the session follow-up: do it"**. A refused refresh now says how the session ended: after `Idle` or `Expired` the program opens a new
session at the user's next activity, as before but on the API's word; after a sign-out, a revocation, a copied refresh token or a revoked
client it stays ended. An API service that does not say yet leaves the program's own cautious decision. A refresh the event stream's
background reconnect needs is marked `Openpms-Background`, so it no longer keeps an unattended computer's session open; the program's
polls stay unmarked, since they run only while the user is active
([3.14](../specs/openpms-api-mode.md#314-api-session-end-the-api-says-how-a-session-ended);
[port note API-SESSION-END](../port-notes/API-SESSION-END.md)).

## CLAIM-ENCLOSURES: the Enclosures box from the claim's attachments (2026-12-16)

The owner, 2026-12-16, passed on by the clearinghouse session, about the claim's Radiographs count and the ADA form's Enclosures box (box
39): **"Fix this from the openpms. It can infer y/n based on whether there's attachment or not"**. The printed claim now prints Y when the
claim has anything attached: as before a count or box in Edit Claim's Attachments group, and now also an image in its attached images list
or an attachment ID; N when it has nothing. The counts stay what staff type and the electronic claim is unchanged. The two questions left
open were answered the same day (below) ([claim-enclosures.md](../specs/claim-enclosures.md);
[port note CLAIM-ENCLOSURES](../port-notes/CLAIM-ENCLOSURES.md)).

## CLAIM-ENCLOSURES-2: radiographs from the attached images, and a By Mail warning (2026-12-16)

The owner, 2026-12-16, passed on by the clearinghouse session, chose from the options it gave: **"Yes, API connection only"**: for the
OpenPMS API connection only, the electronic claim says radiographs (`PWK01` `RB`) from the attached images' type, recorded when each image
is attached; Radiographs stays what staff type and other connections' 837 is unchanged. And **"Yes, warn at send"**: Send Claims warns,
naming the claim, when its attachments are set to By Mail to a payer that takes attachments electronically, so staff mark them
Electronically before it goes. The image's type is kept in the fork table `claimattachkind` (step 2026121601); the payer's electronic
channel is read from the API's payer list; Send asks before sending such claims
([claim-enclosures.md](../specs/claim-enclosures.md#radiographs-from-the-attached-images-claim-enclosures-2);
[port note CLAIM-ENCLOSURES-2](../port-notes/CLAIM-ENCLOSURES-2.md)).

## SIGNAL-PURGE: the weekly signal purge runs in the OpenPMS API (2026-12-16)

The owner, 2026-12-16, after asking what the roadmap item was: **"Moving the weekly signal purge to the OpenPMS API do this now.
coordinate with claeringhouse session for API changes"**. The purge of old signals and acknowledged messages that the program ran at the
first start-up of each week (`Signalods.ClearOldSignals`) is the API's workflow job `SignalPurge`, by the same rules; the program no
longer runs it, and the release ships with the API service that does. The API's part was written from here (specification
OpenPMS-Dental-API `5aa80ae`, service design OpenPMS-Dental-API-Service `0891e04`) and handed to the clearinghouse session to build.
Assumed, as routine: the two days and the week stay fixed values, not settings, since no practice changes them
([signal-purge-api.md](../specs/signal-purge-api.md); [port note SIGNAL-PURGE](../port-notes/SIGNAL-PURGE.md)).

## CLAIMS-MOVE: the program's other claim connections stay, behind the setting Legacy Open Dental claims (2026-12-16)

The claims area moves to the OpenPMS API whole (the API's design, OpenPMS-Dental-API-Service `docs/claims-move.md`; specification
OpenPMS-Dental-API `6631242`). Asked what happens to the program's other claim connections (the clearinghouses other than the OpenPMS API,
and Canada's), the owner answered on 2026-12-16, as relayed by the clearinghouse session: **"Can we keep these in the program, call it
legacy Open Dental? Have a setting to switch it on or off."**
That meets the rule of 2026-12-05 that an area moved to the API switches with its release, with no setting or switch. The lead asked the
owner directly the same day whether to record this and change that rule for the claims area only; the owner answered **"Yes, claims only
(Recommended)"**.

What it means: the program keeps its own claims code, unchanged, behind one setting, **Legacy Open Dental claims** (`ClaimsLegacyProgram`,
in the program's settings table `forksetting`, off by default; fork step 2026121651 writes the row, off, since the API reads a missing row
as the program's). Off, the OpenPMS API owns the claims area once it serves it, and every writer of the area calls the API; on, the program
owns it exactly as before, with its own connections. Changing it is refused while anything of the area is under way in the API. Every other
area still switches with its release, with no setting (CLAUDE.md, the rule's line changed in the same commit). Off is the setting
for new databases ([claims-move-program.md](../specs/claims-move-program.md)).

**Narrowed on 2026-12-22** to sending alone: [Legacy Open Dental claims is for sending only](#legacy-open-dental-claims-is-for-sending-only-2026-12-22).

## CH-AUTO: the work list, the attachment prompt, its images and payers (2026-12-16)

The owner answered the four questions of the program's clearinghouse automation design on 2026-12-16 (relayed by the clearinghouse
session, as chosen on the question cards): the work list, **"Grow Alerts (Recommended)"**: the Alerts window is the one work list, the
API's new alerts each with one action and the provider or user it waits for; the attachment prompt, **"Provider only"**: asked at
completion only when the user completing a procedure is its treating provider (each procedure's provider), anyone else's completion going
straight to the work list for that provider; the suggested images, **"Newest, last 12 months (Recommended)"**: the newest of each kind
for the procedure's teeth from the last 12 months; the payers, **"Both (Recommended)"**: the primary's and the secondary's rules, asked
once at completion. Decided with the clearinghouse session the same day, as routine: the report computer's settings stay in
Clearinghouses with a line saying they are for the other clearinghouses (hidden only when the legacy claims setting is off), and the
automatic retry's Sent marking (part E) is not built, since the claims move ships in the same release
([clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md); [port note CH-AUTO-1](../port-notes/CH-AUTO-1.md)).
The owner approved gallery G-CH-AUTO (Edit Clearinghouse for the OpenPMS API connection and Clearinghouses' line, at 100% and 150%) the
same day: "approve". The approved pictures are in [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## THEMED-MSGBOX: every message box takes the program's theme (2026-12-16)

Reviewing gallery G-CH-AUTO-5, the owner wrote, 2026-12-16: **"Retry window not consistent with the theme."** Retry's question was
Windows' own message box, as every message box in the program was by the UI refresh plan's decision ("Message boxes stay the Windows
message box", [ui-refresh-plan.md](../specs/ui-refresh-plan.md) section 1). Asked whether to theme only the Retry question, the claims
windows' questions, or every message box behind the program's shared entry point, the owner chose **"Every message box (Recommended)"**:
one themed window (the theme's fonts, colours and icons; Yes/No/OK/Cancel; a default button) behind the program's `MessageBox` and
`MsgBox`, so every question and notice matches the program, Retry's included. This supersedes the plan's decision; the design is
THEMED-MSGBOX ([themed-message-box.md](../specs/themed-message-box.md)).

The design's three questions (section 9), answered the same day, each "(Recommended)":

- **Button language: "English (Recommended)".** Yes, No, OK, Cancel, like every other button in Open PMS, whatever Windows' language.
- **Zoom: "Monitor scaling only (Recommended)".** The box follows the monitor's dpi, as Windows' box and the plain windows do; not the
  program's zoom setting.
- **Modality: "Every window waits (Recommended)".** Like the program's own dialogs: nothing else in Open PMS can be clicked until the box
  is answered.

## The claims move's differences accepted, G-CH-AUTO-5 approved, release held (2026-12-17)

Asked on cards, the owner answered three questions.

- **The claims move's differences:** "Accept all (Recommended)". That accepts every difference the program side records for the claims
  move (D1 to D33 of the set sent to the specification session, D23 since closed; the design's section 8 and the CLAIMS-MOVE port notes),
  the API's own deviations in its design's section 8, and the bug fix that gives a by-total payment's unearned payment the claim's clinic
  instead of the claim's number, on both paths (S24, [CLAIMS-MOVE-13](../port-notes/CLAIMS-MOVE-13.md)). The step-by-step review the
  common rule asks for before a move is released is done ([claims-move-program.md](../specs/claims-move-program.md), section 8).
- **G-CH-AUTO-5** (the kind of failure and whether a claim goes again by itself, in Claims to Send, and its Retry questions):
  "Approve as it is", without a redraw. Its pictures were drawn at 639002cb7, before the themed message box, and are rows of
  [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv) ([CH-AUTO-5](../port-notes/CH-AUTO-5.md)).
- **Release 0.5 for the claims move's deploy:** not tonight. The owner: "There are a few other changes (FB4, maybe?) being worked on. I
  want to combine them." The claims move waits on main for the release that combines them; the API deploy goes out with it. The hold
  ended with [Release 0.5](#release-05-2026-12-18).

## Release 0.5 (2026-12-18)

Asked "it seems FB4 is done?", the owner was told that FB-4 and its gallery were done, with the imaging changes (IMG-SLOTPIC, IMG-VIEW2)
and report periods (RPT-PERIOD) approved the same day, and asked whether to prepare and tag 0.5 from main. The owner said: "yes, prepare
for release". Release 0.5 holds everything built since 0.4: the claims move (CLAIMS-MOVE-1 to -13, with the differences accepted on
2026-12-17), the clearinghouse's automation (CH-AUTO-1 to -5), CLAIM-ENCLOSURES and -2, the CH-RETRY fix, THEMED-MSGBOX, SIGNAL-PURGE,
the API session's end, the release key made over Remote Desktop, the portal invitation settings, staff feedback FB-4, IMG-SLOTPIC,
IMG-VIEW2 and RPT-PERIOD. Three fork migration steps (level 2026121651); the program and the OpenPMS API (specification `649ba5c`,
service `a913fb9`, its database steps pinned to the release commit `9a8a385d7`) deploy the same evening ([v0.5.md](../release-notes/v0.5.md)). Tagged `v0.5` on 2026-12-18. Asked on 2026-12-19 whether to build it from the tag and publish it on GitHub as the latest release, the owner said: "Yes do it"; built by `release-build.yml` from the tag, unsigned, with its GitHub build attestation.

## Galleries G-THEMED-MSGBOX, G-CH-AUTO-2, G-CLAIMS-MOVE and G-CH-AUTO-3 approved (2026-12-17)

The owner approved four galleries at once: "Approve all 4".

- **G-THEMED-MSGBOX:** every message box in the program's theme (title band, Fluent icon, body font, Accent default button), at 100% and
  150%, and over a progress window ([THEMED-MSGBOX](../port-notes/THEMED-MSGBOX.md)).
- **G-CH-AUTO-2:** Alerts as the clearinghouse work list ([CH-AUTO-2](../port-notes/CH-AUTO-2.md)).
- **G-CLAIMS-MOVE:** the setting Legacy Open Dental claims, in the Clearinghouses window's Claims group
  ([CLAIMS-MOVE-1](../port-notes/CLAIMS-MOVE-1.md)).
- **G-CH-AUTO-3:** the attachment prompt when a procedure is completed, for the assistant and the provider
  ([CH-AUTO-3](../port-notes/CH-AUTO-3.md)).

Their pictures are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## Common rule: ask the owner about what is theirs to decide (2026-12-13)

A prompt audit of the CLAUDE.md files found that the common rule "Ask the owner rather than assume" covered every
assumption, so a session could stop to ask about routine, reversible steps. Asked on cards, the owner, 2026-12-13, chose
**"Narrow it (Recommended)"** and the rollout **"Source + OpenPMS-Dental (Recommended)"**. The common rules now say: ask
the owner about what is theirs to decide (a product or design choice the documents leave open, a release, anything that
publishes, deletes or reaches production); for routine, reversible steps, make the reasonable choice and say what you
assumed. This repository's more specific rules still stand (release builds, Open Dental's menus and windows, gallery
approvals, database grants and credentials). Changed in the organization's common rules (Architecture 11f6057)
and in this repository's [CLAUDE.md](../../CLAUDE.md); the other repositories take it at their next sync.

## The OpenPMS API clearinghouse is set up by the update (2026-12-14)

The owner set up the OpenPMS API clearinghouse by hand after the 0.4 deploy (finding the window, finding OpenPMS API at the end of the Comm
Bridge list, typing the receiver values) and asked, 2026-12-14: **"is the clearinghouse data missing openpms api also a miss? how can we
fix it?"** Asked whether the update should only add the clearinghouse and remind the office to make it the default, the owner answered:
**"just set it as defualt. no need to remind"**. So the update makes OpenPMS API the dental and eligibility clearinghouse: fork step
2026121401 adds "OpenPMS API" where no clearinghouse of the connection exists and makes the practice's row of it the dental and
eligibility default (the medical default and each clinic's own defaults stay); Edit Clearinghouse lists OpenPMS API first and, when it is
chosen, sets the receiver, ISA15, a 5010 format and the practice as the sender over the values there
([clearinghouse-openpms-api.md](../specs/clearinghouse-openpms-api.md) section 6).

## Resizable columns: the CRM, then every list (GRID-RESIZE, 2026-12-20)

The owner: "in crm, the columns are not resizable. double click should auto-resize the column. Follow standard UI for tables". Built as
GRID-RESIZE ([grid-column-resize.md](../specs/grid-column-resize.md), [port note GRID-RESIZE](../port-notes/GRID-RESIZE.md), 06d0d762f):
drag a column's edge, double-click it to fit, in every list of the CRM. After the link to its gallery, on a card: G-GRID-RESIZE "Approve
(Recommended)"; its 4 after pictures are rows of approved.tsv. Asked whether every other list (WPF and WinForms) gets the same: "Every
list" (the card's other choice was the CRM only for now). That is GRID-RESIZE-2, with its own design and gallery.

GRID-RESIZE-2 ([port note GRID-RESIZE-2](../port-notes/GRID-RESIZE-2.md), 81a581973): the same drag and double-click in
every WPF list and in the WinForms grids. After the link to its gallery G-GRID-RESIZE-2, the owner (2026-12-21): "approve"; its 8 after
pictures are rows of approved.tsv.

## Release 0.5.3 (2026-12-21)

Asked what is next, with five changes on `main` since 0.5.2 (CH-SENDNOW, CLAIM-FILES, FB-4i, FB-4j and GRID-RESIZE with GRID-RESIZE-2,
each gallery approved) and the recommendation to release them before SCRIBE-1, the owner: "run the full test pass and release 0.5.3
now". 0.5.3 has no fork migration step and no change in the OpenPMS API: it runs with the API service of 0.5.2
([v0.5.3.md](../release-notes/v0.5.3.md)).

## The scribing screens, the worn microphone and the order (2026-12-21)

The owner: "Work on the program side of the SCRIBE feature. The local GPU voice service is being worked in the "scribe-speech-to-text repo"
session, coordinate with it. Don't build anything yet. tell me about the UX you have designed on the program side". On the structured
part (the perio chart, observations an assistant records on the tooth chart, the doctor's treatment and its code): "How is 1 handled?" Then:
"We should also think about an experience, which the doctor wears a mic and mic has buttons. depending on which button the doctor presses,
it triggers voice perio chart or voice charting or voice treatment". Answered as cards:

- **A mode button:** "Press on, press off (Recommended)".
- **On a press, on screen:** "Open the right place (Recommended)" (for the patient open on that computer; with none, nothing is recorded).
- **Observations:** "Live, recording optional (Recommended)". This supersedes one recording read afterwards.
- **The order after dictation into notes:** "Perio, observations, treatment (Recommended)".
- **Which provider the procedures belong to:** "Each doctor has their assigned mic and bottons".
- **The transcription computer's status through the API:** "Yes (Recommended)".
- **The windows with Dictate first:** Edit Procedure, Group Note and Append Note (not Commlog).
- **The recordings' folder:** "each workstate writes directly to the domain file share for audio files. Meta data on OpenPMS API". The
  folder's path is taken to be one practice setting in the API, with the other dictation settings.
- **How a room is known:** "Connect in each room (Recommended)".
- **A button for notes too:** "We'll likely have the mic and bluetooth buttons be 2 separate devices. The devices can have many buttons".
  Taken as: a Note button is offered, and Setup > Dictation says what each button does.
- **SCRIBE-0's speech layer:** "Remove and move the tool to the new scribe-speech-to-text repo".
- **Staff's recordings of fictional dictations:** "Testing and tuning" (staff are asked first, tuning on a rented cloud GPU included).

The design is [scribing.md](../specs/scribing.md) (section 8; section 14, decisions 19 to 30). Then, asked whether to write the API's
additions into the specification: "yes, write up all designs and start working on the program side" ([scribe-1-dictation.md](../specs/scribe-1-dictation.md),
[scribe-structured-entry.md](../specs/scribe-structured-entry.md); specification `692de98`).

## Dictate in Edit Procedure (2026-12-21)

Asked what **Dictate** should do in Edit Procedure, whose own note has been read-only since notes moved to group notes: "go with the recommendation",
which was to open the visit's group note and start recording into it. The rules are in
[scribe-1-dictation.md](../specs/scribe-1-dictation.md), section 4.

## Voice perio: flags, fewer than three readings, after a miss (2026-12-21)

Asked as cards once the perio speech reader was built ([port note SCRIBE-5](../port-notes/SCRIBE-5.md)):

- **"Bleeding" (and the other flags) said without a place marks:** "Only the last reading" (as today's voice charting; not all three just said).
- **One or two readings alone:** "Yes, as today" (entered; not refused for want of the third). So that a missed number still cannot carry
  readings onto the next tooth, a phrase that would run past the end of a side begun with fewer than three is not entered.
- **After a phrase that was not caught and may have been "skip":** "Confirm skipped teeth once (Recommended)": name the tooth and side, and one
  click or "skipped teeth are right" confirms the skipped teeth. It covers what was missed up to then; a later miss that may have been "skip" asks again.
- **The one case a missed number still crosses to another tooth** (a side read in parts, a number missed, then one reading alone for the next
  tooth; found by the loss tests): "Allow it, highlight the spot (Recommended)", not all three readings required.
- **The pictures of voice charting in the Perio Chart** (G-SCRIBE-5B): "approve". The pictures shown are rows of approved.tsv.

Asked as cards once voice charting was in the Perio Chart ([port note SCRIBE-5b](../port-notes/SCRIBE-5b.md)):

- **The worn Perio button is pressed and the patient has no perio exam for today yet:** "Add today's exam by itself (Recommended)". On the screen, Start
  Voice Charting on an older exam still asks which exam is meant.
- **A short beep when a perio phrase isn't entered,** for someone not watching the screen (the microphone may hear it and miss the next words):
  "No beep".
- **After how long without a reading voice perio pauses itself:** "5 minutes (Recommended)"; a setting of each computer, 1 to 60 minutes or never.

## AUTONOTE-PROCS: the Completed Procedures prompt (2026-12-21)

The request: "I want you to add another feature into "Available Prompts" in the Auto Note setup. I want one Prompt that is linked to the
completed procedures attached to the notes. When I insert that prompt into the Autonote, that prompt will automaticcaly fill in Completed
procedures into the autonote. for example, on the appoitnment it shows tooth number, surface and code abbreviation. Once completed, those
will be put into the note. Each on it's own line." Asked as cards; design: [autonote-completed-procedures.md](../specs/autonote-completed-procedures.md).

- **How the prompt appears:** "Built in (Recommended)": **Completed Procedures** always at the top of Available Prompts, with no setup;
  it asks nothing when filled; a practice prompt already named that keeps its own behaviour (not a new prompt type the practice sets up).
- **When it is filled:** "When complete (Recommended)": when the auto note is composed, with the attached procedures already complete;
  when none is complete yet, the prompt stays in the note and fills itself when they are set complete; a code's default note can carry it
  too (not only when composed).
- **What a default note's group note lists:** asked whether the group note the program makes for default notes should list every
  completed procedure of the visit (as built it listed only those whose codes have a default note), the owner: "All of the visit
  (Recommended)": the visit's completed procedures in no group note are attached to it.

## AUTONOTE-ARRIVE: the visit's group note made on arrival (2026-12-21)

Asked whether the program should make a group note listing the completed procedures at every visit, the owner: "can you make the program
create a group note for the visit right at the time of the appointment, with the autonotes already inserted into the group note?" Asked as
cards ([design](../specs/autonote-on-arrival.md)):

- **When:** "When patient arrives" (not when scheduled or when set complete).
- **Which auto notes:** "By procedure, but only insert once. If the procedure is for 3 fillings, only 1 autonote needs to be insterted, not
  2 times. Also some procedures like Builld-up and crown are together, just need one note". Then: "no, the program should create a group
  note, and then insert relevant autonotes into the group note".
- **How the program knows them:** shown an auto note picked on each procedure code: "I think that's too many procedure codes to go through,
  is there a faster more efficient way?" Shown a **Procedure codes** box on each auto note, codes and ranges: "Yes, build it
  (Recommended)".

## Dictation's windows approved (2026-12-21)

After the link to the gallery G-SCRIBE-1 (Dictate in the notes, the Dictation window in its states, Dictations, Setup > Dictation), asked
"Do you approve the pictures", the owner: "yes". The pictures shown are rows of approved.tsv; the states not shown there are not.

Then seven more on the same page (Edit Procedure's Dictate, the toolbar's Inbox (n), five more states of the Dictation window): "approve".

## Scribing: all milestones; aftercare, prescriptions, recordings, narratives (2026-12-21)

Offered a trial on one computer once dictation into notes was built, the owner: "No. keep building and finish all milestones" (SCRIBE-5, 2, 3, 4, 6, 7 and 8 one
after another). Asked as cards for the last three packages ([design](../specs/scribe-orders-documents-visits.md)):

- **Aftercare in the patient's visit summary:** "Let the AI write it" (not only the practice's own text; a person checks it before it goes out).
- **Prescriptions by voice:** "No voice prescriptions".
- **Who may be recorded:** "Consent asked once, announced every time (Recommended)".
- **Claim narratives:** "Draft only when asked (Recommended)".

The pictures of summaries and filled auto notes (G-SCRIBE-3), after the link to the page: "approve".

## Voice perio's small choices; observations by voice (2026-12-22)

Observations, asked as cards once the reader was built ([port note SCRIBE-2](../port-notes/SCRIBE-2.md)):

- **Which code a spoken kind of work gets, and who may keep the choice** (offered: users with Setup, or anyone who may dictate): "Can you do a mapping?".
  Taken as: one page with every word and its codes, filled in beforehand from the practice's own procedure codes for a person to check and
  save (Setup permission), instead of asking the first time each word is said. The product ships no code list; a practice's reviewed mapping can
  also be applied as a data step.
- **Bridges:** "Yes, by material (Recommended)" (PFM, ceramic, full metal, each with its codes for the crowns and the pontic).
- **An implant or pontic on a tooth not marked missing:** "Offer to mark it missing too (Recommended)" (a tick box; never by itself).

## Scribing: finished without questions (2026-12-22)

The owner: "continue to work w/o needing me". From here on, small choices of the scribing packages are the recommended ones, made by the session that
builds them and listed here; the owner has not been asked, and may change any of them.

- Claim narratives (SCRIBE-7): a narrative longer than the printed claim form's box is a warning, not a refusal, since the electronic claim and the
  attached file carry it whole.
- Visit summaries: the visit's prescriptions are not among the sources.
- Aftercare: where the practice's own text covers some of the visit's procedures, only that text is used, and the window names the procedures it
  does not cover.
- Documents and drafts after their review: the program fills in only its own words in brackets, and nothing goes out with a word in brackets left; no visit summary with an OpenPMS API that does
  not mark general aftercare; every medicine, dose and time in the aftercare is confirmed one by one, also in the practice's own text, and none can be kept for the next visits; "Not found"
  stays on a sentence until it is confirmed or written anew; Show first may send each dictation's text by itself, and says so and asks once; Keep Recording holds 5 minutes at most.
- Treatment by voice (SCRIBE-4): "completed" with no planned procedure is recorded as Existing Current Provider, since the speaker did the work, and stays unbilled, marked
  and unticked; a planned procedure whose code or surfaces differ from what was said is completed only as planned, and only when someone ticks that; the
  fee stays the planned one, as the Chart's Set Complete leaves it.
- Voice perio (SCRIBE-5b), after a review: changing an option of the chart (Ging Marg +, Triplets, the advance order, the direction), marking teeth skipped and loading the same exam
  again are not positions: the tooth and side must be said after them. A value typed, a row or flag said right after it needs its tooth when the chart has gone on to
  another side.
- Observations and treatment (SCRIBE-2, SCRIBE-4), after a review: **Add to Chart** saves only the lines that were ticked when it was pressed and still are, unchanged; a line a person
  unticked never ticks itself again.
- Recorded visits (SCRIBE-8): drafts on and an announcement written are needed besides the consent text; "Did everyone agree?" waits 2 minutes, then
  the recording is deleted (a setting); another patient opened pauses the recording after 1 minute without an answer (a setting); after the Yes, a
  lost microphone or a full disk keeps and sends what was recorded; a "No" from the room is not recorded as the patient's decline; speech in
  the room holds off the automatic log-off; a section with sentences not found in the conversation can be confirmed after a question.
  Its windows: Record Visit stands under Visit Summary in Edit Appointment and on the Chart's Print menu; the review is a window of its own; the red bar is a window above each
  window, which moves a maximised one down by its height while a visit is recorded; Stop on the bar before everyone answered deletes; a locked computer pauses the recording until
  someone presses Resume; what was said cannot be copied from Dictations, only the reviewed note.
- Treatment, next steps, lab cases and medical history on the Chart's Dictation tab (SCRIBE-4b, SCRIBE-6): one **Dictate** with a menu, not a button for each kind; a dictated
  treatment's text goes to the language model as soon as it is transcribed, and the setting that turns drafts on says so; the lines come into the list by themselves only while the tab is on the screen for the
  same patient; a line whose tooth is not the one the words name is marked and not ticked; the words said go to the visit's group note as lines, and the draft's own note only where no
  line has the same words; working lengths go to the visit's note, not to a procedure's; a due date is filled in only when the words make one date ("next Friday" is left to
  staff); the laboratory and the referral source are chosen only when there is exactly one; a prescription that was said is listed without **Open**.
- Treatment, next steps, lab cases and medical history after their review (the lead's choices): a list is of one provider, and another's dictation waits until its lines are added or thrown away (rather than
  lines of two providers beside each other); what was dictated on another day is entered with that day, planned and existing work and the note included, and each such line waits for a tick, with today to
  choose in **More**; a completed line ticks itself only when its own words say plainly that it was done, with its tooth, surfaces and work, and a word the program does not know is not a yes; once it
  was a question which planned procedure was meant, only a person answers it; a dictation of which something is on the chart can be opened again, with every line marked, rather than being refused, so
  that its rest is not lost; what was said and is in no line is listed, and keeps the recording until someone has read it; a line the visit's note does not take comes back into the list; Save in Medical
  asks while a tab with dictated words was not opened; a referral source is chosen only when "Doctor" or the first name was said with the last name.
- Recorded visits after their review (the lead's choices): the note is of the day the recording began, also when it is sent later or the appointment was moved since; what is charted for the
  patient's other appointment of that day is refused, not asked about; a computer locked or asleep, or a window without its red bar, before everyone agreed deletes the recording instead of
  pausing it, so that the announcement is whole on every recording; sleep pauses as a lock does; a second copy of Open PMS on the computer has the bar without buttons and uses no microphone
  (Setup's microphone test included); Record a New Answer can be closed while it saves, and Medical then says what became of it.

## Scribing: the last pictures approved (2026-12-22)

After the link to the one page of everything not shown before (G-SCRIBE-FINAL: the exam and treatment by voice, next steps, lab cases, medical history, the codes of the
words, narratives, letters, visit summaries, recorded consultations, playing a dictation from a passage, two additions to voice perio, and the changed windows before and
after), the owner: "approve gallery". The pictures shown are rows of approved.tsv; the states not shown there are not. The lead's choices listed above were pointed out
with the page; the owner said nothing about them.

## The full API migration (2026-12-22)

After the answer that not everything on the roadmap was built, and what the move to the OpenPMS API still lacked, the owner: "Start the full API migration", together with
the work on the API itself and in parallel as far as possible. Taken as: every area the program still writes to the database itself, with its reads after it; the plan is
[api-migration.md](../specs/api-migration.md). It takes the billing writes along, which the decision of 2026-11-28 kept in the client until the API had a billing engine.
Its order (setup lists, procedures and patients first; the ledger and security last) was agreed between the two sessions, and the
owner may change it. Building only: nothing is deployed or released by it.

## Bugs are fixed as they are found (2026-12-22)

The inventories for the move to the OpenPMS API listed 151 bugs in the program's code, most of them Open Dental's own. Asked whether to fix ten that lose data or money now
and the rest as each area moves, the owner: "fix all bugs as you find them"; then "are these bugs worth fixing if we're moving to API? we want to make sure the APIs don't have
these bugs", and to fixing only the serious ones and those in the windows now: "avoid fixing bugs twice, but they do need to be fixed in the end". So: what loses data or money, and what sits in code that
stays after the move, is fixed in the program now; a minor bug only in saving code that the API replaces is fixed in the API; none is dropped (CLAUDE.md, "Every change"). The API
has a test for each bug that could exist on its side, and an area is not switched on before. The inventories' questions (their section 10) are choices, not bugs, and stay open.

## PATSELECT-SORT: Select Patient sorted by a column header (2026-12-22)

The owner: "In openPMS, when clicking Select Patient, allow to sort partient by clicking at the top columns. Sort by patnum, last anme, first
name, age, status, phone number". Asked as cards ([design](../specs/patient-select-sort.md)):

- **What is sorted** (Select Patient shows 40 patients a page): "All matching (Recommended)": a header click asks the database again in the
  clicked order, and Next and Previous follow it; not only the page on screen.
- **Which columns:** "Only the six named": PatNum, last name, first name, age, status and the phone columns (home, work and wireless, the
  sixth); clicking another header does nothing.

Taken without asking (routine, said in the answer): a second click reverses the order; the order stays while the window is open; age is
sorted by birth date, youngest first, with no birth date last; status by its name as shown; no phone number last. Two bugs in the search's
paging found on the way were fixed (CLAUDE.md, "Fix bugs as you find them").

## LINGUAL-V: A lingual Class V surface, and V shown as B5 (2026-12-22)

The owner: "In Open Dental, there is no separate surface button or graphical indicator for a lingual Class V restoration. While the V button
marks a Class V location along the buccal or facial gingival margin, Open Dental does not have a corresponding lingual Class V option. I want
you to build that feature in OpenPMS. First create a me a gallery on how you will make it look." Asked as cards on the mock gallery
([design](../specs/lingual-class-v.md)):

- **The new button's label:** "L5 (Recommended)".
- **The look:** the owner added "also Change V to B5": the facial Class V is labelled B5 (F5 on front teeth, as B shows as F there).
- **On the redrawn mock** (B5 and L5 buttons; a band at the lingual gum line on the tooth; a facial Class V still saved as V, a lingual one as
  L plus the program's own mark, so Open Dental and claims read both as before): "Build it (Recommended)".

Taken without asking (routine, said in the answer): L and L5 exclude each other; Canada keeps 5 for the facial Class V; the simple 2D chart
draws neither Class V, as before; on the lower first premolars, whose lingual surface reaches the gum line, L still paints the whole lingual
surface, the band included.

## G-LINGUAL-V and G-PATSELECT-SORT approved; a chosen surface button in an accent tint (2026-12-23)

Asked as cards: gallery G-LINGUAL-V of the build: "Approve (Recommended)"; gallery G-PATSELECT-SORT: "Approve (Recommended)". Their after
pictures are rows of approved.tsv.

Found while drawing G-LINGUAL-V: since UI-4a the program's buttons draw from the theme and ignore their background colour, so the surface
buttons of Enter Treatment and Edit Procedure no longer show which surfaces are chosen (Open Dental draws them white). Asked how a chosen one
should look: "Accent tint (Recommended)": a light accent fill with an accent border, like a selected toggle, from the theme's colours
([SURF-CHOSEN](../port-notes/SURF-CHOSEN.md)). Its gallery G-SURF-CHOSEN: "Approve (Recommended)".

## The API inventories' questions (2026-12-22)

The questions of section 10 of the seven inventories (setup lists 1 and 2, procedures, patients, appointments, treatment plans, insurance setup) were put to the owner as one list with a
recommendation each, the technical ones by reference to the documents. The owner: "go with your suggestions for those choices". So:

- **Permissions:** Patient Edit for moving family members, the guarantor, super families and clones; Appointment Delete for deleting a planned appointment in the Chart; Setup for Scheduled Processes; Insurance
  Plan Edit for hiding unused plans and importing an 834 file (dropping coverage stays open); Referral Add for changing a patient's referral; high security for X-Charge's Auth Key; a user restricted to clinics
  does not see Headquarters in XDR setup. The first two are logged.
- **Appointments:** double booking is checked for the provider the appointment gets, over that provider's whole day; an arrival set from the Confirmation List or by the patient at the kiosk stamps the time and
  makes the visit's group note, as in the schedule.
- **Treatment plans:** a signature at the desk declines the other options and makes its plan Active, as on the tablet and the website; a plan only the practice signed is locked like one the patient signed; a saved
  plan's note needs Treatment Plan Edit; a signed plan is not deleted until its signature is cleared; changes of active and inactive plans are logged.
- **Patients:** one who has images or eForms cannot be deleted, and pending insurance goes with a deleted patient; Edit Patient's log lines keep the old and new names, which are the record of the change.
- **Procedures:** Set Complete in the Chart works as in the Appointments module; signatures are sealed by the API, with the present key and format kept for older ones.
- **From other systems:** an HL7 message with an e-mail address of another patient is taken without the address; an 834 file that contradicts the patient's plan is reported to staff and makes no plan.
- The smaller ones as each section 10 recommends.

One question had no recommendation: a patient whose primary plan is a PPO never has a prepayment taken for a missed visit, also when prepayments are non-refundable. The owner did not change it, so it stays as it is.

T codes and Delete T Codes stay in the product, for trying the program without a CDT license (owner, 2026-12-22, given in the API implementation's session and passed on from there: "still worthwhile for the OpenPMS to
have it for trail purposes", trail read as trial). The API builds `clearTCodes` with the procedures area.

## Legacy Open Dental claims is for sending only (2026-12-22)

Procedures, appointments, treatment plans and insurance setup write claims and their estimates with each save. Asked whether, at a practice with Legacy Open Dental claims on, those areas should stay in the
program too, so that claims have one writer there, the owner answered: **"no. Just lagacy sending claims stay in the program. Everything else go to API"**.

What it means: the setting decides only who sends claims. On, the program sends them through its own connections. Everything else goes to the OpenPMS API at every practice, whatever the setting: those four areas,
and the rest of the claims work, which since 2026-12-16 stayed in the program with the setting on. So claims have one writer everywhere, the API. How it is reached, and what belongs to sending:
[legacy-claims-sending.md](../specs/legacy-claims-sending.md).

Asked as cards the same day, for the full design ([legacy-claims-sending.md](../specs/legacy-claims-sending.md)):

- **Canada** comes later, as a step of its own; until then the new version does not start at a Canadian practice with the setting on, and says why: **"Yes, later"**.
- **Reports and ERAs** are fetched automatically under whoever is signed in, named on each record: **"Yes, anyone"**.
- **Eligibility checks** stay on the practice's own connection; the API keeps the results: **"Yes, keep it"**.
- **Claims waiting for a provider's attachments** are held at these practices too: **"Yes, hold them"**.

## The Account's claim deliveries, the arrival time, and the code imports (2026-12-22)

- **G-ACCT-DELIVERY** (a claim's delivery in the Account, asked for by staff; the owner on building it: "yes"): **"Approve"**. The words for a delivered claim's number, in the Account and in Edit Claim: **"claim
  number"**, so "Delivered (payer's claim number ...)" ([account-claim-delivery.md](../specs/account-claim-delivery.md)).
- **A status set again** that the appointment already has, such as Arrived a second time: **"The first time"** is kept ([RULES-A](../port-notes/RULES-A.md)).
- **The four tools that import procedure codes from a file** (CDT, CDA, other codes, XML), asked by themselves after they had been among the smaller recommendations: **"Keep them"**. So they are not removed when
  procedures move to the API, which builds the operation they need. They are not extended (the common rule on importers).

## The questions of wave 3, the wiki and image storage (2026-12-22)

Asked as cards after the inventories of chart and clinical, images and forms, and tasks and commlogs.

- **Tasks:** a changed description marks the task unread and pops up as a new note does: **"Yes"**. A read-only task is finished only by its author, the person whose inbox holds it, or with Edit Read Only Tasks,
  everywhere: **"Yes"**.
- **Commlogs:** the earlier text of a changed commlog is kept: **"Yes"**.
- **Treatment plans:** the "Signed" column marks only the patient's signature: **"No, patient only"**.
- **X-rays while the API is away:** **"Keep taking them"**: each image waits on that computer and is saved by itself when the API is back.
- **Drawings** on an image need Image Edit, and Signed Image Edit on a signed image: **"Yes"**.
- **Unmount and Remount** need Image Edit too, as dragging an image between slots does: **"Yes"**.
- **Retake** of an X-ray in a mount, asked whether it should follow the same rule as Unmount (Image Edit within the date limit, and Signed Image Edit for a signed X-ray): **"Yes, same rule"**. It is asked before
  the capture starts ([BUGS-IMAGES](../port-notes/BUGS-IMAGES.md)).
- **A form the practice signed first** can only be signed in the kiosk; its answers can no longer be changed or filled in there: **"Yes"**.
- **Perio readings** are also saved every 60 seconds while charting, a setting (0 is off): **"Yes"**. Its box in Perio Setup (G-PERIO-AUTOSAVE): **"Approve"**. When another
  user changed the same exam meanwhile: **"Save as a new exam"**, within the setting's time and with a quiet note in the window.
- **Audit Trail:** each delete of vital signs, vaccines, lab orders, amendments and orthodontic hardware leaves a line: **"Yes"**.
- **The wiki**, asked whether the API may create wiki lists' tables: **"Completely revamp wiki actually. OD's wiki is not very good. We also want to have all of the clinic's documents in the wiki."** So the present
  wiki is not moved to the API as it is; a new one is designed, which also holds a practice's documents.
- **Images in Dropbox or on an SFTP server**, asked whether that should keep working although the API cannot reach them: **"Have API integrate with Dropbox and SFTP"**.
- **Central Manager's patient transfer** between offices, which cannot be finished in the receiving program: **"redesign it and make it fully functional"**. Since 2027-01-01
  it is a part of the new program for several offices ([decision](#the-old-central-manager-goes-a-new-one-comes-in-both-programs-2027-01-01)).

## Social Security numbers already in the Audit Trail (2026-12-22)

Importing a patient form, in Open Dental and in this program up to 0.5.3, wrote the old and the new Social Security number into the Audit Trail, where everyone who may see it can read them. The program no
longer does. Asked what should happen to the lines already stored: **"Remove the numbers"**. So the next update changes each of them, once, to say only "SSN changed", with its date, user and patient; it cannot be
undone except from a backup. This is a one-time change of rows of Open Dental's own table, decided by the owner; the rule that the program does not change such rows stays
([AUDIT-SSN](../port-notes/AUDIT-SSN.md), fork step 2026122220). The part on the lines already stored was superseded on 2026-12-30: [old entries and notes stay as written](#old-entries-and-notes-stay-as-written-2026-12-30).

## The new wiki: first answers (2026-12-22)

- **What is in it:** **"How-to pages and policies, Office files, Licenses and contracts"** (the last with an expiry date and a reminder). Patient documents were offered and not chosen: they stay in the Imaging
  module.
- **Who reads what:** **"By folder"**: everyone reads most of it; some folders are only for the user groups the practice chooses.
- **Where:** **"Only in a browser"**: a web page that Open PMS links to, not a window of the program.
- **What is wrong with the present one:** all four of the reasons offered: hard to write in, hard to find things, can't hold files well, looks outdated.
- **Built, not adopted.** Offered an existing open-source wiki on the practice's own server, the owner answered: **"Just remove the wiki entirely. revamp it as an internal site"**.
  So the wiki leaves the program, and the API's session designs and builds the site; the program only links to it.
- **When the wiki leaves the program:** **"When the new site is ready"**. **Its present pages:** **"No, start fresh"**: nothing is brought over; the wiki's tables and files stay in the database and the image folder,
  unread.

## Card payments, time cards, accounting and screenings (2026-12-23)

Asked as cards after the inventories of the ledger ([api-ledger.md](../specs/api-ledger.md), section 10) and of accounting and the time clock
([api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md), section 10).

- **The date of a void** of a card payment, for every card company: **"The day of the void"**.
- **An approved card charge** is recorded as soon as the processor approves it, not when staff click Save; Cancel then voids it as an entry of its own; CareCredit payments appear when CareCredit says they are
  complete: **"Yes, record it at once"**.
- **A declined card** leaves no payment of $0 on the account; the try stays in the list of card transactions: **"Only in the card list"**.
- **Who may do it:** **"Open, but logged"**: saved cards, repeating charges and installment plans stay open to whoever has the Account module, and each change is logged; Delete Pending, and settling a card
  transaction in doubt, need Payment Create.
- **Card tokens in older Audit Trail lines**, and patients' names in payment and card lines: **"Remove the tokens only"**. Names stay: records of what happened stay as written.
- **The token in X-Web's answer to a card's deletion**, of a card that is gone: **"Yes, remove"**, with the same step. For what was stored already, both answers were superseded on 2026-12-30: [old entries and notes stay as written](#old-entries-and-notes-stay-as-written-2026-12-30).
- **The void of a payment that is linked to the program's own accounting** gets the opposite accounting entry, in the same accounts, on the day of the void; when that day is locked, staff are told to enter it by
  hand: **"Yes, make it"**.
- **Every change of a time card** is logged, old and new times and by whom, and Clear Manual leaves a line: **"Yes, log every change"**.
- **The accounting lock** also refuses a deposit or payment that would make or change an accounting transaction in the locked time: **"Yes, refuse it"**.
- **Permissions, two at once: "Yes, both"**: the pay period's note needs the same right as the card's rows; reconciles, the chart of accounts and the accounting setup need Accounting Edit.
- **A punch made while the API is away**, with that computer's time: **"Accept it, marked"**: it counts as made, and the Audit Trail says so.
- **Screenings:** completing exams, cleanings and sealants from a public health screening needs the same permission as completing work in the Chart: **"Yes, same permission"**. Without it the screening can still be
  filled in, and its procedures are not marked complete.

## Passwords when users move to the API, and domain sign-in (2026-12-23)

The owner asked to go over how people sign in. Three ways were offered for who stores a user's new Open PMS password once users are saved through the OpenPMS API: A, the API stores its salted hash; B, the program
goes on storing it; C, people sign in with their domain (Active Directory) account. The answer: **"Need A and C. Need to keep ad sign in"**.

- **People still sign in to the program, never to the API,** and no password reaches the API. The program sends the salted hash of a new Open PMS password only for the API to store it; the API decides who may set
  whose, accepts a hash from nobody as a sign-in, and never logs or returns one. The common rule in CLAUDE.md, "Identity and permissions", says so now.
- **Domain sign-in stays** as it is: at the start of the program, in the log-on window, and in Change User and the signature boxes. A domain password is checked against the practice's directory; no hash of it is made.
- A slower hash, in a table of the program's own, is planned after users have moved.

## Parity when an area moves to the API (2026-12-23)

**"We want pairty for area move to API, unless it's a bug in the program"**. It confirms the common rule "A move keeps the program's logic" and makes it a condition: each difference between the routed area and the
program is a bug of the program, a decision of the owner, or closed before the area is switched on ([api-migration.md](../specs/api-migration.md)).

## HL7 messages, and the orthodontic chart's trace (2026-12-23)

Asked as cards after the design of HL7 messages through the API ([api-hl7.md](../specs/api-hl7.md)) and the routing of the chart ([MA-ROUTE-CHART](../port-notes/MA-ROUTE-CHART.md)).

- **An empty field in another program's message** about a patient: **"Keep ours"**. What Open PMS has is cleared only when the message says "delete".
- **A lab result whose name or birth date does not match** the patient with the number it names: **"Into the chart anyway"**, as the program does. (Recommended was to leave it unassigned and tell staff.)
- **The separate HL7 program**, which no setup installs: **"Yes"**, the API takes over its job, and the program is removed once the API does all of it. Practices that exchange such messages stay on the older version until
  then; all others go ahead.
- **The Ortho Chart window's own trace** (`OrthoChartLoggingOn`): **"Yes, let it go"** when the chart is saved through the API, which records what it saves. Lines already written stay.

## The language of the Audit Trail's lines (2026-12-23)

**"Yes, English is fine"**: a line the OpenPMS API writes is in English on every computer, with dates and money in that computer's format. The program writes about 100 of its 1,100 kinds of lines partly in the
computer's language, where a translation exists; the others are English today too. Nothing changes on a computer set to English.

## Every X-ray keeps a 16-bit original (2026-12-23)

**"I want to have single images saved in 16-bit too, that's a change for Open PMS. All originals should have 16bit originals"**. It replaces the capture design's rule that an X-ray without a mount slot, or in a
slot whose teeth have no single view, is taken at 8 bits ([imaging-capture-design.md](../specs/imaging-capture-design.md), 7.8), and the rule of 2026-11-01 that a recovered or reassigned one is filed as an 8-bit
copy. The check of a sensor with Test capture stays.

Asked as cards after the design ([xray-16bit-originals.md](../specs/xray-16bit-originals.md)):

- **Pearl, in a category set for automatic sending: "All X-rays (Recommended)"**, single ones and those in mounts, as an ordinary picture; the 16-bit file is never sent. It replaces the rule of 2026-11-01 that a
  16-bit X-ray is not sent by itself.
- **A copy of an X-ray, also into another patient's chart, brings its 16-bit original: "Yes, bring it (Recommended)"**.

And for images kept in Dropbox through the OpenPMS API: the set-up asks for no confirmation of a team plan and a signed agreement for patient data: **"Only show a reminder"**. (Recommended was to require it.)

## Card charges and EOBs (2026-12-24)

Asked as cards while the ledger and the images area were specified ([api-ledger.md](../specs/api-ledger.md), 4.2; [api-images-forms.md](../specs/api-images-forms.md)):

- **The same amount charged to a patient's card a second time on one day: "Yes, always ask (Recommended)"**, for every card company: one question before the charge, never a refusal. Before, only Global
  Payments V2 asked.
- **Who may delete the scanned EOB of an insurance payment: "Insurance Payment Edit (Recommended)"**, and it is logged. Before, whoever could open the window. The EOB of a new payment that is cancelled goes
  with it; the EOB of a pre-authorization stays under Image Delete.

## Supplier passwords, settings without effect, payment plan charges, labs and reconciles (2026-12-24)

Asked as cards while the areas move to the OpenPMS API; for the program and the API alike.

- **A supplier's website password in Edit Supplier: "Show button (Recommended)"**: hidden until someone clicks Show, which needs the permission to edit suppliers; each look has a line in the Audit Trail.
- **Three settings of Preferences that nothing reads ("Show Site", "Send opt-out msg when changing 'Text OK' status from 'Yes' to 'No'", saving signed payment plans as PDF): "Make them work"** (recommended was to hide them). Each gets a short
  design first ([settings-made-to-work.md](../specs/settings-made-to-work.md); below); the opt-out message then goes to the patient.
- **A payment plan's charge that staff delete on the day it is dated: "Stays deleted (Recommended)"**. Until now it came back when the plan was opened again that day, or with that day's run. Whoever wants it back uses Add Charge.
- **A medical lab that goes into a chart whose patient has another name or birth date: "Yes, an alert (Recommended)"**. The lab still goes into the chart ("Into the chart anyway", 2026-12-23); the alert lets a wrong number be noticed.
- **Locking and unlocking a reconcile: "Yes, log both (Recommended)"**, one line each in the Audit Trail.
- **The four choices of that design**, asked as cards the same day: the box Show Site is turned on once for practices that use public health and sites, so that nobody loses the site in the title bar: "Yes, tick it for them (Recommended)"; the text
  that confirms an opt-out goes "By itself (Recommended)", without a question to staff; patients can sign a payment plan themselves: "Yes, later (Recommended)", after the ledger is on the API and with a design of its own, and the box is hidden
  until then; where: "Tablet and at home (Recommended)".
- **Card transactions** ([design](../specs/card-transactions-window.md)), asked as cards: Patient Portal Transactions becomes one window, Card Transactions, for every card run, declined ones and those nobody is sure about included: "Yes, one
  window (Recommended)"; recurring charges that nobody is sure about are there too: "Yes, in both places (Recommended)"; is one person's word enough for "It was not charged": "Yes, one person (Recommended)", with the right to create
  payments, asked once more and logged.
- **The code of a saved card in the notes of older payments**: the update removes it and leaves the rest of the note: "Yes, remove it (Recommended)".
- **Whole card numbers typed into older notes** ("should full card numbers in old notes be hidden too?"): "yes". Only the last four digits stay, by the rule for new notes; the rest of the note is not changed.
  This answer and the one before it, both on older notes, were superseded on 2026-12-30: [old entries and notes stay as written](#old-entries-and-notes-stay-as-written-2026-12-30).
- **Card numbers typed elsewhere**, asked as a card: commlogs, tasks, appointment notes and the family's financial note hide them at saving, by the rule of payment notes: "Yes, in all four (Recommended)". Clinical notes and text messages stay as
  written. Old notes there are counted first, and the owner is asked again.
- **A supplier's website password, hidden until Show** (gallery G-SUPPLIER-PASSWORD): "Yes"; its six after pictures are rows of approved.tsv.
- **The pages of the three settings** (gallery G-THREE-SETTINGS: Account - Payments, Family - General, the title bar): "Approve (Recommended)"; its twelve after pictures are rows of approved.tsv.
- **The windows for 16-bit X-rays** (single images saved with 16 bits, older originals added to the charts): "Approve (Recommended)".

## Card Transactions, claims that may be with the payer, and the way back in for an administrator (2026-12-24)

Asked in one list, each with its recommendation; the owner: "Yes to all".

- **The window Card Transactions** (gallery G-CARD-TRANSACTIONS) is approved, and it keeps its name. **Saves of the ledger that stopped before the end** are settled there too, as drawn
  ([unfinished-ledger-saves.md](../specs/unfinished-ledger-saves.md)).
- **The lab's window** (gallery G-LAB-NAME) is approved: the whole words in Gender and Fasting, and the red text when the laboratory's message is for another name or birth date.
- **Claims that may be with the payer** (gallery G-MAY-BE-WITH-PAYER, [port note](../port-notes/MAY-BE-WITH-PAYER.md)) are approved: they say so, and each way of sending or printing one again asks first, with No as the default.
- **A batch of claims nobody is sure about**: its message no longer says to send again when the claims are not found with the clearinghouse. It says to ask there first, because a claim that is not listed yet may still have arrived.
- **The same in the message for Canada and in the question before the next send** (gallery G-NOBODY-KNOWS; owner, 2026-12-25): "yes".
- **An old stored password that the program renews at sign-in** goes through the OpenPMS API as well once users are on it: the salted hash only, as for a new password.
- **A way back in when no administrator can sign in**: a command on the API's server, for that server's administrator only, with a line in the Audit Trail ([design](../specs/api-security-practice.md)).
- **Hiding a user that a website or service works as**: the program asks first and names what would stop.

## Card numbers in accounting entries, and the pictures of the unfinished saves (2026-12-25)

Asked in one list, each with its recommendation; the owner: "Yes to all".

- **Card numbers typed into accounting entries** (memo, payee, notes, check number) are hidden at saving as in the four kinds of text of 2026-12-24: the last four digits stay. The practice's own bank account numbers and the customer numbers of its
  suppliers stay as typed, as far as the program has them. The rule is the same in the program and in the OpenPMS API.
- **Unfinished saves in Card Transactions** (gallery G-UNFINISHED-SAVES: the list, Finish it, the same one or two) are approved.
- **New commits carry GitHub's stand-in e-mail address** of their author.

## Late charges of a super family, charges that did not get to their end, and four pictures (2026-12-25)

Asked as cards; each answer is the recommended one.

- **Late charges on a super family's statement** count the items of every family on it, not only the first family's: "Yes, every family (Recommended)". A bug of the program, corrected in the program and in the OpenPMS API alike;
  some late charges get higher ([api-ledger.md](../specs/api-ledger.md), section 9, number 85).
- **The window Charges Not Finished** (gallery G-CHARGES-NOT-FINISHED, [design](../specs/charges-not-finished.md)): "Approve (Recommended)".
- **A predetermination or claim of which nobody knows whether it went** (gallery G-PREDET-DOUBT: the red Sent? with its hover text, the warning in Claims to Send): "Approve (Recommended)".
- **The headings Show i and Edit CDS of Decision Support Setup** (gallery G-CDS-HEADINGS), which were exchanged: "Approve (Recommended)". The stored marks stay as they are.
- **Card Transactions, opened for a save that is not listed yet**, says so in its box: "Approve (Recommended)".
- **Card Transactions, a recurring charge whose details the server can't read any more**: "Approve (Recommended)".

## Ask the payer, a send without a file, and what a new clinic left without a clinic (2026-12-25)

Asked as cards.

- **Claims that may be with the payer:** every message says to ask the payer before the claim is sent again, none to look on the payer's site (gallery G-MAY-BE-WITH-PAYER, drawn again): "Approve (Recommended)".
- **Legacy Open Dental claims, "Use Claim Export Path" off:** a connection that takes files gets none, so nothing leaves the computer. Such a send is refused with the reason, and the claims stay Waiting to Send, unless a plug-in does the sending:
  "Yes, refuse it (Recommended)" ([legacy-claims-sending.md](../specs/legacy-claims-sending.md)).
- **The own settings of new clinics** that were stored without a clinic by mistake (default billing type, benefits always to the patient, receive claims automatically) are removed by the update: "Yes remove." Nothing else that has no clinic is touched
  ([port note](../port-notes/BUGS-ACCESS.md)).

## Passwords, a badge, Oryx, and duplicates in the Audit Trail (2026-12-25)

Asked as cards.

- **A new password that is the same as the user name** is refused, as the OpenPMS API does. Passwords people already have keep working until they change them: "Yes, refuse it (Recommended)".
- **A forced password change after a sign-in with only a badge** asks for the old password first; whoever forgot it asks an administrator for a new one: "Yes, ask for it (Recommended)".
- **Oryx User Settings** (gallery G-ROUTE-SECURITY): the stored password is not shown as dots; the box is empty, and leaving it empty keeps the password: "Approve (Recommended)".
- **Database Maintenance's check for duplicate "appointment created" entries of the Audit Trail** counts them and never deletes one: "Only count them (Recommended)".

## Who may change what of a user, badges, and a payment plan dated back (2026-12-25)

Asked as cards. For the program and the OpenPMS API alike.

- **A sign-in with a PIN on a shared device** goes on giving every permission of that user: "No, keep it as it is" (recommended was to leave out rights, users, badges, backups and setup).
- **An administrator's badge** is changed by administrators only: "Yes, only administrators (Recommended)". For everybody else Badge ID Edit is enough, as before.
- **One's own password** always asks for the current one first, for an administrator in Edit User too: "Yes, always ask (Recommended)". Another person's password is as before.
- **Adding a user without Security Admin:** no provider for the new user, no e-prescribing ID that somebody else has, and no clinics that the person adding them can't use: "Yes, administrators only (Recommended)".
- **The window for a new password after a badge** (gallery G-BADGE-PASSWORD): "Approve (Recommended)".
- **A badge does not sign in a user who has no password yet**; an administrator gives the first one: "Yes, refuse it (Recommended)".
- **A new payment plan whose first payment is dated in the past** is charged only from today on: "Only from today on (Recommended)". Periods missed while the server was down are still charged (2026-12-13).

## Quarterly charges, money given back, signatures, and the order of providers (2026-12-25)

Asked as cards. For the program and the OpenPMS API alike.

- **A repeating charge set to Quarterly** runs every three months, as Open Dental's manual says and payment plans do, counted from each patient's last charge; the program ran it every four: "Yes, every three (Recommended)".
- **Money that was paid ahead for work and is given back after the work was completed:** the work is owed again, by a correction dated the day it is given back, so closed months stay as they are: "The crown is owed again (Recommended)".
- **The words of an electronic signature on a treatment plan** ("Digitally Signed by", "Date Signed") stay English on every computer: "Yes, always English (Recommended)".
- **The order of the providers** (Up and Down in Provider Setup) needs the permission to add or edit providers: "Yes, ask for it (Recommended)".
- **A value whose list entry was hidden later** stays and shows "(hidden)" (gallery G-HIDDEN-VALUES, Edit Benefit and Edit Payment): "Approve (Recommended)".
- **Enterprise settings without a lock** show Lock Date and Lock Days empty (gallery G-ENTERPRISE-LOCK): "Approve (Recommended)".

## Ortho Auto Claims' permission, and the Account's small lists (2026-12-26)

Asked as cards.

- **Ortho Auto Claims** needs the permission to view claims, in the program and in the OpenPMS API; the program asked for none: "Yes, require it (Recommended)".
- **The Account's two small lists** (insurance estimate, unearned) have no scroll bar over their amounts on screens over 100%, and Edit Payment as it is drawn there (gallery G-SMALL-1): "Approve (Recommended)".

## No experimental settings, and the Setup menu (2026-12-26)

- **Experimental settings:** "Move all features out of OD experimental. We don't have this concept anymore. Reorganize the set up drop down as well". The page's one setting is on Preferences, Account - General.
- **The Setup menu in groups, the rule for what is in Preferences, and a list of the settings that break it before any moves** ([setup-menu.md](../specs/setup-menu.md)), asked as one question: "Yes".
- **The new Setup menu and Preferences, Account - General** (gallery G-SETUP-MENU), asked as a card: "Approve (Recommended)".
- **The 58 settings that are not where the rule puts them** ([settings-places.md](../specs/settings-places.md)) are moved as the list says, one window at a time, each with pictures first; asked as a card: "Yes, all 58 (Recommended)".

## Six permissions, Add User and the unearned list (2026-12-26)

Asked as cards. The permissions are for the program and the OpenPMS API alike.

- **Which permission these ask:** "Yes, all six (Recommended)".
  1. A referral source's communication entries, reading and saving: the permission to edit referrals.
  2. A claim's attachments by right-click in the Account and the Treatment Plan: to view claims.
  3. Req in Edit Appointment: to edit appointments, or completed ones when it is completed.
  4. The import of the Canadian carrier list: to create carriers.
  5. EHR measure events: to edit them.
  6. An unfinished insurance payment reached from Edit Claim, changing or deleting it: to create or to edit insurance payments; looking at it stays with viewing claims.
- **The three Add User windows** (gallery G-ADD-USER) and **the Account's unearned list with one line per row** (gallery G-SMALL-2): "Approve both (Recommended)".
- **Speed:** starting the program, changing patients, the appointments and images are measured first; nothing is changed before the owner has seen the figures.

## The settings' new places, speed, Delete EOB and the lists' labels (2026-12-26)

Asked as cards.

- **The settings' new places** ([settings-places.md](../specs/settings-places.md)), as in the before and after pictures: "Approve (Recommended)".
- **Speed.** The figures were shown; three steps are built, in this order, each with its tests and measurements: fewer network trips to the database, no repeated work in Appointments, Images and at start, X-rays loaded in the background. "Yes. Do those, but you call the API now. The API call db. What does fewer trip to db mean?" (The first step concerns what the program itself still asks the database: today that is nearly everything it reads. The areas' saves go through the API.)
- **Delete EOB in the Unfinalized Insurance Payments report** always needs the permission to create or to edit insurance payments: "Yes, require it (Recommended)".
- **Labels of the Recall list and the Confirmation list** are printed in the order in which the list shows its rows, as those of the Reactivation list: "Yes, both lists (Recommended)".

## Reading through the API: no database access from the program (2026-12-26)

- The move to the OpenPMS API includes everything the program reads. "Design reading as well. We want no db access from the program". The design comes first ([api-migration.md](../specs/api-migration.md), section 7), and nothing of it is built before it is reviewed. At the end a workstation holds no database account.
- **Speed is a requirement of it:** "You should have performance in mind. Load fast and also update after write." A screen opens no slower than with today's direct read, and after a save the new state shows at once, on the computer that saved and on the others.

## Reading without the database, one release, and answers of the day (2026-12-27)

Asked as cards.

- **The release:** what the program saves and what it reads through the OpenPMS API come in one release, not one after the other: "Wait for everything".
- **Saved queries** end with the direct access to the database: "No saved queries". Those that a practice has are not replaced: "Remove them all". Only the built-in reports remain, so User Query and report files with a query of
  their own are removed deliberately ([api-reads.md](../specs/api-reads.md), sections 9 and 12).
- **When the API is away,** each computer has a locked copy for reading only of the schedule of today and the next working day, with phone numbers and medical alerts: "Schedule copy (Recommended)".
- **Backups, repairs and the set-up of databases** move to the server, and add-ons that read the database must be changed: "Yes, to the server (Recommended)".
- **Signing in:** the rule that people sign in to their client and never to the API stays: "No, keep the rule". So the proof of a password to the API is not built.
- **How people sign in,** later the same day: "Windows accounts only". And, knowing that a practice without a Windows domain can then no longer use the program: "Windows only, for everyone". So Open PMS will keep no password of its users, from the release that moves the program's reads to the API
  ([api-reads.md](../specs/api-reads.md#8-signing-in)). It replaces what was decided on stored, start and strong passwords (2026-12-23 to 2026-12-26), which holds until then, and the plan to give the program a value to check a typed password against. Whether a badge is tied to the Windows account is still open.
- **The look of Reconcile Medications and Reconcile Allergies** (gallery G-RECONCILE) and of **Insurance Claims, Edit Claim, Clearinghouses and the question box** (gallery G-LEGACY-SENDS): "Approve (Recommended)", for both. With the
  second: It Went Out takes effect at once and the other button asks first; other claims of the same file are named; "Get Reports first" is a warning that can be passed.
- **A double click on a text of a mount** asks the permission to edit images, as Layout does: "Yes, require it (Recommended)".
- **ERAs whose payment was never entered** are shown as unprocessed ([port note](../port-notes/B-ERA.md)) also when they came before the update: "Yes, all of them".
- **The e-mail of a statement that covers part of an account** names the amount of that statement ([port note](../port-notes/SP-STMT.md)): "The statement's (Recommended)".
- **Import of forms and Reconcile Problems,** all three: point out names that look almost alike; do not tick medications to be stopped when the form showed the patient an empty list; show the text of a problem entered as Other
  (a picture first).
- **An allergy that the patient erases from the box of an eForm** is offered to be stopped and is not ticked, so a person decides: "Point it out (Recommended)".
- **Bugs in windows a practice does not use** are fixed like all others.

## Privacy on screens, clinics, blockouts, forms and lists (2026-12-27, second round)

- **A badge stops with the person's Windows account:** the directory is asked at each swipe: "Yes (Recommended)".
- **Social Security numbers and birth dates** are hidden on every screen from a user without the right to see them, with View for the others, as Edit Patient does: "Yes, every screen (Recommended)".
  Not hidden: the banner of an X-ray capture, merging patients, matching a contact, and a form the patient filled in. **On paper** (letters, labels, sheets, insurance forms) they are printed in full, as before: "No, print in full (Recommended)".
- **Delete or Cut of a blockout** that also stands in operatories outside the view names them and asks first: "Yes, ask first (Recommended)". **Paste with Replace** is refused, with the reason, when a blockout outside the view is in the way: "Refuse and say why (Recommended)".
- **Forms:** staff are told of a medication that the patient took off the prefilled list of a form that imports by itself ("Yes, tell staff (Recommended)"); a problem that the patient erased is shown and not ticked, as an allergy is ("Yes, same as allergies (Recommended)").
  The hint on names that look alike is also given when one name contains the other ("Yes (Recommended)"), for stopped entries, and in the Reconcile windows (both chosen). The looks of the import and of Reconcile Problems: "Approve both (Recommended)".
- **Email Inbox:** a permission of its own for deleting; opening, reading and answering stay as they are: "Only for deleting (Recommended)".
- **"All" in a clinic box** means the clinics that the user may see, in every list and report; rows without a clinic are shown to everybody: "Yes, only their clinics (Recommended)".
- **A payment in the list of insurance payments** is opened by whoever may open the list: "Whoever may open the list (Recommended)".
- **Treatment plans:** stored estimates follow the practice's sorting preference, and the Sort tab only moves rows: "Yes (Recommended)". Discount % is taken from the fee the plan shows (fee times units): "Yes (Recommended)".
- **Reactivations:** only contacts since the patient was last seen count, and only a scheduled appointment takes a patient off the list, not a broken one (both chosen).
- **Images:** a category hidden later keeps its images in the list, under its name marked as hidden; nothing new is filed there: "Yes, show them (Recommended)".
- **When the connection for updates is lost,** the notice belongs "Somewhere more visible" than the Alerts window: a line in the main window, a picture first.

## Looks, reports, the audit trail and prescribing keys (2026-12-27, third round)

- **Looks,** each "Approve (Recommended)": the line across the main window when the connection for updates is lost (G-NOTICE-LINE); Windows Accounts and its entry in Security (G-WINDOWS-ACCOUNTS); the hints on names that look alike and the
  questions about blockouts in operatories outside the view (G-FORM-HINTS, G-BLOCKOUT-QUESTIONS); the notice in the ERA payment window (G-ERA-PAY); masked birth dates and Social Security numbers (G-PII-MASK); Email Delete in the tree of permissions
  (G-EMAIL-DELETE).
- **"All providers" and "All clinics"** count everything, in every report: amounts without a provider or clinic are "Unassigned", hidden and deleted providers are shown by name: "Yes, count everything (Recommended)".
- **Reports without a clinic box, and the graphs,** show a user limited to clinics only those clinics and the patients without one; a total that cannot be divided by clinic is refused to such a user: "Yes, limit them (Recommended)".
- **Net Production Detail:** one row for a procedure, its fee counted once; without the right to all providers a user sees only their own provider, as in Provider Payroll (both chosen).
- **Insurance Claims:** Outstanding Claims and Procedures Not Billed ask for the permission of the same report: "Yes, ask for it (Recommended)".
- **The wiki's lists** go with the wiki; the program gets nothing in their place.
- **Audit Trail through the OpenPMS API:** the API may read the text, patient and computer of the log's lines, for whoever may open the Audit Trail and for the audit buttons of a record: "Yes, allow it (Recommended)".
- **Keys of the prescribing services:** the API gives the keys of a clinic to the computer of a user who may write prescriptions, records each time, and the program keeps them in memory only: "Yes, allow it (Recommended)".
- **Log lines that something is decided by** (settings of image capture, imported forms) are copied once into a table of their own when the release is installed: "Yes, copy once (Recommended)".

## Looks, a report's Social Security numbers and the schedule copy (2026-12-28)

- **Looks,** each "Approve (Recommended)": Clear for a stored password in Electronic Billing setup (G-EBILL-CLEAR); images of a category that was hidden stay in the list, the category marked "(hidden)" (G-HIDDEN-CATEGORY); the texts in the place of
  the schedule and of Family while they load and when the OpenPMS API does not answer (G-SCREEN-NOTICE); the yellow notices for what an ERA has but cannot be read, in the ERA windows (G-ERA-NOTICE) and in the insurance payment window (G-ERA-PAY).
- **Capitation Utilization** hides the Social Security number from staff without the permission to see it, as every screen does; with the permission it is whole, and birth dates in reports stay: "Yes, hide them (Recommended)".
- **The [schedule copy](../specs/schedule-copy.md)** (today's and the next working day's schedule with names, phone numbers, allergies and medical problems, for when the server is down) opens only for the Windows user it was made for:
  "Only that Windows user (Recommended)".
- **It may be printed,** and each printing is recorded in the Audit Trail once the server is back: "Yes, and record it (Recommended)".
- **Birth dates in fixed reports stay visible** for everybody who may run the report, also without Patient Birthdate View: Birthdays, Outstanding Insurance Claims, Capitation Utilization, Raw Population Data and Raw Screening Data:
  "Yes, leave visible (Recommended)"; Patient Notes: "Yes, leave visible (Recommended)". The window of Outstanding Insurance Claims shows them on the screen as well, an exception to the rule for every screen (2026-12-27):
  "Yes, on the screen too (Recommended)". The raw reports in which fields are chosen don't offer the birth date without the permission, and the files made for other systems need it.
- **A program link sends the Social Security number and the birth date** that the other program finds the patient by, also when the person who clicks may not see them in Open PMS: "Send them anyway (Recommended)".
- **Task pop-ups follow the clinics:** a user limited to clinics gets pop-ups only for tasks that they can see in their lists, also when they follow the list: "Yes, hold them back (Recommended)".
- **Tasks of a user limited to clinics** are limited in the lists, the search, the counts and the pop-ups alike, also where the practice's task filter is off, which is how it starts: "Yes, always limit them (Recommended)".
- **The X-Charge token check of Database Maintenance** stays: the OpenPMS API gives the token of one saved card at a time, and writes each into the Audit Trail before it gives it: "Yes, one at a time".
- **Several database tests at once.** Until now one run at a time had the test database (2026-12-07). "Okay you can run more at once, but watch for system resources": up to three runs at once, never the same test project twice, each extra one only while the computer has room; a gate or full run has the database to itself, and a test that fails beside others is repeated alone before it counts. On 2026-12-29, for a stronger computer that runs up to seven test programs: "if the computer has resource, sure"; the rest of the rule holds there too.
- **More looks,** each "Approve (Recommended)": the schedule copy's window, its buttons in the schedule and in the log-on window, and its settings; the column of an operatory that is not open to the user, "Not shown to you".

## The server calls the connected programs itself where it can (2026-12-28)

Asked in the OpenPMS API's session whether the server may make the calls that need a connected program's stored password itself, desk card payments that don't need the workstation included, the owner: "You can do both of those"
(the other point was a restart of that session). This changes "Desk card charges stay in the program" (2026-12-12).

- **By the server,** as each is built: PayConnect, Global Payments V2, X-Web, EdgeExpress's web page, PaySimple's voids, refunds and removals, QuickBooks Online, postcards, the address check, PDMP and XVWeb. Until a program's calls
  are served, the program makes them as before.
- **On the workstation,** because the device, the installed program or a typed number is there: X-Charge, EdgeExpress's terminal, PaySimple with a typed number, PreXion, DentalStudio and Clerri. The API gives the workstation one
  password for one call and writes it into the Audit Trail; the program keeps it nowhere.
- **Unchanged:** card and bank numbers never reach the API. They are typed into the processor's own page or terminal, or go from the workstation to the processor.
- Divvy postcards stay in the program (2026-11-08); their connection is still to be rebuilt, and the button says so.

## The claim format 4010 ends with the release that moves claims to the server (2026-12-28)

Asked in the OpenPMS API's session whether Open PMS may drop the old electronic claim format 4010 in that release, the owner: "Yes, drop it (Recommended)". Payers take 5010.

- The server builds 5010 claims only. For a connection still set to 4010 a send is refused, and the message says to choose 5010 in Setup, Clearinghouses.
- Setup, Clearinghouses no longer offers 4010. A connection that is still set to it shows that the format is no longer supported, and is saved only with another.
- Claims sent as 4010 earlier stay readable in the claim history. Only claims are meant: a connection's own eligibility request keeps its format.

## Card payments whose answer comes late, payment lists and estimates (2026-12-29)

- **A desk card payment that is approved after its window was closed** is entered by itself, and an alert stays until somebody has seen it; when closing, staff can choose to have it voided if it still goes through: "Yes, enter and tell (Recommended)".
- **A second try of the same amount** while the answer to the first is unknown waits until the first is settled: "Yes, settle it first (Recommended)".
- **An insurance company's virtual card that is approved late** raises an alert only; a person enters the insurance payment, because it is split over claims: "Only tell staff (Recommended)".
- **Online Payments and the recurring charges list and history** need the permission to enter payments: "Enter payments (Recommended)".
- **Estimates, deductibles and family maximums stay as they are.** The owner answered with examples and then asked to have them checked against published plan documents. The passages on limits and deductibles were read in eleven of them.
  Those with a yearly deductible have one per person, shared by the classes it applies to, so what was paid for one category goes on counting for another; none has two amounts, and none has a yearly maximum for a family.
- **A limit of its own for one kind of service** (implants, jaw joint treatment) counts toward the yearly maximum in some plans and is separate from it in others. A tick box on the limit, "Separate from the yearly maximum", says which: "Add it". A new limit starts
  without the tick, so it counts toward the yearly maximum; a limit entered before keeps its calculation until somebody changes the tick. It comes with the release that moves claims to the server, after a design.

## The search for an opening, saved cards, e-mail, statements and the server's repository (2026-12-29)

- **Search for an opening: a practice holiday** closes the day, even when working hours are still entered on it: "Yes, close the day (Recommended)".
- **Search for an opening: a provider who is busy elsewhere** is not offered. All of the provider's appointments count, also in operatories and clinics that are not searched: "Yes, all of them (Recommended)".
- **Search for an opening: the appointment that is moved** does not stand in its own way; its present time counts as free, so a move by a few minutes is offered: "Yes, count it as free (Recommended)".
- **Appointment types that belong to blockouts:** the search beside the schedule is as strict as Advanced Appointment Search. It offers only times inside a blockout of those types, and none inside "Do Not Schedule": "Yes, both strict (Recommended)".
- **A payment on a saved card,** where clinics have accounts of their own with the card company, goes through the account of the clinic where the card was saved: "Yes, the card's clinic (Recommended)".
- **An e-mail to several addresses, one of which is refused,** goes to nobody; the address is corrected and it is sent once: "Yes, send to nobody (Recommended)".
- **A statement for a guarantor whose own guarantor is somebody else** is not made; an alert names the accounts to correct: "Yes, alert instead (Recommended)".
- **Before Remove Old Data and the big database repairs** the program shows the time of the last good backup and asks; it makes no copy of its own once the server makes the backups: "Yes, show and ask (Recommended)".
- **The repository of the OpenPMS API server** stays private with the release that needs the server, and the public pages say that the server is not available yet. The owner is asked again before it is published, after its code and history were checked:
  "Private now, public later (Recommended)".

## The number of API operations (2026-12-29)

- **The OpenPMS API keeps a manageable number of operations, organized so that small questions need none of their own:** "I'd like you think about keeping the number APIs to a manageable number. You should organize the APIs in a way so that
  not all small questions need a new API". The order for anything a window needs: the plain table operations, which follow one pattern for every table; a part or filter of an operation that exists; one read for a whole screen; one action for a
  whole save. A new operation comes only when none of these can do it, and its design says why.
- **What nobody needs is taken out before the release that moves the areas:** "yes", to the question whether the operations that no client uses may go now, and the simple writes beside a whole save (which would go around its checks) before the
  release if they do not delay it. This holds only for what no released version has served; what is released stays within its version. An operation that only seems unused is checked against the program first.

## Large batches, tested once (2026-12-29)

- **Changes are collected into a large batch, tested once as a whole, and what is red is corrected then:** "Regarding work distribution, why not making a large batch of changes and then test all at once and then fix" and "Make your batch of
  work bigger". The tracks write, and at most run their own classes; the lead joins them, compiles, runs the main suites once over the whole and gives each red test to its author.
- **The full test starts as soon as a batch is joined and compiles,** at any hour; it waits for no fixed time: "if build finish early, do you wait till 6am to start the full test run?" - no.
- **A nightly test does not repeat what the batches test:** "What benefit does it provide? Aren't we doing continuous testing?" It runs only the suites that a batch's test leaves out.
- **Every computer that helps has its next work before it runs out:** "Periodically ask other sessions and give them work".

## The wiki goes before its site is ready (2026-12-30)

Asked whether staff should still be able to read the old wiki pages, without changing them, until the new internal site is ready, the owner: "You should start work on the internal site and get rid of wiki."

- **The wiki leaves the program with the release that works through the OpenPMS API:** no way leads to it, also not to read. This changes "When the new site is ready" ([2026-12-22](#the-new-wiki-first-answers-2026-12-22)).
- **What it stored stays** in the database and the image folder as it is. A practice that still needs a page copies it before the update.
- **Its code is deleted after that release,** as a piece of its own ([wiki-removal.md](../specs/wiki-removal.md)).
- The internal site is built beside the OpenPMS API, as decided before.

## Clinical documents and the texts on X-ray mounts (2026-12-30)

- **The window of a clinical document** (CCD, summary of care) **and the texts written onto X-ray mounts** hide birth dates and Social Security numbers from a user without the permission to see them, as every other screen does: "Yes, hide them".
  What is printed, exported or sent stays complete ([where](../specs/private-fields-on-screens.md#2b-a-clinical-document)). They were among the places that stayed as they were on 2026-12-27.

## The version after 0.5.3 is 1.0 (2026-12-30)

- **The release that works through the OpenPMS API is version 1.0,** not 0.6: "new version should be 1.0. It's a huge change from before". A corrected build of it is 1.0.1.

## Old entries and notes stay as written (2026-12-30)

An update changes what the program writes from then on, not what is stored already.

- **What is stored already stays as it was written.** This supersedes the answers of 2026-12-22 to 2026-12-24, as far as they are about what was stored before.
- **The Audit Trail says what changed.** An entry about sensitive data says that it was changed, by whom, when and for which patient, and not from what to what.
- **New notes** are saved by the rule of 2026-12-24, which stays.
- The three steps (2026122220, 2026122310 and 2026122420) keep their levels and have no statement ([AUDIT-SSN](../port-notes/AUDIT-SSN.md)).

## The program no longer asks whether there is an API (2026-12-31)

- **What was shown, hidden or loaded later because the program asked for an OpenPMS API is simply there:** "CRM tab loads differently than the rest, b/c before we check if API is connected and only show CRM if API is
  connect. Now API is required, no need for that any more. Everything should be consistent. Fix everywhere", and "anything that had the API check should be gone now b/c everything is going via the API now". This changes
  rule U8 of [ui-organization.md](../specs/ui-organization.md): a missing address hides nothing any more ([design](../specs/no-api-question.md); [the plan for the code behind it](../specs/one-path-plan.md)).
- **The caller ID has a column of its own in the CRM's lists:** "in CRM, Have callerID be a different column".
- **The box for a text message is larger and uses the room that is there:** "CRM text box is too small. Utilize space better" and "the text box is for text messaging" ([crm.md](../specs/crm.md), 14.3 and 14.14).

## Two people who save at the same moment (2026-12-31)

- **The few windows in which the later save still wins** without a word are corrected in 1.0.1; what the program can't see by itself comes with a later version of the OpenPMS API.

## A complete run first, then one round of corrections (2026-12-30)

- **A test run goes on to its end, and what is red is corrected together afterwards:** "do a complete run and let all tests fail. Then do a round of fix". It no longer stops at each failure.

## An update turns nothing on (2026-12-31)

- **What was off before an update is off after it,** also a job that is new with it: the practice turns it on.

## Crash reports in one folder of the practice (2026-12-31)

The folder for crash reports becomes a setting of the practice.

- One folder for the practice, set in Setup > Advanced Setup > Data Paths; blank for none. The report stays on each computer, and a copy goes to the folder.
- The copy leaves out what could name a patient ([crash-report-folder.md](../specs/crash-report-folder.md)).

## A setting that is a colour is picked (2026-12-31)

- **The settings that are colours (the practice's e-mails) get the colour window from the start,** not codes to type first ([api-practice-settings.md](../specs/api-practice-settings.md), 3.1).

## The old wiki comes over by a tool, and its code goes (2026-12-31)

- **What is left of the wiki's code in the program goes.**
- **Its pages are brought over into the new site by a tool.** The new site was to begin empty before ([2026-12-22](#the-new-wiki-first-answers-2026-12-22)). The old pages stay stored until the practice has seen
  them in the new site ([wiki-removal.md](../specs/wiki-removal.md)).

## L5 seen on every tooth, and L on the lower premolars (2026-12-31)

Staff had said: "L5 artwork on the toothchart, on upper teeth is not visible from the normal angle. Make the L5 artwork more obvious for both upper and lower teeth." On pictures of three ways the
owner: "What you said above sound good. Build it".

- **L5 is a wider band that reaches higher on the tooth,** on upper and lower teeth alike; no mark in the front view and no arc around the crown
  ([lingual-class-v.md, section 5](../specs/lingual-class-v.md#5-seen-on-upper-teeth-too-l5-seen-2026-12-31)).
- **On #20, 21, 28 and 29, L is an upright bar,** as on the other back teeth. Open Dental draws it as a band at the gum line there, which is what L5 looks like. This is the one surface whose drawing leaves Open Dental's chart
  on purpose.

## Perio marks that are seen, and told apart (2026-12-31)

- **The marks for bleeding, suppuration, plaque and calculus become more visible** in the Perio Chart, its print and the graphical chart: "Can you also make remarks more visible in perio chart", "I meant marks for bleeding, suppuration, plaque and calculus"
  ([perio-marks.md](../specs/perio-marks.md)). The shapes are proposed there; the exam notes stay as they are.

## The tooth chart seen from another side (2026-12-31)

Staff: "The tooth chart, changing viewing angle is done through another menu. Can it be done via dragging?" The owner, to the right mouse button for it and nothing saved: "Yes any other controls you can think of?", and to the
list of controls: "What you said above sound good. Build it".

- **The right mouse button dragged tilts and turns the teeth on the screen,** and a click of it opens the chart's menu; the left button chooses teeth as before. The wheel zooms at the pointer, and held it moves the zoomed chart.
- **One button turns the front rows to the tongue side** and back. **Normal View** shows only while the view is changed; a double-click where no tooth is does the same.
- **The next patient, and leaving the module, bring the normal view back. Nothing is saved,** and what is printed or saved as a picture is always the normal view ([tooth-chart-view.md](../specs/tooth-chart-view.md)).

## Files dropped on an open mount need Image Create (2027-01-01)

Asked whether files dropped on an open mount should need the same permission as Import and Paste (Image Create): "Yes, same permission (Recommended)".

- **Dropping files on an open mount needs the permission Image Create,** as Import, Paste and files dropped on the list of images do.

## The daycare goes; HL7 and Canadian claims come (2027-01-01)

Both for the version after 1.0.5.

- **The daycare leaves the program.** Asked whether it may be left out of the web app for good: "Yes, and remove it from Windows too". What a database stores of it stays
  ([daycare-removal.md](../specs/daycare-removal.md)).
- **HL7 messages and Canadian claims come through the OpenPMS API now:** "Do the porting for hl7 and Canada now" ([api-hl7.md](../specs/api-hl7.md),
  [legacy-claims-sending.md, LS-7](../specs/legacy-claims-sending.md)). Canada was to come later before ([2026-12-22](#legacy-open-dental-claims-is-for-sending-only-2026-12-22)).

## Canada's claims go out without the certification (2027-01-01)

- **"Write the files anyway".** Open PMS isn't certified by the Canadian Dental Association. It writes the files for the networks all the same, and says so where a Canadian connection is set up, and once when it is switched on: "Open PMS isn't
  certified by the Canadian Dental Association. Ask your network before you send." No claim asks. ITRANS 1, which was retired, stays refused.
- **The software number in each message: "The practice types it in".** It is the one that the practice's network gives it, entered in Edit Clearinghouse; without one no file is written. It takes the place of Open Dental's, which was to stay until Open
  PMS had its own certification (OS-VENDOR, above) ([canada-claims-program.md, section 5](../specs/canada-claims-program.md#5-open-choices)).

## The old Central Manager goes; a new one comes in both programs (2027-01-01)

- **The old Central Manager leaves the source,** in the version after 1.0.5. Asked "The Central Manager, which shows several offices together, isn't part of what we ship and can't work with the new server. Shall the old one leave
  the source now, and a new one be built later in the web app?": "yes" ([central-manager-removal.md](../specs/central-manager-removal.md)). It takes the place of the decision to keep it and move it to .NET 10.
- **The new one is built later in the web app and in the Windows program,** over the offices' own servers. On the two programs: "no windows app and web app need to be parity".
- **It has to have the patient transfer between offices,** made fully functional, as decided on [2026-12-22](#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22).

## Payment plans: one reckoning (2027-01-01)

A payment names an installment, and the windows read that name in several ways, so they can disagree about what is paid. The owner: "existing behavior is flawed. design it and fix it."

Decided: all money on a plan pays the oldest installment first, and the rest carries over; the server works it out in one place, and every window, statement and card charge uses it. It comes with server 1.1, the program 1.1 and the web program together.
Paying ahead: "Always ask", with or without interest. An installment that was paid for another provider: "Yes, it's paid", without a late charge; staff get a note to move the money. Design: [payment-plans-reckoning.md](../specs/payment-plans-reckoning.md).

## Images shared with the patient, and before and after (2027-01-01)

The owner: "provider can select which images or x-ray to share with patient. Those just show up in the patient portal. Provider can also create before and after. It's shown as a slider between before and after. Those can also be
shared with patient via the portal." Then: "make it as easy as possible for provider to create before and after"; "the feature need to minimal work for staff. they just take pictures. the program does all of the alignment and
processing"; "this feature need to exist in both the windows and webapp" ([share-images.md](../specs/share-images.md)).

- **A provider shares images, X-rays, mounts and before and afters with the patient,** one by one, in the patient portal. The OpenPMS API finds the two pictures of a before and after, lines them up and crops them; a person only presses
  Share. Nothing is shared without that.
- **Who may share: "Dentists and hygienists (Recommended)".** A permission of its own, Share Images With Patients; nobody has it by the update, the administrator gives it to them.
- **The patient is told: "E-mail, ticked from the start (Recommended)",** without any content, once for everything new; a text for who prefers texts.
- **The patient may save a picture: "Yes, with a Save button (Recommended)".**
- **The box "(L) Show in Patient Portal" of an image category goes.** Nothing read it. What a patient sees is decided image by image; a stored letter stays as it is.

## A practice with Open Dental can move to Open PMS (2027-01-01)

Asked "Shall I build it with all nine recommended answers?": "yes" ([move-an-existing-practice.md, section 11](../specs/move-an-existing-practice.md#11-decided-owner-2027-01-01)).

- **The practice keeps its own clearinghouse,** and the program sends by it (*Legacy Open Dental claims*).
- **It can come from Open Dental 26.2 and 25.3.48.** Any other version is updated first.
- **The old connection is kept on each computer for the way back,** readable by administrators only, for 30 days or until the next release.
- **The script that connects a computer replaces the old version without asking once more.** Open Dental stays installed until the practice removes it.
- **Saved queries come over as one text file** in a folder that only administrators can read. Open Dental's archive database doesn't come at first.
- **The Windows conversion tool isn't offered for download.** It stays as the developers' measure for the server's conversion.
- **"You can move" is said only after a first practice has moved with one of the makers beside it,** and somebody has followed the guide alone with made-up data.

## A payment typed from paper, and its ERA (2027-01-01)

An ERA came after somebody had typed the same payment from the payer's paper. Both programs proposed the whole payment on top of it, and closed an ERA whose write-offs had been typed though some of its money was on no claim. The same in
both programs, with the next version of the server:

- **Asked what the program does when a claim has such a payment already: "Ask which it is".** *Same payment* enters only what is missing, by procedure; *Additional payment* enters all of it; nothing is selected at first.
- **Asked about an ERA that pays more than was typed: "Keep it open".** It stays in the list with the difference until somebody enters the rest or marks it as finished.
- **Who enters insurance payments may bring back a deleted ERA.**

## Three things need a permission (2027-01-01)

The same in both programs, and the OpenPMS API checks it:

- **Combining employers needs the permission for combining carriers,**
- **deleting a whole screening group that for deleting sheets,**
- **and importing a health history from another office's message that of each list it writes to.** The forms that patients fill in stay open to everyone.

## Imported frequency limits count in the estimates (2027-01-01)

Limits that an eligibility answer brought into a plan were stored in a form that the estimates didn't read. Asked whether they shall count from the next version on: yes.

## The softphone's encrypted calls are off by default (2027-01-01)

"just default to off is fine." *Encrypted calls (SRTP)* starts as Off on a workstation that is set up from now on. A stored choice stays, and a settings file without one is still read as Optional, so
no workstation loses its encryption unnoticed ([crm.md](../specs/crm.md), section 4.1).

## A prescription and related drugs (2027-01-01)

A prescription is compared with the patient's allergies by names, and a name doesn't tell that amoxicillin is a penicillin. Asked which families of drugs are compared too, with a list of seven groups: "Yes, use this list. I turn on all the groups in both
programs, as listed" ([rx-allergies.md, section 3](../specs/rx-allergies.md#3-when-two-names-have-something-in-common)).

## The charts' background: soft blue-gray (2027-01-01)

"in the windows app, refresh the background color for the tooth chart and prio chat". Of three pictures with new colors: "Soft blue-gray".

- **Perio Chart:** the bands of the short rows and the skipped teeth are blue-gray on the screen (`ChartBand`, 226,233,243); the rows of numbers stay white.
- **Graphical Perio Chart:** the background on the screen is a very light blue-gray (`ChartBackground`, 238,242,248).
- **Printouts and saved pictures stay as they were:** gray bands, white background.
- **Tooth chart:** its background is each practice's own definition (Chart Graphic Colors, Main Background) and stays as the practice has it.
