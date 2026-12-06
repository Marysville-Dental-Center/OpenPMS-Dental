using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: AssemblyTitle("RXIMPORTTests")]
[assembly: AssemblyDescription("Tests for Rx Setup's Import of prescription templates from a CSV file (RX-IMPORT). Synthetic data only.")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyProduct("RXIMPORTTests")]
[assembly: AssemblyCopyright("GNU AGPL v3 or later")]
[assembly: ComVisible(false)]
[assembly: Guid("07ef3966-5671-48e9-b89e-64eccbcf4993")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
//The file rules use no database or shared file: classes run in parallel. The database test class is [DoNotParallelize].
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]
