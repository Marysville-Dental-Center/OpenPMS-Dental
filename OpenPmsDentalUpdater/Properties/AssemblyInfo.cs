// The updater service (UPDATE-SVC, docs/specs/update-service.md section 6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Open PMS - Dental updater")]
[assembly: AssemblyDescription("Installs a release signed with the office's release key on this computer without an administrator.")]
[assembly: AssemblyConfiguration("")]
//AssemblyProduct, AssemblyCompany, AssemblyCopyright and AssemblyInformationalVersion come from SharedAssemblyInfo.cs in the repository root.
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: ComVisible(false)]
[assembly: Guid("b3a9e7d2-5c41-4e8f-a06b-7f2c9d18e453")]
[assembly: AssemblyVersion("24.3.63.0")]
[assembly: AssemblyFileVersion("24.3.63.0")]
[assembly: InternalsVisibleTo("UpdaterServiceTests")]
