// Measures the program's waiting: database round trips, image files and work per action, on synthetic data (PERF-MEASURE).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("PerfTests")]
[assembly: AssemblyDescription("Opt-in measurements (OPMS_PERF=1) of what staff wait for: round trips, bytes, files and time per action. Synthetic data only.")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("PerfTests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("5b2f4f0c-0c0d-4c53-9d0e-6f6a0a7f1d21")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//One scratch database and one program at a time; a measurement beside another measures neither.
[assembly: DoNotParallelize]
