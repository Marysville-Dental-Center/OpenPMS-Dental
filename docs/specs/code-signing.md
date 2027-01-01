# CODESIGN: code signing through SignPath Foundation (design)

Status: design, written 2026-12-13. **Not applied for**; the preparation CODESIGN-0 (the Direct Project from source, the product name
and version on every own file) is built ([port note CODESIGN-0](../port-notes/CODESIGN-0.md)), the signing itself is not. The owner started the track ("Lets do the sign path route in
parallel. What do I need to sign up for?", then "Yes" to the design, the policy pages and draft application answers) and then decided
**"Don't apply yet. We need to build some reputation"** ([owner-questions.md](../decisions/owner-questions.md#code-signing-through-signpath-foundation-design-now-apply-after-reputation-2026-12-13)).
So this document says what the project must show and change before it applies (sections 3 and 4), how releases are signed once SignPath
approves (section 5), and what the policy pages say then (section 7). Until then the release build is unchanged and releases stay
unsigned; the [code signing policy](../code-signing-policy.md) and the [privacy statement](../privacy.md) say so.

Related: the updater service ([update-service.md](update-service.md)), whose trust moves from the office's release key to the project's
signature when signing arrives (its section 12); the release build ([release-process.md](../develop/release-process.md), "Building on
GitHub Actions").

## Contents

1. [Why sign](#1-why-sign)
2. [SignPath Foundation's conditions](#2-signpath-foundations-conditions)
3. [Eligibility audit](#3-eligibility-audit)
4. [Reputation before applying](#4-reputation-before-applying)
5. [The signing flow](#5-the-signing-flow)
6. [The updater service when signing arrives](#6-the-updater-service-when-signing-arrives)
7. [The policy pages](#7-the-policy-pages)
8. [Roles and review](#8-roles-and-review)
9. [Owner questions](#9-owner-questions)
10. [Build plan](#10-build-plan)

## 1. Why sign

- **Smart App Control blocks the unsigned build.** Windows 11 turns Smart App Control on for new computers; it blocked the program's own
  unsigned `DataConnectionBase.dll` at the first clinic run, and turning it off cannot be undone without a reset
  ([owner-questions.md](../decisions/owner-questions.md), "Code signing (needs the owner)"). A practice whose new computers have it on
  cannot run an unsigned release.
- **SmartScreen warns on the unsigned setup** (installing.md, "Workstations", step 2).
- **Updates without an administrator.** The updater service trusts the office's release key today; the project's signature replaces it
  (section 6).

SignPath Foundation gives qualifying open-source projects a free certificate issued to SignPath Foundation, and SignPath.io signs the
project's builds after checking that they came from the project's GitHub workflow.

## 2. SignPath Foundation's conditions

Source: <https://signpath.org/terms>, read on 2026-12-13 (the page is marked "Draft"). Quoted exactly where the wording matters.

| # | Condition | Words of the terms |
|---|---|---|
| C1 | Licence | "The project must use an OSI-approved Open Source license without commercial dual-licensing for all components." |
| C2 | No proprietary code | "The project may not contain any proprietary, non open-source component (especially code published by a maintainer or an affiliated person/organization). However, you may include System Libraries in signed packages." (System Libraries as in section 1 of the GPL v3.) |
| C3 | Maintained, released, documented | "The project must be actively maintained." "The project must already be released in the form that should be signed." "The project's functionality must be described on its download page or in the app store entry of the respective platform." |
| C4 | Own projects only | "The team responsible for code signing must also be the team responsible for development and maintenance, including ownership of the source code repository." |
| C5 | Own binaries only | "The team must only sign software artifacts built from their own source code." "Your team must be the maintainers of all source code files and build scripts." |
| C6 | Forks | "If you need to build your own modified version of upstream software, you may sign it with your project's certificate if" (a) "the upstream project publishes signed builds.", (b) "your project visibly uses a fork of the upstream project, e.g. using GitHub's fork feature.", (c) "the release branches you use for signing are based on upstream branches that are usually signed.", (d) "you fulfill all other obligations as required for your own project by this policy, e.g. code reviews for all changes of the upstream code base." |
| C7 | Upstream files in packages | "You may include unsigned binaries of upstream OSS projects, e.g. DLL files, in your signed packages, e.g. MSI installers." SignPath reserves "the right to require that signed packages only include signed program and library files in the future", and to require "the generation of SBOM files". |
| C8 | End users | No hacking tools; "Software must not include features that compromise the privacy or security of users and their systems."; "Software must not modify the user's system configuration without proper warnings."; installation needs uninstallation. |
| C9 | Contributors | "All team members must use multi-factor authentication for both SignPath and source code repository access (e.g. GitHub)." Roles: Authors ("trusted to modify the source code ... without additional reviews"), Reviewers ("each change proposed by people who are not committers (e.g. pull requests) must be reviewed by a team member"), Approvers ("each signing request must be approved by a team member trusted by the entire team"). |
| C10 | Website | "A code signing policy must be specified on the project's home page." The term "Code signing policy" on the home page and the download/release pages; the sentence "Free code signing provided by SignPath.io, certificate by SignPath Foundation"; the team roles and their members; a privacy policy, or "This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it", and the privacy policies of third-party components or services the application uses. |
| C11 | Artifact configuration | "All signed binaries must have metadata attributes set and enforced using file metadata restrictions": "Set all product name attributes to your project's name." "Set all product version attributes to the same value in each build." Upstream binaries "must not be signed using your subscription". |
| C12 | The system | "Binary artifacts must be built from source code in a verifiable way." "Every release needs manual approval for signing." |
| C13 | Reputation | "For executable programs that may be downloaded and executed based on our signature, we require a certain verifiable reputation." SignPath "cannot sign binaries based on source code that nobody knows." |
| C14 | Publisher | "The code signing certificate is issued to SignPath Foundation. This means that SignPath Foundation is the publisher of the OSS project." |

## 3. Eligibility audit

Evidence from the repository at `388790c09` (2026-12-13). Verdicts: **met**, **met after work** (section 10 does it), **risk** (SignPath
decides; the application says it plainly), **not met yet**.

### 3.1 C1, the licence: met, with one risk in two components

**The project's own licence.** The program is under the GNU AGPL 3.0 or later ([LICENSE](../../LICENSE)); the Open Dental code it started
from keeps the GNU GPL 2.0 or later, with its copyright notices ([NOTICE](../../NOTICE)). Both are OSI-approved.

**This is not dual licensing.** Dual licensing means the same code is offered under two alternative licences, the recipient choosing one;
"commercial dual-licensing" means one of them is a paid, non-copyleft licence (the open-core model the condition aims at). Here:

- each file has one licence: a file the project wrote is AGPL 3.0 or later; a file of Open Dental's keeps GPL 2.0 or later, the licence its
  authors gave it, which the project cannot change;
- the program as a whole is conveyed under the AGPL 3.0: GPL 2.0-or-later code may be conveyed under the GPL 3.0, and section 13 of both
  the GPL 3.0 and the AGPL 3.0 lets the two be combined in one work, the AGPL's network clause applying to the combination;
- nobody offers the program, or any part of it, under any other licence: the project sells nothing and has no contributor licence agreement
  that would let anyone relicense contributions.

So the program is under one set of free licences, as any GPL project that took in older GPL code is. The "or later" of both is a choice
between versions of the same free licences, not a commercial alternative.

**Third-party components** ([THIRD-PARTY-NOTICES.txt](../../THIRD-PARTY-NOTICES.txt)): MIT (MySqlConnector, MailKit, MimeKit, NAudio,
Newtonsoft.Json, SSH.NET, Bouncy Castle, Helix Toolkit, the .NET Community Toolkit, MSAL.NET, the .NET libraries and runtime,
WinForms.DataVisualization, Fluent UI System Icons), Apache 2.0 (Google APIs, the HL7 and AAFP stylesheets), BSD 3-Clause (the Direct
Project, the WebView2 SDK), LGPL 2.1 (the RDL Project's RdlEngine and RdlViewer, TWAINDSM.dll), MPL 1.1 / GPL 2.0+ / LGPL 2.1+ at the
user's choice (WeCantSpell.Hunspell: a choice of free licences), GPL 2.0 or later (PJSIP), AGPL 3.0 (PDFsharp and MigraDoc).

**Risk R1: two components are commercially dual-licensed by their own upstream.**

- **PDFsharp and MigraDoc:** empira publishes them under the AGPL 3.0 and "also sells a commercial license" (the notices file says so); this
  project has none and uses the AGPL (`PdfSharpLicense.SetAgplLicense`).
- **PJSIP** (linked into `opms_sip.dll`): Teluu publishes it under the GPL 2.0 or later and sells commercial licences too.

The project receives and conveys both only under their free licences. Whether "without commercial dual-licensing for all components"
excludes a project that uses a component whose upstream also sells it is for SignPath to say; the application names both and asks
(question Q3). If SignPath refuses on this ground, the choices are to replace a component (MigraDoc/PDFsharp: an MIT PDF library;
PJSIP: none of equal reach is known) or another signing route (Q11).

### 3.2 C2, no proprietary code: met, with one risk

Every file the setup installs is on one of `tools/Build-Release.ps1`'s three allow-lists, and the script fails on any other file
(release-process.md, "Building the installer"). By group:

| Group | Files | Source |
|---|---|---|
| The program's own | `OpenPmsDental.exe`/`.dll`, `OpenPmsDentalBusiness.dll`, `CodeBase.dll`, `DataConnectionBase.dll`, `WpfControlsOD.dll`, `OpenPmsDentalGraph.dll`, `OpenPmsDentalStorage.dll`, `SparksToothChart.dll`, `ODCrypt.dll`, `PasswordVaultWrapper.dll`, `ImagingDeviceManager.dll`, `ImagingCapture.dll`, `ODR.dll`, `Direct2dWrapper.dll`, `opms_sip.dll` (with PJSIP), `ServiceManager.exe`/`.dll`, `UpdateFileCopier.exe`/`.dll`, `OpenPmsDentalDbSettings.exe`/`.dll`, `Helper32\OpenPmsDentalHelper32.exe`/`.dll`, the two generated `*.XmlSerializers.dll` | This repository; each staged file must equal its project's own output |
| Built here from upstream source | PDFsharp (4 DLLs), MigraDoc (2), `WeCantSpell.Hunspell.dll`, `Health.Direct.Agent.dll`, `Health.Direct.Common.dll`, `Health.Direct.ResolverPlugins.dll` (the Direct Project 1.2.0.8, BSD 3-Clause, since CODESIGN-0) | Git submodules at their release tags, pinned by commit (third-party-source-builds.md) |
| Upstream source kept in this repository | `RdlEngine.dll`, `RdlViewer.dll` (the RDL Project, LGPL 2.1, as Open Dental carried it, ported) | `RdlEngine/`, `RdlViewer/` |
| NuGet packages | The MIT, Apache and BSD libraries above | Locked by version and content hash; byte for byte the package's file |
| .NET runtime (self-contained), x64 and x86 | Every file of the runtime packs' `RuntimeList.xml` | MIT, github.com/dotnet; signed by Microsoft |
| Setup files | `TWAINDSM.dll` x64 and x86 | LGPL 2.1; the TWAIN Working Group's release, signed by it; its source zip in every source archive |
| Microsoft Edge WebView2 SDK | `Microsoft.Web.WebView2.Core.dll`, `.WinForms.dll`, `.Wpf.dll`, `WebView2Loader.dll` | BSD 3-Clause; signed by Microsoft; **no published source** |

Not shipped: Open Dental's closed binaries and the commercial and non-redistributable files are on the script's deny-list (COM interop
generated from vendor type libraries, `PdfSharp.License.dll`, the pre-rename names). The 32-bit helper calls vendor software a practice
installs itself (QuickBooks Desktop, Schick CDR, Topaz, Guru); none of it is in the setup. The setup's optional Visual C++ download is
Microsoft's signed installer, run only when the person installing chooses it: a System Library.

**Risk R2: the WebView2 SDK's four files have no published source.** They are Microsoft's, Microsoft-signed, under a BSD licence, and are
the interface to the WebView2 Runtime, a Windows component; the application argues they are System Libraries (the GPL 3.0's definition:
a part of a major component of the operating system, used only to work with it) and lists them (Q4). The project signs none of them.

**Risk R3 (small), closed: the Direct Project's three DLLs were prebuilt.** Their source was published, but nothing showed the bytes of
`Required dlls` came from it. C7 allows unsigned upstream binaries in a signed package; the catalog of section 5.3 would vouch for their
hashes, though. CODESIGN-0 (2026-12-13, Q5) builds them from source as PDFsharp is built: the git submodule `third-party/nhin-d`
(github.com/DirectProject/nhin-d, tag `dotnet-1.2.0.8`, the version shipped), compiled by `third-party/build`, its compiled folders in the
source archive, the prebuilt copies gone ([third-party-source-builds.md](../develop/third-party-source-builds.md)). No third-party file of
the release comes from `Required dlls` any more.

### 3.3 C3, maintained, released, documented: met

- Maintained: thousands of commits since the fork, daily on `main`, a nightly build.
- Released: twelve releases on GitHub (0.0 on 2026-11-02 to 0.5.3 on 2026-12-21), each with the setup, the source archive,
  `SHA256SUMS.txt` and release notes, the setup being the form that would be signed.
- Documented: the release page carries the release notes; the project site and the README describe the program's functions.

### 3.4 C4, own projects only: met

The team that develops the program owns the repository (a GitHub organization) and runs its release workflow. Nobody else builds or
publishes it.

### 3.5 C5 and C6, own binaries and the fork conditions: risk

The repository is a GitHub fork of Open Dental's (`gh repo view` reports `isFork: true`, parent `OpenDental/opendental`), and about 80% of
the program's lines are still Open Dental's ([differences.md](../differences.md)). So SignPath will likely treat it under C6:

| Fork condition | How the project stands |
|---|---|
| (a) the upstream publishes signed builds | Believed met: Open Dental Software's setups of its releases are signed, as far as known. To confirm before applying: the signature of an Open Dental setup, a person's check on their own computer (`Get-AuthenticodeSignature`) |
| (b) visibly a fork | **Met:** GitHub's fork feature; the README, the site and NOTICE say it |
| (c) release branches based on upstream branches that are usually signed | **Met for its base:** `main` grows from the upstream branch `24_3` at "version 24.3.63.0", one of Open Dental's signed releases (`git merge-base main 24_3`); the upstream release branches `21_1` to `24_3` are kept in the repository. But `main` has 4,500 commits on top and never merges upstream again: SignPath may see an independent project rather than "a modified version" of a signed upstream build |
| (d) the project's other obligations, "e.g. code reviews for all changes of the upstream code base" | **Not met as worded:** see section 8. Changes go straight to `main`; each package gets an independent review by an AI reviewer, and the owner approves every visual change, but no second person reviews each change of Open Dental's code |

**Risk R4 (the largest): the fork's review obligation.** Section 8 and Q1.

The project signs only what it builds from its own repository (section 5.4): its own files. PDFsharp, MigraDoc, WeCantSpell.Hunspell, the
RDL Project, the Direct Project, the NuGet libraries, the runtime, WebView2 and TWAINDSM are upstream and are never signed with the
project's certificate (C7, C11).

### 3.6 C11, metadata: met after work

Measured on a local build of `main` on 2026-12-13 (the release version raised to 1.0.4 on 2027-01-01) (the attributes come from the source, so a Release build has the same). Every shipped
.NET project links [SharedAssemblyInfo.cs](../../SharedAssemblyInfo.cs) (`AssemblyProduct("Open PMS - Dental")`,
`AssemblyCompany("Open PMS - Dental contributors")`, `AssemblyInformationalVersion("1.0.4")`, the release version since 2027-01-01), which
becomes the Win32 product name and product version; `installer/OpenPmsDental.iss` and `Direct2dWrapper`'s resource script carry the same
by hand. The two rows in bold were fixed by CODESIGN-0 (2026-12-13, Q7).

| File | Product name | Product version | File version | Change |
|---|---|---|---|---|
| `OpenPmsDental.exe`/`.dll`, `OpenPmsDentalBusiness.dll`, `CodeBase.dll`, `DataConnectionBase.dll`, `ImagingCapture.dll`, `ImagingDeviceManager.dll`, `ODCrypt.dll`, `OpenPmsDentalDbSettings.exe`/`.dll`, `Direct2dWrapper.dll` | Open PMS - Dental | 0.5.1 | 24.3.63.0 | none |
| `OpenPmsDentalGraph.dll` (16.1.1.0), `SparksToothChart.dll` (4.7.1.0), `ODR.dll` (4.6.1.0), `ServiceManager.exe`/`.dll` (15.4.1.0), `UpdateFileCopier.exe`/`.dll` (13.1.0.0), `OpenPmsDentalStorage.dll`, `PasswordVaultWrapper.dll`, `WpfControlsOD.dll`, `Helper32\OpenPmsDentalHelper32.exe`/`.dll` (1.0.0.0) | Open PMS - Dental | 0.5.1 | as shown | none: SignPath restricts the product name and product version, not the file version |
| `opms_sip.dll` | Open PMS - Dental | was **1.0.0.0** | 1.0.0.0 | done: **the release version**, from `SharedAssemblyInfo.cs` when CMake configures the shim (`native/softphone/CMakeLists.txt`) |
| `OpenPmsDental.XmlSerializers.dll`, `OpenPmsDentalBusiness.XmlSerializers.dll` | was **(none)** | was **24.3.63.0** | 24.3.63.0 | done: **product name, company, copyright and release version**, the attributes of `SharedAssemblyInfo.cs` added to the generator's `SgenAssemblyInfo.cs` (`Directory.Build.targets`, `ODSerializerProductInfo`) |
| `OpenPmsDental-<version>-Setup.exe` | Open PMS - Dental | 1.0.4 (text), 1.0.4.0 (binary) | 1.0.0.0 | none, if SignPath reads the text version; else the binary one becomes the restriction's value (checked with the test certificate, CODESIGN-3) |
| `RdlEngine.dll`, `RdlViewer.dll` | RDL Project | 2.9.3.0 | 2.9.3.0 | none: upstream, not signed (Q6) |

Pinned since CODESIGN-0: `ReleaseFilesTests.BuiltOwnFiles_NameTheProductAndTheReleaseVersion` checks that every own `.exe` and `.dll` of
the program's allow-list in the built output has the product name "Open PMS - Dental" and the release version, and a release's staging
check (`Build-Release.ps1`, `Test-StagingFolder -Full`) refuses a file without them.
The release version is one value per build already: `Build-Release.ps1` stops when `SharedAssemblyInfo.cs` and the setup's `AppVersion`
differ.

### 3.7 C8, end users: met; two notices to check

- No hacking tools; nothing that scans for vulnerabilities.
- Privacy: section 7.2 and the [privacy statement](../privacy.md). Nothing phones home (`NoHqTests`, `tools/Test-NoHqHosts.ps1`); every
  vendor integration is off until the practice turns it on (decoupling-plan.md, rule 6).
- System changes: the setup installs `TWAINDSM.dll` into the system folders, adds a Windows Defender Firewall rule for the softphone and
  registers an Event Log source. installing.md describes all three; **to check before applying:** that the setup's own information page
  names them too, since that is what the person installing sees (CODESIGN-4).
- Uninstall: the setup installs an uninstaller; it removes the program folder and leaves the database.

### 3.8 C9, contributors: not met yet

MFA: GitHub can require two-factor authentication for every member of the organization (Settings > Authentication security); to turn on
and check before applying (section 4). Roles: section 8.

### 3.9 C10, the website: met after work at application time

The [code signing policy](../code-signing-policy.md) and the [privacy statement](../privacy.md) exist from 2026-12-13, linked from the
site's home page, the README and the release notes, saying what is true today: releases are not signed. The SignPath sentence and the
roles are added only when the project applies (section 7.3).

### 3.10 C13, reputation: not met yet

On 2026-12-13: the repository is two months old; one star, no forks, no issues or discussions from outside; the seven releases' setups
were downloaded 25 times in all. That is not "a certain verifiable reputation". Section 4 lists what builds it.

### 3.11 The risks, in order

| # | Risk | Weight | What answers it |
|---|---|---|---|
| R4 | The fork's review obligation (C6 d): no second person reviews each change | High | Q1; section 8 |
| R5 | Reputation (C13) | High, by time | Section 4; the owner applies when its checks pass |
| R6 | SignPath may read the project as a modified upstream build (C6 c) rather than the project's own | Medium | The application says what the project is: 4,500 commits on a signed upstream release, its own tests, rebuilt closed parts |
| R1 | Components commercially dual-licensed by their upstream (PDFsharp/MigraDoc, PJSIP) | Medium | Q3: disclose and ask |
| R2 | The WebView2 SDK without published source | Low to medium | Q4: System Library argument |
| R7 | A catalog signed with the project's certificate that lists upstream files (section 5.3) | Medium | Q6: ask SignPath before relying on it |
| R3 | The Direct Project's DLLs prebuilt | Closed | CODESIGN-0 built them from source (2026-12-13) |
| R8 | Future conditions: only signed files in packages, SBOM (C7) | Low now | Upstream files stay unsigned; an SBOM can come from the lock files and allow-lists if asked |

## 4. Reputation before applying

The owner: "Don't apply yet. We need to build some reputation". Reputation here means facts a stranger can check, built by doing the
project's work in the open. **Nothing artificial:** no bought or exchanged stars, no extra accounts, no activity made to look busy, no
invented users or practices.

| # | Step | Check (the project is ready when every row passes) |
|---|---|---|
| P1 | Regular tagged releases with release notes | At least three more releases after 0.3.1, each tagged on `main`, built by `release-build.yml` from the tag, with notes on the release page, over at least three months (`gh release list`). So far three: 0.4 (2026-12-13), 0.5 (2026-12-19) and 0.5.1 (2026-12-19) |
| P2 | Attested builds | Every release from the first after UPDATE-SVC's attestation step, 0.4 (2026-12-13), carries a GitHub build attestation that `gh attestation verify` accepts (update-service.md, section 7) |
| P3 | The project site and documents | The site is current at each release (its status section, the release links); the how-to guides cover every user-facing feature; `check_doc_links.py` passes |
| P4 | Issues and discussions | Issues and Discussions are open (they are); questions and problems from people outside the team are answered there, in public; the count is what it is |
| P5 | Users | Practices or people who use or test the program and are willing to say so in public (an issue, a discussion, a link). None is listed until it exists |
| P6 | The code signing policy page in place | The [code signing policy](../code-signing-policy.md) and [privacy statement](../privacy.md) linked from the home page, README and release pages (done 2026-12-13) |
| P7 | A security policy | [`SECURITY.md`](../../SECURITY.md) at the repository root (done 2026-12-13), with GitHub's private vulnerability reporting turned on (Settings > Code security; the owner turns it on) (Q9) |
| P8 | A stable public download page | The GitHub Releases page, linked from the site's home page as the download, with every release's setup, source archive, `SHA256SUMS.txt` and notes; no release removed |
| P9 | Contributors secured | The organization requires two-factor authentication; every member has it |
| P10 | The fork's review | Q1 answered and the answer in practice for at least one release (section 8) |
| P11 | Eligibility fixes done | CODESIGN-0 built (the Direct Project from source; product name and version on every file the project would sign): done 2026-12-13 |

When P1 to P11 pass, the lead brings the owner the draft application, updated with the facts of that day; the owner decides and applies.

## 5. The signing flow

Built only after SignPath approves the project (section 10). Until then `release-build.yml` builds unsigned, as today.

### 5.1 Overview

```text
build job (unchanged build, + catalog)
  -> artifact "to-sign": the staging folder's own PE files and OpenPmsDental.cat
sign job (environment "signing", tags v* only, never nightly)
  -> SignPath request 1 (artifact configuration "program-files"): the project's own exe/dll and the catalog
  -> the approver approves in SignPath; the signed files come back
  -> checks: each signature, each file in the catalog
  -> the setup compiled from the signed staging folder
  -> SignPath request 2 (artifact configuration "setup"): OpenPmsDental-<version>-Setup.exe
  -> the approver approves; the signed setup comes back
  -> SHA256SUMS.txt written over the signed files; the build attestation over the signed files
  -> artifact "OpenPmsDental-signed-<label>"
```

Two signing requests per release, because Inno Setup packs the files and SignPath cannot sign inside an Inno Setup executable: the
program's files must be signed before the setup is compiled. The approver approves both, about ten minutes apart (Q8).

### 5.2 SignPath's side

Set up by the owner after approval, in SignPath's web interface; nothing of it in the repository but the artifact configurations.

- **Trusted build system:** SignPath's predefined "GitHub.com", linked to the project; the SignPath GitHub App installed on this
  repository (read access, for the audit).
- **Signing policies:** `test-signing` (SignPath's test certificate, no approval; to run the whole flow before the first real release) and
  `release-signing` (SignPath Foundation's certificate, manual approval by an Approver, C12).
- **Policies on `release-signing`:** `github-build-policies`: `runners.required_github_hosted: true`, `disallow_reruns: true`. No
  `github-scm-policies` rule set requiring pull requests: the project works on `main` without them (section 8).
- **A CI user** in SignPath with the Submitter role on this project only; its API token is the one secret (5.7).

### 5.3 The catalog

`Build-Release.ps1` makes `OpenPmsDental.cat`, a Windows catalog of every file of the staging folder, the `Helper32\` folder included
(`New-FileCatalog -CatalogVersion 2`, SHA-256), and stages it in the program folder (it goes on the allow-list as an own file).

- **Why:** the updater service checks a release by its catalog (update-service.md, section 12), and one signed catalog covers the files
  the project does not sign (upstream, runtime, data files).
- **Made before signing.** For a PE file a catalog holds its Authenticode hash, which leaves out the embedded signature, so signing the
  program's files afterwards does not change their entries. **To prove in CODESIGN-2** with a test certificate: catalog, sign, then
  `Test-FileCatalog` still passes.
- **It checks SignPath's work:** after request 1, every returned file must be valid against the catalog made from the build, so a file
  that came back other than it went out (beyond its signature) fails the run.
- **Risk R7:** the catalog is signed with the project's certificate and lists upstream files. C7 allows unsigned upstream files inside a
  signed package; a catalog is the same idea, but SignPath has not said so: the application asks (Q6).
- **Smart App Control:** the program's own files are signed directly. Whether the unsigned upstream DLLs then load under Smart App Control
  is checked on a test computer with it on (CODESIGN-5); if they do not, the setup can add the catalog to Windows' catalog store (a system
  change the setup must announce, C8), which makes Windows treat every listed file as signed (Q6).

### 5.4 The artifact configurations

Committed in `.signpath/artifact-configurations/` and reviewed like code; the same text is set in the SignPath project (SignPath keeps the
active copy; when one changes, the approver updates SignPath and checks the two match). The program's files are listed by name, never by
wildcard, so a new file is never signed by accident; a release-flow test compares the list with `Build-Release.ps1`'s own PE files.

`program-files.xml` (request 1; the GitHub artifact is a zip):

```xml
<artifact-configuration xmlns="http://signpath.io/artifact-configuration/v1">
  <parameters>
    <parameter name="version" required="true"/>
  </parameters>
  <zip-file>
    <pe-file-set product-name="Open PMS - Dental" product-version="${version}">
      <include path="OpenPmsDental.exe"/>
      <include path="OpenPmsDental.dll"/>
      <include path="OpenPmsDentalBusiness.dll"/>
      <!-- ... every own PE file of Build-Release.ps1's $OwnFiles, by name ... -->
      <include path="Helper32/OpenPmsDentalHelper32.exe"/>
      <include path="Helper32/OpenPmsDentalHelper32.dll"/>
      <for-each>
        <authenticode-sign/>
      </for-each>
    </pe-file-set>
    <catalog-file path="OpenPmsDental.cat">
      <authenticode-sign/>
    </catalog-file>
  </zip-file>
</artifact-configuration>
```

`setup.xml` (request 2):

```xml
<artifact-configuration xmlns="http://signpath.io/artifact-configuration/v1">
  <parameters>
    <parameter name="version" required="true"/>
  </parameters>
  <zip-file>
    <pe-file path="OpenPmsDental-${version}-Setup.exe" product-name="Open PMS - Dental" product-version="${version}">
      <authenticode-sign/>
    </pe-file>
  </zip-file>
</artifact-configuration>
```

The element names and the metadata attributes are from SignPath's reference (docs.signpath.io, "Artifact configuration"); CODESIGN-3
runs both against the test certificate before the first release.

### 5.5 The workflow

`release-build.yml` (described here only; the UPDATE-SVC track is changing it now, and CODESIGN-3 builds this on top of its attestation step):

- **`build` job:** as today, plus the catalog; it uploads the unsigned artifact as today and, for a release, a second artifact `to-sign`
  with the own PE files and the catalog (paths as in the staging folder), exposing its `artifact-id`.
- **`sign` job:** `needs: build`; `if: ${{ !inputs.nightly && startsWith(github.ref, 'refs/tags/v') }}`; `environment: signing`;
  `runs-on: windows-2025-vs2026`; permissions `contents: read`, `id-token: write`, `attestations: write`. Steps:
  1. `signpath/github-action-submit-signing-request` pinned by commit, **v3.2, `a2c5b60d9c75f073142b653c354b632eedce097b`** (the newest
     release tag on 2026-12-13, 2026-11-20), with `organization-id`, `project-slug`, `signing-policy-slug: release-signing`,
     `artifact-configuration-slug: program-files`, `github-artifact-id` from the build job, `parameters: version: "<version>"`,
     `wait-for-completion: true` and `output-artifact-directory`. A job on GitHub's runners ends after at most six hours, so the wait
     (`wait-for-completion-timeout-in-seconds`) and the job's `timeout-minutes` give the approver a fixed window, for example two hours
     per request; the approver approves while the run waits (5.6).
  2. The checks: every returned PE file has a valid Authenticode signature by the expected certificate (SignPath Foundation's subject and
     thumbprint, kept in the workflow); `Test-FileCatalog` of the staging folder with the signed files against the signed catalog passes.
  3. The unsigned artifact's staging folder with the signed files put in; Inno Setup compiles the setup from it (`Build-Release.ps1`
     gains a mode that only compiles and checks the setup from a given staging folder, CODESIGN-2).
  4. Upload the setup as an artifact; the second signing request (`setup`), as step 1.
  5. `SHA256SUMS.txt` written over the signed setup, the source archive and the signed staging files (`Build-Release.ps1` writes it
     today before the setup exists; the mode of CODESIGN-2 writes it last). The build id (`ForkReleases.ComputeBuildId`) is computed over
     the signed files as well, since those are what computers install.
  6. The build attestation (UPDATE-SVC's step, `actions/attest`) over the signed setup, the source archive, `SHA256SUMS.txt` and the
     signed `OpenPmsDental.cat`, so the attestation covers the files people install.
  7. Upload `OpenPmsDental-signed-<label>`: what the release page gets.
- **Nightly stays unsigned:** `nightly.yml` calls the workflow with `nightly: true`, so the `sign` job never runs; a nightly is a test
  build and never asks the approver.

### 5.6 Approval

The approver gets SignPath's notice of each request, checks that it is the release just tagged (the workflow run, the tag, the commit
on `main`) and that the release's changes to the build files were reviewed (section 8), and approves. A request nobody approves fails the
run when the timeout ends; a new run starts over.

### 5.7 The token

- **One secret, `SIGNPATH_API_TOKEN`:** the CI user's API token, an **environment secret of the GitHub environment `signing`**, never in
  the repository and never a repository-wide secret. `organization-id` and `project-slug` are not secrets and stay in the workflow.
- **Environment `signing`:** deployment branches and tags: "Selected" with the tag rule `v*` only; a tag ruleset lets only the
  organization's owners create or move `v*` tags. A required reviewer on the environment is possible but repeats SignPath's approval (Q8).
- **Fork pull requests never get it:** the workflow has no `pull_request` or `pull_request_target` trigger (only `workflow_dispatch` and
  `workflow_call`); GitHub gives no secrets to workflows run for a fork's pull request; and an environment secret reaches only a job that
  names the environment and passes its rules, which only a `v*` tag of this repository does.
- **If the token leaks:** it can only submit requests for this project, and every request still needs an Approver; the owner revokes it in
  SignPath and sets a new one.

### 5.8 What does not change

The source archive and its Corresponding Source duties; the SHA-256 check people do today; the build from source on GitHub's runner with
the pinned tools; the setup's own check that a downloaded Visual C++ installer is signed by Microsoft.

## 6. The updater service when signing arrives

[update-service.md](update-service.md), section 12, is the design; in short: the service gets `ProjectSignatureTrust` behind
`IReleaseTrust`, which checks `OpenPmsDental.cat`'s signature and that every file of the release is in it; **the office's release key is
retired** (Create Release Key, the signer helper, the signature row and the release key row go); **the downgrade rule stays** (a known
newer build only). This design adds two facts for it: the catalog is the one of section 5.3, and the certificate the updater trusts is
SignPath Foundation's (its subject and the certificate's key, fixed in the updater's code when CODESIGN builds).

## 7. The policy pages

### 7.1 Today

- [docs/code-signing-policy.md](../code-signing-policy.md) and `site/code-signing-policy.html`: releases are not code-signed; how to check
  a download with `SHA256SUMS.txt`, and with a build attestation once releases carry one; where releases are built.
- [docs/privacy.md](../privacy.md) and `site/privacy.html`: the program's privacy statement (7.2), and a note that the project site counts
  visits with Google Analytics while the program does not.
- Linked from the site's home page (footer and the status section), the README, the documents' index and the release notes, so the
  release pages carry them.

### 7.2 The privacy statement, checked

The statement says the program sends nothing to anyone the practice did not choose. Checked against:

- **No vendor server of its own:** Open Dental's HQ services are stand-ins that never connect (`NoHqTests`), and no code names Open Dental's
  hosts (`tools/Test-NoHqHosts.ps1`). Crash reports are files on the computer (`%LOCALAPPDATA%\OpenPMS-Dental\CrashReports`),
  with a copy in a folder of the practice when it names one ([crash-report-folder.md](crash-report-folder.md)).
- **The practice's own systems:** the database server, the update server (a computer of the practice), the OpenPMS API (the practice's
  own server, only when an address is set), the Middle Tier and the softphone's phone system are the practice's.
- **Integrations off until turned on:** every vendor link (clearinghouses, eRx, card processors, e-mail providers, payer and vendor
  services) is a program link that ships disabled (decoupling-plan.md rule 6; [vendor-direct/README.md](vendor-direct/README.md)); when
  turned on, it sends what that service needs, straight to that vendor, under the vendor's privacy policy.
- **Third-party components:** the Microsoft Edge WebView2 Runtime, a Windows component, shows web pages in some windows when a user opens
  them; Microsoft's privacy statement covers it. The setup downloads Microsoft's Visual C++ installer only when the person installing
  chooses that.

So the SignPath sentence ("This program will not transfer any information to other networked systems unless specifically requested by
the user or the person installing or operating it") is true of the program; the page keeps the longer statement with the integrations.

### 7.3 At application time

When the owner applies, the two pages gain (and nothing claims it before):

- on the code signing policy page and the site's home page, as SignPath asks: "Free code signing provided by SignPath.io, certificate by
  SignPath Foundation", with links to <https://signpath.io> and <https://signpath.org>;
- the roles, from section 8:
  - "Committers and reviewers: <to be filled by the owner>" (the organization's members team, linked);
  - "Approvers: <to be filled by the owner>" (the organization's owners, linked);
- the sentence that the certificate is issued to SignPath Foundation, which Windows shows as the publisher;
- the release pages' "Code signing policy" link (already there from 7.1).

Once SignPath approves and the first signed release is out, the pages say releases are signed, from which version.

## 8. Roles and review

**Who.** The repository's history has two human authors on `main` since the fork; the GitHub organization's member list is not readable
offline. The roles, with names only the owner fills in:

| Role (C9) | Who | Members |
|---|---|---|
| Authors (committers) | People with write access to the repository | <to be filled by the owner> |
| Reviewers | Team members who review changes from people who are not committers | <to be filled by the owner> |
| Approvers | Who approves each signing request | <to be filled by the owner> (recommended: the owner) |

**How the project works today.** Committers work directly on `main`, with no pull requests (the organization's rule). Most changes are
written by AI coding assistants working for a committer, in that committer's account: the commit is the committer's, and the committer is
responsible for it. Each package gets a design, its own tests, a full build and the test suites, and an independent review by a separate AI
reviewer before it reaches `main`; the owner approves each visual change from its before and after pictures.

**What holds and what does not.**

- "Each change proposed by people who are not committers ... must be reviewed by a team member" (C9): **holds.** The project has taken no
  outside contributions; a pull request from outside would be reviewed by a committer before anything of it reaches `main`. An AI
  assistant is not a separate contributor: its changes are its committer's.
- "Code reviews for all changes of the upstream code base" (C6 d, the fork condition): **does not hold as worded.** No second person
  reviews each change to Open Dental's code. An AI review is independent of the author's session but is not a team member's review in
  SignPath's sense, and the application must not present it as one.

**Options** (Q1):

1. **The approver reviews at each release (recommended).** Before approving a signing request, the approver reviews the release's changes
   to the build files (the workflows, `tools/Build-Release.ps1`, `tools/Build-Softphone.ps1`, `installer/`, the lock files, the
   submodule and native dependency pins, `.signpath/`), which SignPath says need "special attention", and the list of packages with their
   AI reviews; the application states this as the review of record, says plainly that changes are AI-assisted and reviewed by an AI
   reviewer, and lets SignPath decide.
2. **A second person reviews every change.** Meets C6 d as worded; with the project's pace, a large standing load on a person.
3. **Pull requests with a required human review.** Also meets it, but replaces the organization's rule of working on `main` without pull
   requests; the owner's call.

## 9. Owner questions

| # | Question | Recommendation |
|---|---|---|
| Q1 | How does the project meet the fork condition "code reviews for all changes of the upstream code base" (section 8)? | Option 1: the approver's review of the build files and the package list at each release, stated plainly in the application with the AI-assisted workflow; SignPath decides. **Decided 2026-12-13:** "State it, approver reviews (Recommended)" |
| Q2 | Who are the members of each role, and who approves? | The owner as Approver; the organization's members with write access as Committers and reviewers; the organization requires two-factor authentication first (P9) |
| Q3 | PDFsharp/MigraDoc and PJSIP are also sold commercially by their upstream: disclose and ask SignPath, or replace them first? | Disclose and ask in the application; replace only if SignPath requires it |
| Q4 | The WebView2 SDK's four Microsoft files have no published source: list them as System Libraries? | Yes: list them, unsigned by the project, with the argument of section 3.2 |
| Q5 | Build the Direct Project's three DLLs from source (a submodule, as PDFsharp), so no prebuilt third-party file ships? | Yes, before applying (CODESIGN-0), if its repository has the source of the version shipped. **Decided 2026-12-13:** "Build Direct from source (Recommended)"; built (its repository has the tag `dotnet-1.2.0.8`) |
| Q6 | Sign a catalog that lists every installed file, upstream ones included; and, if Smart App Control still blocks unsigned upstream DLLs, add the catalog to Windows' catalog store at setup? | Ask SignPath about the catalog in the application; add it to the store only if the test of CODESIGN-5 shows it is needed, with a notice in the setup |
| Q7 | The two generated `*.XmlSerializers.dll` files: give them the product name and version and sign them, or leave them unsigned? | Give them the metadata and sign them: they are the project's own code. **Decided 2026-12-13:** "Product metadata (Recommended)"; the metadata is built (CODESIGN-0), the signing comes with CODESIGN-3 |
| Q8 | Two approvals per release (the program's files, then the setup); and a GitHub environment reviewer on top? | Two SignPath approvals; no environment reviewer (the `v*` tag rule and the tag ruleset protect the token) |
| Q9 | Add `SECURITY.md` and turn on private vulnerability reporting? | Yes, now: it is part of the project's reputation (P7) and costs nothing. **Decided 2026-12-13:** "SECURITY.md (Recommended)"; the file is in place |
| Q10 | The RDL Project's `RdlEngine.dll` and `RdlViewer.dll` (LGPL, upstream code kept in this repository): keep them as upstream files, unsigned? | Yes: keep their own metadata and leave them unsigned |
| Q11 | If SignPath declines: Microsoft's Artifact Signing (paid, identity-validated; the certificate names the organization) instead? | Decide then; nothing to do now |

## 10. Build plan

Packages, in order. CODESIGN-0 and CODESIGN-1 are worth doing before applying (P11); the rest only after SignPath approves. Both are
done: CODESIGN-0 was built on 2026-12-13 with CODESIGN-1's metadata in it, and `SECURITY.md` came with the owner's answers.

| Package | What | Tests |
|---|---|---|
| CODESIGN-0 (done) | The Direct Project built from source: a submodule at the release tag of the shipped version, built by `third-party/build`, its source in the source archive, its prebuilt copies gone from `Required dlls`; and CODESIGN-1's metadata | The staging check as for PDFsharp; `SourceArchiveTests`; `DirectSourceBuildTests`; `BuiltOwnFiles_NameTheProductAndTheReleaseVersion` |
| CODESIGN-1 (done) | Metadata (built in CODESIGN-0): `opms_sip.rc` takes the release version from `SharedAssemblyInfo.cs` at build time; the XmlSerializers files get the product name and version (Q7); `SECURITY.md` (Q9) | A release-flow test: every own PE file of the allow-list has product name "Open PMS - Dental" and the release version |
| CODESIGN-2 | `Build-Release.ps1`: the catalog `OpenPmsDental.cat` on the allow-list and in the staging folder; a mode that compiles and checks the setup from a given staging folder; `SHA256SUMS.txt` and the build id over the final files | `InstallerTests` with the new mode; a catalog test with a test certificate (catalog, sign, `Test-FileCatalog` passes) |
| CODESIGN-3 | `release-build.yml`: the `to-sign` artifact and the `sign` job (5.5); `.signpath/artifact-configurations/`; the environment `signing` and its secret (the owner sets them); a full run with `test-signing` | A release-flow test that the artifact configuration lists exactly the own PE files; a test-signed run on a trial tag |
| CODESIGN-4 | The policy pages and the home page (7.3); the setup's information page names its system changes (3.7); the release process and installing documents | `check_doc_links.py`; `InstallerTests` for the setup pages |
| CODESIGN-5 | The first signed release; a check on a test computer with Smart App Control on (the program starts, every window that loads an upstream DLL opens); Q6's store if needed | Launch checks, a person's run |
| UPDATE-SVC §12 | `ProjectSignatureTrust` in the updater; the office key retired | As update-service.md section 12 |

Each package gets its port note in `docs/port-notes/` linking this design.
