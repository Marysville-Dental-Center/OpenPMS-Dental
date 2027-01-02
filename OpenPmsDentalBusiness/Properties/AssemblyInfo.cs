using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Db Information about an assembly is controlled through the following 
// set of attributes. Change these attribute values to modify the information
// associated with an assembly.
[assembly: AssemblyTitle("OpenPmsDentalBusiness")]
[assembly: AssemblyDescription("")]
[assembly: AssemblyConfiguration("")]
//AssemblyProduct, AssemblyCompany, AssemblyCopyright and AssemblyInformationalVersion come from SharedAssemblyInfo.cs in the repository root.
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

// Setting ComVisible to false makes the types in this assembly not visible 
// to COM components.  If you need to access a type in this assembly from 
// COM, set the ComVisible attribute to true on that type.
[assembly: ComVisible(false)]

// The following GUID is for the ID of the typelib if this project is exposed to COM
[assembly: Guid("c4b7fb93-d248-44a4-9148-7c3723ef0cdf")]

// The vendor-direct tests reach the email layer's test seams (fake HTTP handlers, no real waits).
[assembly: InternalsVisibleTo("VendorDirectTests")]
// The library update tests reach the email layer's test seams too (the MIME builder, the POP3 certificate check of the fake server).
[assembly: InternalsVisibleTo("LibraryUpdateTests")]
// The inventory tests reach InventoryTracking's test seam (another workstation changing procedures while materials are confirmed).
[assembly: InternalsVisibleTo("InventoryTests")]
// The EHR tests reach the value-set import's test seam (a failure while the rows are written).
[assembly: InternalsVisibleTo("EhrTests")]
// The N64-A tests reach Word's test seams (a fake Word object; Word is never started) (CLEAN-1).
[assembly: InternalsVisibleTo("N64ATests")]
// The claim tests reach the claim connections' transport seams (ClaimHandOver, WebMD, Canadian): no vendor is ever contacted (LEGACY-SEND).
[assembly: InternalsVisibleTo("BCLAIMTests")]
// The claim files of the program's own connections (tests/M2CLAIMFORMTests/ClaimFileTests.cs): Eclaims.MakeFile, which refuses a claim without its procedures.
[assembly: InternalsVisibleTo("M2CLAIMFORMTests")]
// CRASH-FOLDER: the check of the practice's folder for crash reports, with folders that are not asked.
[assembly: InternalsVisibleTo("S0FTests")]
[assembly: InternalsVisibleTo("ODOPTSTests")]
// The releases of these tests are signed by nobody or by keys of their own, whatever key the computer trusts (SignedReleasesOnly.FuncTrustedKeyOverride).
[assembly: InternalsVisibleTo("FORKROWSTests")]

// Version information for an assembly consists of the following four values:
//
//      Major Version
//      Minor Version 
//      Build Number
//      Revision
//
// You can specify all the values or you can default the Revision and Build Numbers 
// by using the '*' as shown below:
[assembly: AssemblyVersion("24.3.63.0")]
//[assembly: AssemblyFileVersion("1.0.0.0")]
