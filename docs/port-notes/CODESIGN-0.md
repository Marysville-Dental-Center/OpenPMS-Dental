# CODESIGN-0: the Direct Project built from source, and the product name and version on every own file (built)

Design: [code-signing.md](../specs/code-signing.md), risk R3, the metadata finding of section 3.6, questions Q5 and Q7, build plan
CODESIGN-0 and CODESIGN-1. Asked on 2026-12-13 "Code-signing prep that also builds reputation: which should I do now?", the owner chose
"SECURITY.md (Recommended), Build Direct from source (Recommended), Product metadata (Recommended)"
([owner-questions.md](../decisions/owner-questions.md#code-signing-through-signpath-foundation-design-now-apply-after-reputation-2026-12-13)).
`SECURITY.md` came with the owner's answers; this package does the other two. No schema change, no window changes.

## The Direct Project from source

**Source.** The Direct Project's .NET reference implementation (Direct secure messaging) is published in the project's own GitHub
repositories. The three files the program shipped, `Health.Direct.Agent.dll`, `Health.Direct.Common.dll` and
`Health.Direct.ResolverPlugins.dll`, were version 1.2.0.8 (CLR 2.0, not strong-named). `DirectProject/nhin-d`, the project's main
repository (Java and .NET), has that release as the tag `dotnet-1.2.0.8` (commit `72998e88081e4e1d31133fea66ea561c180c77ec`, 2013-12-05,
"Advancing version number to 1.2.0.8"); `DirectProject/nhin-d.net35` has the same tags, and `DirectProject/nhin-d-dotnet` starts later
(1.3.0.7, a 1.4 beta). No NuGet package of the Direct Project exists.

**How it is built: a git submodule, as PDFsharp and WeCantSpell.Hunspell** (not a native dependency of `native-dependencies.json`):
`third-party/nhin-d` pinned to the tag's commit, compiled by three project files in `third-party/build` (`Health.Direct.Common`,
`Health.Direct.Agent`, `Health.Direct.ResolverPlugins`, settings in `DirectProject.props`), in `OpenDental.sln` and
`OpenDental.Local.slnf`. Why: the business library references these assemblies, so they must build inside the solution (a native
dependency is fetched and built by a script before the .NET build); the submodule pattern already gives the offline mirror
(`.git/od-tools/mirrors/nhin-d.git`), the release's checkout check and the source archive. The repository is 297 MB with its Java code,
so the source archive takes only the folders the build compiles (`csharp/common`, `csharp/agent`, `csharp/resolverPlugin`,
`GlobalAssemblyInfo.cs`, the licence header, the authors and the README; `$SubmoduleArchivePaths` in `tools/Build-Release.ps1`),
0.5 MB instead of 184 MB, and `SOURCE-COMMITS.txt` says so.

**Licence.** BSD 3-Clause (`csharp/copyright_header.txt`, "Copyright (c) 2010, Direct Project"), which the GNU AGPL 3.0 and GPL 3.0 can
include; the notice and the licence text are in THIRD-PARTY-NOTICES.txt (Help > About > View Licenses), NOTICE names the build.

**Behaviour kept.** The version is the one shipped (1.2.0.8), so Direct messaging does not change; later releases (1.3.0.6 with a native
chain engine, the 1.4 beta with BouncyCastle) are a pin move with their own review ([third-party-source-builds.md](../develop/third-party-source-builds.md)).
The assemblies keep upstream's names, versions (1.2.0.8), attributes ("Direct Project", its copyright) and no strong name; the
informational version marks the build (`1.2.0.8+72998e88081e.open-pms-dental-source-build`) and `Source*` metadata names the tag and
commit. The public API was compared type by type and member by member with the old files (a Mono.Cecil dump): identical, except

- the five classes of the Direct configuration service's resolvers (`BundleResolver`, `BundleResolverSettings`, `BundleAnchorIndex`,
  `MultiSourceAnchorResolver`, `MultiSourceAnchorResolverSettings`), not compiled: they need upstream's `Health.Direct.Config.Client`
  (WCF), `Health.Direct.Config.Store` (LINQ to SQL) and the SMTP gateway, which were never shipped, so the old files could not load them
  on .NET 10 either; the program uses `LdapCertResolver` and its own resolvers;
- two public enums in `Health.Direct.Common`, `System.Web.Caching.CacheItemPriority` and `CacheItemRemovedReason`: .NET 10 has no
  System.Web, and upstream's cache (`common/Caching/CachingBase.cs`) uses `HttpRuntime.Cache`. `SystemWebCompat.cs` (this project's
  code) gives the part it uses, in-memory with absolute expiry, as System.Web's cache works outside ASP.NET.

Every compiled upstream file is as published; nothing in the submodule is changed. The prebuilt files left `Required dlls`, which now
holds only the QuickBooks Desktop and Schick interop assemblies (none shipped); `Build-Release.ps1` takes the three files from
`third-party\build\<project>\bin\Release` and its staging check compares them with that output, as for PDFsharp.

## The product name and version on every own file

