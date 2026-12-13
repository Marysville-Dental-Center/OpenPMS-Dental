// Tests of the updater service and the release signer helper (package UPDATE-SVC, docs/specs/update-service.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("UpdaterServiceTests")]
[assembly: AssemblyDescription("Tests of the updater service, its pipe, its install and trust steps, and the release signer helper (package UPDATE-SVC).")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("UpdaterServiceTests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("c2e7a913-58d4-4b0f-9e61-3a8d5f20b7c4")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//Temporary folders, test pipes and a user key of a test name: one test at a time.
[assembly: DoNotParallelize]
