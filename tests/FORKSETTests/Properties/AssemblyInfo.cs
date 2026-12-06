// Tests of the program's own settings table (package FORKSET, docs/specs/fork-settings-table.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("FORKSETTests")]
[assembly: AssemblyDescription("Tests of the program's own settings table forksetting and the CRM's refresh settings in it (package FORKSET).")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("FORKSETTests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("ccfc6608-fcef-43e8-9496-1578c0e11d4b")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//The database tests share one scratch database, the business layer's global connection and the logged-on user.
[assembly: DoNotParallelize]