- **`opms_sip.dll`**: `native/softphone/CMakeLists.txt` reads the release version from `SharedAssemblyInfo.cs`
  (`AssemblyInformationalVersion`) when CMake configures the shim and passes it to `opms_sip.rc` (`OPMS_PRODUCT_VERSION_*`), which
  stops with an error without it. Product version 0.3.1 (was 1.0.0.0); the file version stays the shim's 1.0.0.0.
- **Both `*.XmlSerializers.dll`**: Microsoft.XmlSerializer.Generator compiles the serializers with its own `SgenAssemblyInfo.cs`, which
  had only the versions. `Directory.Build.targets` (`ODSerializerProductInfo`, after the generator's `GenerateAssemblyVersionInfo`)
  appends the attributes of `SharedAssemblyInfo.cs`: product "Open PMS - Dental", the company, the copyright and the release version
  (was: no product name, product version 24.3.63.0). The file version stays 24.3.63.0.
- **The check.** `Build-Release.ps1`'s staging check (`Test-StagingFolder -Full`) refuses any own `.exe` or `.dll` of the allow-list
  without the product name or the release version (it checked three files before), and a test checks the built output.

RdlEngine and RdlViewer keep the RDL Project's own metadata (Q10).

## Files

- New: `third-party/nhin-d` (submodule), `third-party/build/DirectProject.props`, `third-party/build/Health.Direct.*/` (three project
  files, their lock files, `SystemWebCompat.cs`), `tests/LibraryUpdateTests/DirectSourceBuildTests.cs`, this note.
- Changed: `.gitmodules`, `OpenDental.sln`, `OpenDental.Local.slnf`, the references of `OpenPmsDental`, `OpenPmsDentalBusiness`,
  `UnitTests` and `LibraryUpdateTests` (HintPaths to ProjectReferences; the lock files of their dependants), `third-party/build/SourceBuild.props`
  and `SourceBuild.targets` (`SourceBuildUpstreamAssemblyInfo`: upstream's own assembly attributes are not written again),
  `Directory.Build.targets`, `native/softphone/CMakeLists.txt` and `opms_sip.rc`, `tools/Build-Release.ps1`, NOTICE,
  THIRD-PARTY-NOTICES.txt, the setup's information and licence pages and the program's licence text (the source archive holds the Direct
  Project too), the tests and tools that skip the submodules (`RepositoryProjectsTests`, LibSpellTests' `TestSupport`, `check_utf8.py`,
  `Draw-ImgDispGallery.ps1`).
- Removed: `Required dlls/Health.Direct.Agent.dll`, `Health.Direct.Common.dll`, `Health.Direct.ResolverPlugins.dll`.

## Tests

- `DirectSourceBuildTests` (LibraryUpdateTests): the submodule's address and pin, the tag's commit, a clean checkout, the version and
  licence of the source; the three assemblies' identity, upstream attributes, build marker and references (none to the configuration
  service, System.ServiceModel or mscorlib); what each build compiled (`SourceBuildItems.txt`) against upstream's project files, with
  only the five configuration-service files left out; no Direct file in `Required dlls` or as a HintPath; the release takes them from
  the source build; upstream's cache on the System.Web stand-in (keep, replace, remove, expire, the expiry event).
- `ReleaseFilesTests.BuiltOwnFiles_NameTheProductAndTheReleaseVersion` (ReleaseFlowTests): every own `.exe` and `.dll` of the allow-list
  in the built output has the product name and the release version.
- `SourceArchiveTests` (PdfLibraryTests): the Direct Project's compiled folders whole in the archive and nothing else of it, its line in
  `SOURCE-COMMITS.txt`, the licence texts and the Help > About entry name the pin.
- Adjusted: `RequiredDllsTests`, `ReleaseListTests` (the two known gaps of the Direct Project's references are gone), `SharpDXTaoRemovedTests`;
  PdfLibraryTests' `SourceBuildTests` and ProjectFileTests' `RepositoryProjectsTests` (ten source-build projects, the third submodule);
  the repository scans that read upstream's whole repository skip `third-party/nhin-d` as they skip nothing else of upstream's
  (BINBTests' `TestPaths.GetFiles`, `LibraryFilesTests`, NoHqTests' `AutoScaleModeScanTests`, UiRefreshTests' animated-GIF scan, VendorDirectTests' DpsPos and log4net scan,
  `RepositoryProjectsTests`, LibSpellTests).
- The Direct messaging tests (`DirectCertificateTests`, `DirectCertificatePurposeTests`, `DirectMessagingDbTests`, `SignedSendTests`)
  run unchanged against the source build.

Results (2026-12-13): `OpenDental.Local.slnf` Debug x64 with analyzers, 0 errors; Targeted (LibraryUpdateTests, LibraryBindingTests,
ProjectFileTests, ReleaseFlowTests, PdfLibraryTests, LibSpellTests, AttributionTests, BINBTests, EhrTests, UnitTests, NoHqTests) green;
`-Mode Full`, 135 assemblies: two repository scans read the new submodule (VendorDirectTests, UiRefreshTests), fixed to skip it and
both suites run again green. `check_doc_links.py`, `element_inventory.py --check`, `colour_literals.py --check`, `check_utf8.py` pass.
