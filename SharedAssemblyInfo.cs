// The product identity shared by every assembly that ships with Open PMS - Dental (package REL-FILES, docs/port-notes/REL-FILES.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;

//Linked into each shipped project as Properties\SharedAssemblyInfo.cs (<Compile Include="..\SharedAssemblyInfo.cs">). The project's own
//Properties\AssemblyInfo.cs keeps its title, description and version numbers, and must not repeat the attributes below.
//
//Never put AssemblyVersion or AssemblyFileVersion here. AssemblyVersion stays on each project's own line: 24.3.63.0 for OpenPmsDental.exe and
//OpenPmsDentalBusiness.dll is the compatibility version (ForkVersions.CompatVersion) that startup and the database version checks compare, and
//OpenPmsDental.exe's Win32 file version follows it (tests/ReleaseFlowTests/VersionSourceTests.cs).

[assembly: AssemblyProduct("Open PMS - Dental")]
[assembly: AssemblyCompany("Open PMS - Dental contributors")]
//The program's copyright, then Open Dental's, which the GPL requires to be kept, then the licenses: the GNU AGPL v3 or later for the
//program, the GNU GPL v2 or later for the portions from Open Dental (the full notices are in NOTICE).
[assembly: AssemblyCopyright("Copyright (C) 2026 and later years, Open PMS - Dental contributors. Portions copyright (C) 2003 and later years, "
	+"Jordan Sparks, D.M.D., Open Dental Software, Inc. and contributors. GNU AGPL v3 or later; the portions: GNU GPL v2 or later.")]
//The release (product) version of the program: our own scheme, shown in About (Application.ProductVersion) and written to release manifests.
//It is never compared with Open Dental version numbers; code that sends or compares a version uses ForkVersions.CompatVersion instead.
//See docs/develop/release-process.md.
[assembly: AssemblyInformationalVersion("0.2.1")]
