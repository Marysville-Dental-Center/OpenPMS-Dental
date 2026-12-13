// Tests of the program's own permission grants and release rows in tables of their own (package FORK-ROWS, docs/specs/fork-rows.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("FORKROWSTests")]
[assembly: AssemblyDescription("Tests of forkgrouppermission and forkreleasepart, the program's own rows out of Open Dental's tables (package FORK-ROWS).")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("FORKROWSTests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("9b9110dd-6329-4b75-a02e-650efddc11c7")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//The database tests share one scratch database, the business layer's global connection and the logged-on user.
[assembly: DoNotParallelize]
