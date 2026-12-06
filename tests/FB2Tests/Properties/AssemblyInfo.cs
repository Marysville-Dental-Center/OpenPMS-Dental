// Tests of package FB-2, staff feedback (docs/specs/fb2-chart-notes-and-claims.md and the other FB-2 designs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("FB2Tests")]
[assembly: AssemblyDescription("Tests of package FB-2: editable grid cells with multi-row selection, chart notes, claim payments, windows beside the program.")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("FB2Tests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("5b0f2c4e-9a31-4d7e-b2f6-3c8e1a7d4f20")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//The database tests share scratch databases, the business layer's global connection and the logged-on user.
[assembly: DoNotParallelize]