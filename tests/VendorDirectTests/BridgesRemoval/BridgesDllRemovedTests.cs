// Tests that the prebuilt Bridges.dll stays deleted (docs/specs/vendor-direct/README.md, package Z2): no project, solution entry, source file or
// built assembly needs it or the binaries only it pulled in (Intuit, Serilog, Microsoft Graph and its closure, Dropbox.Api), every type the
// program used from it is in-repo source inside OpenPmsDentalBusiness, and the HQ provisioning leftovers and vendor logos removed with it stay gone.
// Dependencies that other kept DLLs still need (MSAL's IdentityModel.Abstractions, SSH.NET's Bcl.AsyncInterfaces) must still reach the program.
// Reads the source and the built assemblies only; nothing leaves this computer and no database is needed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;
using TestProbeHost;
using VendorDirectTests.Foundation;

namespace VendorDirectTests.BridgesRemoval {
	[TestClass]
	public class BridgesDllRemovedTests {
		///<summary>Bridges.dll and the files in "Required dlls" that only it (directly or through each other) needed. System.Text.Json and
		///System.Text.Encodings.Web, which the Graph SDK brought, came back at 10.0.14 as MSAL 4.92's own dependencies, so they are not listed.
		///</summary>
		private static readonly string[] _arrayRemovedFiles=new[] {
			"Bridges.dll",
			"Intuit.Ipp.Core.dll","Intuit.Ipp.Data.dll","Intuit.Ipp.DataService.dll","Intuit.Ipp.Diagnostics.dll","Intuit.Ipp.EntitlementService.dll",
			"Intuit.Ipp.Exception.dll","Intuit.Ipp.GlobalTaxService.dll","Intuit.Ipp.OAuth2PlatformClient.dll","Intuit.Ipp.QueryFilter.dll",
			"Intuit.Ipp.ReportService.dll","Intuit.Ipp.Retry.dll","Intuit.Ipp.Security.dll","Intuit.Ipp.Utility.dll","Intuit.Ipp.WebHooksService.dll",
			"IppDotNetSdkForQuickBooksApiV3.dll",
			"Serilog.dll","Serilog.Enrichers.Environment.dll","Serilog.Enrichers.Thread.dll","Serilog.Extensions.Logging.dll",
			"Serilog.Settings.Configuration.dll","Serilog.Sinks.AzureDocumentDB.dll","Serilog.Sinks.Console.dll","Serilog.Sinks.Debug.dll",
			"Serilog.Sinks.File.dll","Serilog.Sinks.Literate.dll","Serilog.Sinks.RollingFile.dll","Serilog.Sinks.Trace.dll","SerilogTraceListener.dll",
			"Microsoft.Azure.Documents.Client.dll","Microsoft.DotNet.PlatformAbstractions.dll",
			"Microsoft.Graph.dll","Microsoft.Graph.Core.dll","Azure.Core.dll","System.Memory.Data.dll","System.Net.Http.WinHttpHandler.dll",
			"Microsoft.IdentityModel.Tokens.dll","Microsoft.IdentityModel.Logging.dll","Microsoft.IdentityModel.Protocols.dll",
			"Microsoft.IdentityModel.Protocols.OpenIdConnect.dll","Microsoft.IdentityModel.JsonWebTokens.dll",
			"Dropbox.Api.dll" };
		///<summary>Assembly names that no built assembly of the program may reference.</summary>
		private static readonly string[] _arrayRemovedAssemblies=_arrayRemovedFiles.Select(x => Path.GetFileNameWithoutExtension(x)).ToArray();
		///<summary>The projects whose source the program is built from.</summary>
		private static readonly string[] _arraySourceProjects=new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD","CodeBase","OpenPmsDentalServer",
			"OpenPmsDentalStorage","UnitTests" };

		private static string GetRoot() {
			return FoundationLayoutTests.GetRepositoryRoot();
		}

		private static string ReadRepoFile(string relativePath) {
			return File.ReadAllText(Path.Combine(GetRoot(),relativePath));
		}

