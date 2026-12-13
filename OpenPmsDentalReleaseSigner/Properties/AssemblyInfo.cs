// The signer helper (UPDATE-SVC, docs/specs/update-service.md section 5.3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Open PMS - Dental release signer")]
[assembly: AssemblyDescription("Makes the office's release key and signs a release published from this computer with it.")]
[assembly: AssemblyConfiguration("")]
//AssemblyProduct, AssemblyCompany, AssemblyCopyright and AssemblyInformationalVersion come from SharedAssemblyInfo.cs in the repository root.
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: ComVisible(false)]
[assembly: Guid("6f1d2c8a-4b7e-4f3a-9c55-2e8d7a1b0c64")]
[assembly: AssemblyVersion("24.3.63.0")]
[assembly: AssemblyFileVersion("24.3.63.0")]
[assembly: InternalsVisibleTo("UpdaterServiceTests")]