		private static bool IsBuildOutput(string relativePath) {
			return relativePath.Contains(@"\bin\") || relativePath.Contains(@"\obj\") || relativePath.Contains(@"\packages\")
				|| relativePath.StartsWith(@"\.claude\") || relativePath.StartsWith(@"\.git\");
		}

		///<summary>Every file under the root with the pattern, as paths relative to the root (leading backslash), skipping build output.</summary>
		private static List<string> GetFiles(string folder,string searchPattern) {
			string root=GetRoot();
			List<string> listFiles=new List<string>();
			//A missing project folder (renamed, say) would leave its files unchecked, so it fails instead of being skipped.
			Assert.IsTrue(Directory.Exists(folder),folder+" is missing; update the project list.");
			foreach(string file in Directory.EnumerateFiles(folder,searchPattern,SearchOption.AllDirectories)) {
				string relative=file.Substring(root.Length);
				if(!IsBuildOutput(relative)) {
					listFiles.Add(relative);
				}
			}
			return listFiles;
		}

		///<summary>The names of the assemblies the file references, read with Mono.Cecil from the metadata of a copy of its bytes, so the file stays
		///unlocked and nothing is loaded (S3a-8 of the .NET 10 move: .NET has no reflection-only load).</summary>
		private static List<string> GetReferencedAssemblyNames(string path) {
			using(MemoryStream memoryStream=new MemoryStream(File.ReadAllBytes(path)))
			using(Mono.Cecil.ModuleDefinition moduleDefinition=Mono.Cecil.ModuleDefinition.ReadModule(memoryStream)) {
				return moduleDefinition.AssemblyReferences.Select(x => x.Name).ToList();
			}
		}

		///<summary>Copies the assembly named assemblyName from folderFrom to folderTo, with every assembly it references, directly or through each
		///other, that folderFrom holds (the framework's own are not there): the files the program would load for it, from its folder.</summary>
		private static void CopyWithReferences(string folderFrom,string assemblyName,string folderTo) {
			Queue<string> queueNames=new Queue<string>();
			HashSet<string> hashSetSeen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			queueNames.Enqueue(assemblyName);
			while(queueNames.Count>0) {
				string name=queueNames.Dequeue();
				if(!hashSetSeen.Add(name)) {
					continue;
				}
				string path=Path.Combine(folderFrom,name+".dll");
				if(!File.Exists(path)) {
					continue;
				}
				File.Copy(path,Path.Combine(folderTo,name+".dll"));
				foreach(string nameReference in GetReferencedAssemblyNames(path)) {
					queueNames.Enqueue(nameReference);
				}
			}
		}

		[TestMethod]
		public void RequiredDlls_HasNoBridgesOrItsDependencies() {
			string folder=Path.Combine(GetRoot(),"Required dlls");
			List<string> listLeft=_arrayRemovedFiles.Where(x => File.Exists(Path.Combine(folder,x))).ToList();
			Assert.AreEqual(0,listLeft.Count,"Still in Required dlls: "+string.Join(", ",listLeft));
			//MSAL stays for the Microsoft 365 sign-in, with the one IdentityModel assembly it needs. Since S2-4 of the .NET 10 move the program gets
			//both from their NuGet packages (its lock file), and "Required dlls" holds no copy of them. Microsoft.Bcl.AsyncInterfaces, which SSH.NET's
			//.NET Framework build referenced, is part of .NET 10 (the package is pruned, S3b-5): no lock file names it, no copy is back.
			List<LockedPackage> listLocked=NuGetFiles.ReadLockFile(Path.Combine(GetRoot(),"OpenPmsDental","packages.lock.json"));
			foreach(string packageId in new[] { "Microsoft.Identity.Client","Microsoft.IdentityModel.Abstractions" }) {
				Assert.IsTrue(listLocked.Any(x => x.Id==packageId),"The program gets "+packageId+" (OpenPmsDental's lock file).");
				Assert.IsFalse(File.Exists(Path.Combine(folder,packageId+".dll")),"Required dlls\\"+packageId+".dll is back; the package supplies it.");
			}
			Assert.IsFalse(listLocked.Any(x => x.Id=="Microsoft.Bcl.AsyncInterfaces"),"Pruned on .NET 10.");
			Assert.IsFalse(File.Exists(Path.Combine(folder,"Microsoft.Bcl.AsyncInterfaces.dll")),"Required dlls\\Microsoft.Bcl.AsyncInterfaces.dll is back.");
			Assert.AreEqual("4.92.0",listLocked.Single(x => x.Id=="Microsoft.Identity.Client").Version);
			Assert.AreEqual("8.14.0",listLocked.Single(x => x.Id=="Microsoft.IdentityModel.Abstractions").Version);
		}

		[TestMethod]
		public void Projects_DoNotReferenceBridgesOrItsDependencies() {
			string root=GetRoot();
			//"Bridges\" alone is the in-repo bridges folder of OpenPmsDental, OpenPmsDentalBusiness and WpfControlsOD, and VBbridges.dll is a different
			//binary, so look for the Bridges assembly forms only.
			Regex regex=new Regex(@"(?<![A-Za-z])Bridges\.dll|xBridges|Include=""Bridges[,""]|Intuit\.Ipp|IppDotNetSdk|Serilog|Microsoft\.Graph|Azure\.Core|Dropbox\.Api"
				+@"|WinHttpHandler|System\.Memory\.Data|Documents\.Client|PlatformAbstractions"
				+@"|Microsoft\.IdentityModel\.(Tokens|Logging|Protocols|JsonWebTokens)",RegexOptions.IgnoreCase);
			List<string> listOffenders=new List<string>();
			foreach(string relative in GetFiles(root,"*.csproj").Concat(GetFiles(root,"*.sln")).Concat(GetFiles(root,"*.slnf"))
				.Concat(GetFiles(root,"*.targets")).Concat(GetFiles(root,"*.props")).Concat(GetFiles(root,"*.config")))
			{
				Match match=regex.Match(File.ReadAllText(Path.Combine(root,relative.TrimStart('\\'))));
				if(match.Success) {
					listOffenders.Add(relative+" ("+match.Value+")");
				}
			}
			Assert.AreEqual(0,listOffenders.Count,"Still named in: "+string.Join(", ",listOffenders));
		}

		[TestMethod]
		public void Source_HasNoUsingOfTheRemovedAssemblies() {
			string root=GetRoot();
			Regex regex=new Regex(@"^\s*(using\s+(Bridges|Intuit|Serilog|Microsoft\.Graph|Azure|Dropbox\.Api)\b|extern\s+alias\s+xBridges)",RegexOptions.Multiline);
			List<string> listOffenders=new List<string>();
			foreach(string project in _arraySourceProjects) {
				foreach(string relative in GetFiles(Path.Combine(root,project),"*.cs")) {
					if(regex.IsMatch(File.ReadAllText(Path.Combine(root,relative.TrimStart('\\'))))) {
						listOffenders.Add(relative);
					}
				}
			}
			Assert.AreEqual(0,listOffenders.Count,"Still imports a removed assembly: "+string.Join(", ",listOffenders));
		}

		[TestMethod]
		public void BusinessLayer_ReferencesNoRemovedAssembly() {
			foreach(Assembly assembly in new[] { typeof(Patient).Assembly,typeof(CodeBase.Secrets).Assembly }) {
				List<string> listReferences=assembly.GetReferencedAssemblies().Select(x => x.Name).ToList();
				foreach(string removed in _arrayRemovedAssemblies) {
					Assert.IsFalse(listReferences.Contains(removed,StringComparer.OrdinalIgnoreCase),assembly.GetName().Name+" still references "+removed);
				}
			}
		}

		[TestMethod]
		public void Program_ReferencesNoRemovedAssembly() {
			//The program's managed assembly (ProgramAssembly: OpenPmsDental.dll on .NET, where the .exe is the apphost Mono.Cecil cannot read).
			foreach(string pathRelative in new[] { ProgramAssembly.FindRelative(GetRoot(),@"OpenPmsDental\bin\Debug","OpenPmsDental"),
				@"WpfControlsOD\bin\Debug\WpfControlsOD.dll",
				@"UnitTests\bin\Debug\Unit Tests.dll" })//the managed assembly; the .exe is the apphost on .NET (S3b-5)
			{
				string path=Path.Combine(GetRoot(),pathRelative);
				if(!File.Exists(path)) {
					BuildOutput.NotBuilt(pathRelative+" is not built. Build OpenDental.Local.slnf (Debug|x86) first.");
				}
				List<string> listReferences=GetReferencedAssemblyNames(path);
				foreach(string removed in _arrayRemovedAssemblies) {
					Assert.IsFalse(listReferences.Contains(removed,StringComparer.OrdinalIgnoreCase),pathRelative+" still references "+removed);
				}
			}
		}

		[TestMethod]
		public void MsalDependency_StillReachesTheProgram() {
			//The Graph SDK's dependencies used to bring Microsoft.IdentityModel.Abstractions in. MSAL 4.92.0 asks for 8.14.0, the shipped copy; the
			//business layer references it itself, and the program must copy it and bind 8.14.0: on .NET 10 by its .deps.json, which names the package
			//at that version (until S3b-5, a binding redirect of OpenPmsDental.exe.config).
			Assert.IsTrue(typeof(Patient).Assembly.GetReferencedAssemblies().Any(x => x.Name=="Microsoft.IdentityModel.Abstractions"),
				"OpenPmsDentalBusiness should reference Microsoft.IdentityModel.Abstractions.");
			string folder=Path.Combine(GetRoot(),@"OpenPmsDental\bin\Debug");
			if(!File.Exists(Path.Combine(folder,"OpenPmsDental.exe"))) {
				BuildOutput.NotBuilt(@"OpenPmsDental\bin\Debug is not built. Build OpenDental.Local.slnf (Debug|x86) first.");
			}
			Assert.IsTrue(File.Exists(Path.Combine(folder,"Microsoft.Identity.Client.dll")));
			Assert.IsTrue(File.Exists(Path.Combine(folder,"Microsoft.IdentityModel.Abstractions.dll")),"MSAL's dependency is not copied to the program folder.");
			string deps=File.ReadAllText(Path.Combine(folder,"OpenPmsDental.deps.json"));
			StringAssert.Contains(deps,"\"Microsoft.IdentityModel.Abstractions/8.14.0\"","OpenPmsDental.deps.json binds the copy MSAL relies on.");
			Assert.AreEqual(new Version(8,14,0,0),System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(folder,"Microsoft.IdentityModel.Abstractions.dll")).Version);
		}

		[TestMethod]
		public void SshNetDependency_StillReachesTheProgram() {
			//Renci.SshNet (SSH.NET 2026.0.0) built for .NET Framework referenced Microsoft.Bcl.AsyncInterfaces 8.0.0.0, which OpenPmsDentalStorage
			//referenced itself so every host copied it, with a binding redirect to the shipped 10.0.0.15. Its net10.0 build, which the .NET 10
			//program gets, needs neither: the types are part of .NET (S3b-5), so the package is pruned and nothing references the assembly. Without
			//SSH.NET's own files SFTP A to Z storage and the TSI uploads would fail when SftpClient loads.
			string folder=Path.Combine(GetRoot(),@"OpenPmsDental\bin\Debug");
			if(!File.Exists(Path.Combine(folder,"OpenPmsDental.exe"))) {
				BuildOutput.NotBuilt(@"OpenPmsDental\bin\Debug is not built. Build OpenDental.Local.slnf (Debug|x64) first.");
			}
			Assert.IsTrue(File.Exists(Path.Combine(folder,"Renci.SshNet.dll")));
			Assert.IsFalse(GetReferencedAssemblyNames(Path.Combine(folder,"Renci.SshNet.dll")).Contains("Microsoft.Bcl.AsyncInterfaces"),
				"SSH.NET's .NET build references no Microsoft.Bcl.AsyncInterfaces.");
			Assert.IsFalse(GetReferencedAssemblyNames(Path.Combine(folder,"OpenPmsDentalStorage.dll")).Contains("Microsoft.Bcl.AsyncInterfaces"));
			StringAssert.Contains(File.ReadAllText(Path.Combine(folder,"OpenPmsDental.deps.json")),"\"SSH.NET/2026.0.0\"",
				"OpenPmsDental.deps.json binds SSH.NET's file.");
			string pathConfig=Path.Combine(folder,"OpenPmsDental.dll.config");
			//Load SftpClient the way the program does: the program's files, in a process of its own so nothing stays loaded or locked here (S3a-8 of
			//the .NET 10 move: a child process in place of a new AppDomain, which .NET cannot create). The child runs from a scratch folder that
			//holds Renci.SshNet.dll and the files of the program's folder it references, so nothing is written into the program's folder.
			string folderProbe=Path.Combine(Path.GetTempPath(),"vendordirect_sshnet_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folderProbe);
			try {
				CopyWithReferences(folder,"Renci.SshNet",folderProbe);
				using(ProbeProcess probeProcess=ProbeProcess.Start(folderProbe,File.Exists(pathConfig) ? File.ReadAllText(pathConfig) : null,
					typeof(SshNetLoadProbe),TimeSpan.FromMinutes(2)))
				{
					string error=probeProcess.Call(SshNetLoadProbe.COMMAND_LOAD_TYPE,"Renci.SshNet","Renci.SshNet.SftpClient");
					Assert.AreEqual("",error,"Renci.SshNet.SftpClient does not load from the files of "+folder+" with its config: "+error);
				}
			}
			finally {
				try {
					Directory.Delete(folderProbe,true);
				}
				catch(Exception) {
					//A file the ended child still held; the temp folder keeps it.
				}
			}
		}

		[TestMethod]
		public void Program_OutputHasNoBridgesDll() {
			string folder=Path.Combine(GetRoot(),@"OpenPmsDental\bin\Debug");
			if(!File.Exists(Path.Combine(folder,"OpenPmsDental.exe"))) {
				BuildOutput.NotBuilt(@"OpenPmsDental\bin\Debug is not built. Build OpenDental.Local.slnf (Debug|x86) first.");
			}
			//A stale copy from an older build can stay in bin until a clean, so only check that this build did not write a newer one.
			string pathBridges=Path.Combine(folder,"Bridges.dll");
			if(File.Exists(pathBridges)) {
				Assert.IsTrue(File.GetLastWriteTimeUtc(pathBridges)<File.GetLastWriteTimeUtc(Path.Combine(folder,"OpenPmsDental.exe")).AddMinutes(-1),
					@"OpenPmsDental\bin\Debug\Bridges.dll was copied by the latest build.");
			}
		}

		[TestMethod]
		public void ReplacementTypes_AreInRepoSourceInsideOpenDentBusiness() {
			Assembly assembly=typeof(Patient).Assembly;
			string[] arrayTypeNames=new[] {
				"OpenPmsDentalBusiness.Qbo.QuickBooksOnline","OpenPmsDentalBusiness.Qbo.QuickBooksOnlineToken","OpenPmsDentalBusiness.Qbo.QuickBooksOnlineAccount",
				"OpenPmsDentalBusiness.Qbo.QuickBooksOnlineClassRef","OpenPmsDentalBusiness.Qbo.QuickBooksOnlineDepositResponse",
				"OpenPmsDentalBusiness.Microsoft365.MicrosoftApiConnector","OpenPmsDentalBusiness.Microsoft365.MicrosoftTokenHelper",
				"OpenPmsDentalBusiness.USPSAddressValidationDatas","OpenPmsDentalBusiness.USPSAddressValidationResponse","OpenPmsDentalBusiness.EnumDPVConfirmation",
				"OpenPmsDentalBusiness.Bridges.CareCredit","OpenPmsDentalBusiness.Bridges.CareCreditLandingPage",
				"OpenPmsDentalBusiness.Bridges.EnumCareCreditPrefillServiceType","OpenPmsDentalBusiness.Bridges.EnumCareCreditBatch",
				"OpenPmsDentalBusiness.Bridges.CareCreditQSBatchResponse" };
			//OS-VENDOR: CareCredit+CareCreditException went with the Synchrony calls, which moved to the OpenPMS API.
			foreach(string typeName in arrayTypeNames) {
				Assert.IsNotNull(assembly.GetType(typeName),typeName+" should be in OpenPmsDentalBusiness.");
			}
			//README 3.5: never a type in a namespace called just "Bridges" (it was Bridges.dll's).
			Assert.IsFalse(assembly.GetTypes().Any(x => x.Namespace=="Bridges"),"OpenPmsDentalBusiness declares a type in the namespace Bridges.");
		}

		[TestMethod]
		public void HqProvisioningLeftovers_AreGone() {
			Assembly assembly=typeof(Patient).Assembly;
			//Sub-namespaces of the business layer's namespace, taken from a type: Bridges holds types, so the DoseSpotService check checks something.
			string nsBusiness=typeof(Patient).Namespace;
			Assert.IsTrue(assembly.GetTypes().Any(x => x.Namespace==nsBusiness+".Bridges"),"No type in "+nsBusiness+".Bridges, so the lookup is wrong.");
			Assert.IsFalse(assembly.GetTypes().Any(x => x.Namespace==nsBusiness+".DoseSpotService"),"The DoseSpot v1 SOAP proxy should have been removed.");
			Assert.IsFalse(Directory.Exists(Path.Combine(GetRoot(),@"OpenPmsDentalBusiness\Web References\DoseSpotService")));
			Assert.IsFalse(ReadRepoFile(@"OpenPmsDentalBusiness\OpenPmsDentalBusiness.csproj").Contains("DoseSpotService"));
			foreach(string file in new[] { @"OpenPmsDentalBusiness\Properties\Settings.settings",@"OpenPmsDentalBusiness\Properties\Settings.Designer.cs",
				@"OpenPmsDentalBusiness\app.config" })
			{
				Assert.IsFalse(ReadRepoFile(file).Contains("dosespot_staging_my_API"),file+" still has the DoseSpot v1 URL setting.");
			}
			Assert.IsNull(typeof(OIDInternals).GetProperty("CustomerPatNum"),"OIDInternals.CustomerPatNum asked HQ and should have been removed.");
			//RequestCustomerID went with the Customer Updates web service, whose empty interface was then deleted too (DIRECT-CERT-FOLLOWUP).
			Assert.IsNull(assembly.GetType(nsBusiness+".ICustomerUpdates"),"ICustomerUpdates (RequestCustomerID asked HQ) should have been removed.");
			string csproj=ReadRepoFile(@"OpenPmsDental\OpenPmsDental.csproj");
			foreach(string form in new[] { "FormAdvertisingPostcardsAccountSetup","FormDoseSpotAssignClinicId","FormDoseSpotAssignUserId","FormNewCropBilling",
				"FormErxAccess" })
			{
				Assert.IsFalse(csproj.Contains(form),"OpenPmsDental.csproj still lists "+form);
				Assert.IsFalse(File.Exists(Path.Combine(GetRoot(),@"OpenPmsDental\Forms\"+form+".cs")),form+".cs should have been deleted.");
			}
			string formOpenDental=ReadRepoFile(@"OpenPmsDental\Main Modules\FormOpenDental.cs");
			Assert.IsFalse(formOpenDental.Contains("new FormDoseSpotAssign"),"Old DoseSpot alerts must not open the removed forms.");
			//The stored values stay, so alert rows written before still load.
			Assert.IsTrue(Enum.IsDefined(typeof(FormType),"FormDoseSpotAssignUserId"));
			Assert.IsTrue(Enum.IsDefined(typeof(FormType),"FormDoseSpotAssignClinicId"));
		}

		[TestMethod]
		public void VendorLogosAndDropboxLicence_AreGone() {
			string resx=ReadRepoFile(@"OpenPmsDental\Properties\Resources.resx");
			string designer=ReadRepoFile(@"OpenPmsDental\Properties\Resources.Designer.cs");
			string csproj=ReadRepoFile(@"OpenPmsDental\OpenPmsDental.csproj");
			foreach(string name in new[] { "CareCredit_Button_NoTag_26x90","google_signin_","PaySimple_Button","payconnect-btn-26","payconnect_btn_26",
				"Dropbox_Api" })
			{
				Assert.IsFalse(resx.Contains(name),"Resources.resx still has "+name);
				Assert.IsFalse(designer.Contains(name),"Resources.Designer.cs still has "+name);
				Assert.IsFalse(csproj.Contains(name),"OpenPmsDental.csproj still lists "+name);
			}
			List<string> listLeft=Directory.EnumerateFiles(Path.Combine(GetRoot(),@"OpenPmsDental\Resources"))
				.Select(x => Path.GetFileName(x))
				.Where(x => Regex.IsMatch(x,@"^(CareCredit_Button|google_signin|PaySimple_Button|payconnect-btn|Dropbox_Api)",RegexOptions.IgnoreCase))
				.ToList();
			Assert.AreEqual(0,listLeft.Count,"Still in OpenPmsDental\\Resources: "+string.Join(", ",listLeft));
		}
	}

	///<summary>Runs in a child process (TestProbeHost) whose base folder holds the program's files and whose config is the program's, and loads a
	///type there the way the program would. Uses only mscorlib, so this test assembly needs none of its own references there.</summary>
	public static class SshNetLoadProbe {
		public const string COMMAND_LOAD_TYPE="LoadType";

		///<summary>The child process's handler: LoadType assemblyName typeName.</summary>
		public static string Handle(string command,string[] arrayArgs) {
			if(command==COMMAND_LOAD_TYPE) {
				return LoadType(arrayArgs[0],arrayArgs[1]);
			}
			throw new ArgumentException("Unknown command "+command);
		}

		///<summary>Loads the type and everything its signatures name from the process's folder, as the program binds its own files. Returns "" on
		///success, or the exception chain; also when the assembly came from another folder than the process's own. On .NET the probe's default
		///context knows only TestProbeHost's files, so a load by name would take the test's copy: the files of the folder load in a context of
		///their own that resolves every reference from the folder first, then from the shared framework, as the program's .deps.json does (S3b-5;
		///on the .NET Framework the folder was the application base).</summary>
		private static string LoadType(string assemblyName,string typeName) {
			try {
				string folder=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
				System.Runtime.Loader.AssemblyLoadContext assemblyLoadContext=new System.Runtime.Loader.AssemblyLoadContext("ProgramFolder");
				assemblyLoadContext.Resolving+=(context,assemblyNameReference) => {
					string path=Path.Combine(folder,assemblyNameReference.Name+".dll");
					return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
				};
				Assembly assembly=assemblyLoadContext.LoadFromAssemblyPath(Path.Combine(folder,assemblyName+".dll"));
				Type type=assembly.GetType(typeName,true);
				type.GetInterfaces();
				type.GetMethods();
				type.GetConstructors();
				string folderBase=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
				if(!string.Equals(Path.GetDirectoryName(assembly.Location),folderBase,StringComparison.OrdinalIgnoreCase)) {
					return assemblyName+" was loaded from "+assembly.Location+", not from "+folderBase+".";
				}
				return "";
			}
			catch(Exception ex) {
				return ex.ToString();
			}
		}
	}
}
