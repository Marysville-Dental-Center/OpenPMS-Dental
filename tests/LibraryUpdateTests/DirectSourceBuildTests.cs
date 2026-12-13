// CODESIGN-0 (docs/port-notes/CODESIGN-0.md; docs/specs/code-signing.md, risk R3 and owner question Q5): the Direct Project's three libraries
// are built from their source, no longer prebuilt files of "Required dlls". The git submodule third-party\nhin-d (GitHub, tag dotnet-1.2.0.8,
// the version the program shipped) is compiled by third-party\build\Health.Direct.*: the files upstream's project files compile, without the
// two resolvers of the Direct configuration service, with upstream's own assembly attributes and a marked build; System.Web's cache, which
// .NET 10 does not have, comes from SystemWebCompat.cs and works as on the .NET Framework outside ASP.NET. The Direct messaging itself is tested
// in DirectCertificateTests, DirectCertificatePurposeTests and DirectMessagingDbTests. Reads files, git and assembly metadata; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Health.Direct.Common.Caching;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LibraryUpdateTests {
	[TestClass]
	public class DirectSourceBuildTests {
		private const string SUBMODULE_PATH="third-party/nhin-d";
		private const string SUBMODULE_URL="https://github.com/DirectProject/nhin-d.git";
		private const string TAG="dotnet-1.2.0.8";
		private const string COMMIT="72998e88081e4e1d31133fea66ea561c180c77ec";
		///<summary>The informational version of the build here: upstream's version, the commit and the mark of this build.</summary>
		private const string INFORMATIONAL_VERSION="1.2.0.8+72998e88081e.open-pms-dental-source-build";
		///<summary>The three projects: the build's project name (= assembly name), and upstream's project file under csharp\ of the submodule.</summary>
		private static readonly string[][] _arrayProjects=new[] {
			new[] { "Health.Direct.Common",@"common\common.csproj" },
			new[] { "Health.Direct.Agent",@"agent\agent.csproj" },
			new[] { "Health.Direct.ResolverPlugins",@"resolverPlugin\resolverPlugins.csproj" },
		};
		///<summary>The files of resolverPlugins.csproj the build leaves out: the resolvers of the Direct configuration service (BundleResolver,
		///MultiSourceAnchorResolver), which need upstream's Config.Client, Config.Store and SmtpAgent (WCF, LINQ to SQL, the IIS SMTP gateway).</summary>
		private static readonly string[] _arrayConfigServiceFiles=new[] { "BundleAnchorIndex.cs","BundleResolver.cs","BundleResolverSettings.cs",
			"MultiSourceAnchorResolver.cs","MultiSourceAnchorResolverSettings.cs" };

		private static string RepoRoot {
			get {
				DirectoryInfo directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
					directoryInfo=directoryInfo.Parent;
				}
				Assert.IsNotNull(directoryInfo,"The repository root is not above "+AppDomain.CurrentDomain.BaseDirectory);
				return directoryInfo.FullName;
			}
		}

		///<summary>git with the arguments in the folder; its output, or Inconclusive when git is not on the PATH.</summary>
		private static string Git(string arguments,string folder) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo("git.exe",arguments);
			processStartInfo.WorkingDirectory=folder;
			processStartInfo.UseShellExecute=false;
			processStartInfo.RedirectStandardOutput=true;
			processStartInfo.RedirectStandardError=true;
			processStartInfo.CreateNoWindow=true;
			try {
				using(Process process=Process.Start(processStartInfo)) {
					System.Threading.Tasks.Task<string> taskErr=process.StandardError.ReadToEndAsync();
					string output=process.StandardOutput.ReadToEnd();
					process.WaitForExit();
					Assert.AreEqual(0,process.ExitCode,"git "+arguments+": "+output+taskErr.Result);
					return output.Trim();
				}
			}
			catch(System.ComponentModel.Win32Exception) {
				Assert.Inconclusive("git.exe is not on the PATH.");
				return null;
			}
		}

		[TestMethod]
		public void Submodule_IsTheGitHubProject_PinnedToTheShippedVersion() {
			string gitModules=File.ReadAllText(Path.Combine(RepoRoot,".gitmodules"));
			Match match=Regex.Match(gitModules,@"\[submodule """+Regex.Escape(SUBMODULE_PATH)+@"""\]\s*path\s*=\s*([^\r\n]+)\s*url\s*=\s*([^\r\n]+)");
			Assert.IsTrue(match.Success,gitModules);
			Assert.AreEqual(SUBMODULE_PATH,match.Groups[1].Value.Trim());
			Assert.AreEqual(SUBMODULE_URL,match.Groups[2].Value.Trim());
			Assert.AreEqual("160000 commit "+COMMIT+"\t"+SUBMODULE_PATH,Git("ls-tree HEAD -- "+SUBMODULE_PATH,RepoRoot),"The pin.");
			string folderSubmodule=Path.Combine(RepoRoot,"third-party","nhin-d");
			Assert.AreEqual(COMMIT,Git("rev-parse HEAD",folderSubmodule),"Checked out at the pin.");
			Assert.AreEqual(COMMIT,Git("rev-parse "+TAG+"^{commit}",folderSubmodule),"The pin is the commit of the tag "+TAG+".");
			Assert.AreEqual("",Git("status --porcelain",folderSubmodule),"Nothing inside the submodule is changed.");
			//The version the program shipped prebuilt until CODESIGN-0: upstream's GlobalAssemblyInfo.cs at the tag.
			string globalAssemblyInfo=File.ReadAllText(Path.Combine(folderSubmodule,"csharp","GlobalAssemblyInfo.cs"));
			StringAssert.Contains(globalAssemblyInfo,"[assembly: AssemblyVersion(\"1.2.0.8\")]");
			//The BSD 3-Clause licence of every upstream file (csharp\copyright_header.txt), which THIRD-PARTY-NOTICES.txt carries.
			string licence=File.ReadAllText(Path.Combine(folderSubmodule,"csharp","copyright_header.txt"));
			StringAssert.Contains(licence,"Redistribution and use in source and binary forms, with or without modification, are permitted");
			StringAssert.Contains(File.ReadAllText(Path.Combine(RepoRoot,"THIRD-PARTY-NOTICES.txt")),"third-party/nhin-d at tag "+TAG);
		}

		[TestMethod]
		public void Assemblies_AreTheDirectProject1208_BuiltFromTheSource() {
			foreach(Type type in new[] { typeof(Health.Direct.Common.Mail.Message),typeof(Health.Direct.Agent.DirectAgent),
				typeof(Health.Direct.ResolverPlugins.LdapCertResolver) })
			{
				Assembly assembly=type.Assembly;
				string name=assembly.GetName().Name;
				Assert.AreEqual(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".dll"),assembly.Location,true,name);
				Assert.AreEqual(new Version(1,2,0,8),assembly.GetName().Version,name+": upstream's version, as the prebuilt file had.");
				Assert.AreEqual(0,assembly.GetName().GetPublicKeyToken().Length,name+": no strong name, as upstream's.");
				FileVersionInfo fileVersionInfo=FileVersionInfo.GetVersionInfo(assembly.Location);
				Assert.AreEqual("1.2.0.8",fileVersionInfo.FileVersion,name);
				Assert.AreEqual(INFORMATIONAL_VERSION,fileVersionInfo.ProductVersion,name);
				//Upstream's own attributes (GlobalAssemblyInfo.cs, read with its Windows-1252 copyright sign), not the program's product name.
				Assert.AreEqual("Direct Project",fileVersionInfo.ProductName,name);
				Assert.AreEqual("Direct Project",fileVersionInfo.CompanyName,name);
				Assert.AreEqual("Copyright 2010-2013 © Direct Project",fileVersionInfo.LegalCopyright,name);
				Dictionary<string,string> dictMetadata=assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(x => x.Key,x => x.Value);
				Assert.AreEqual(COMMIT,dictMetadata["SourceCommit"],name);
				Assert.AreEqual(TAG,dictMetadata["SourceTag"],name);
				Assert.AreEqual("https://github.com/DirectProject/nhin-d",dictMetadata["SourceRepository"],name);
				Assert.AreEqual(@"Open PMS - Dental, third-party\build\"+name,dictMetadata["SourceBuild"],name);
				Assert.AreEqual(".NETCoreApp,Version=v10.0",assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName,name);
				//No reference to what .NET 10 does not have (the prebuilt files referenced System.Web, System.ServiceModel and the configuration
				//service's Health.Direct.Config.Client and Health.Direct.Config.Store).
				List<string> listReferences=assembly.GetReferencedAssemblies().Select(x => x.Name).ToList();
				foreach(string missing in new[] { "System.ServiceModel","Health.Direct.Config.Client","Health.Direct.Config.Store","Health.Direct.SmtpAgent","mscorlib" }) {
					CollectionAssert.DoesNotContain(listReferences,missing,name);
				}
			}
			//The resolvers of the configuration service are the only types left out.
			Assembly assemblyResolvers=typeof(Health.Direct.ResolverPlugins.LdapCertResolver).Assembly;
			Assert.IsNull(assemblyResolvers.GetType("Health.Direct.ResolverPlugins.BundleResolver"));
			Assert.IsNull(assemblyResolvers.GetType("Health.Direct.ResolverPlugins.MultiSourceAnchorResolver"));
			Assert.IsNotNull(assemblyResolvers.GetType("Health.Direct.ResolverPlugins.LdapCertResolverSettings"));
		}

		[TestMethod]
		public void Builds_CompileWhatUpstreamsProjectFilesCompile() {
			string folderCsharp=Path.Combine(RepoRoot,"third-party","nhin-d","csharp");
			XNamespace xNamespace="http://schemas.microsoft.com/developer/msbuild/2003";
			foreach(string[] arrayProject in _arrayProjects) {
				string name=arrayProject[0];
				string pathUpstream=Path.Combine(folderCsharp,arrayProject[1]);
				string folderUpstream=Path.GetDirectoryName(pathUpstream);
				List<string> listUpstream=XDocument.Load(pathUpstream).Descendants(xNamespace+"Compile")
					.Select(x => Path.GetFullPath(Path.Combine(folderUpstream,(string)x.Attribute("Include"))).ToLowerInvariant()).ToList();
				Assert.IsTrue(listUpstream.Count>10,name+": "+listUpstream.Count+" upstream files.");
				if(name=="Health.Direct.ResolverPlugins") {
					List<string> listLeftOut=_arrayConfigServiceFiles.Select(x => Path.Combine(folderUpstream,x).ToLowerInvariant()).ToList();
					CollectionAssert.IsSubsetOf(listLeftOut,listUpstream,"The left-out files are upstream's.");
					listUpstream=listUpstream.Except(listLeftOut).ToList();
				}
				//What the build compiled (obj\...\SourceBuildItems.txt, written by third-party\build\SourceBuild.targets).
				string folderObj=Path.Combine(RepoRoot,"third-party","build",name,"obj");
				FileInfo fileInfo=Directory.Exists(folderObj) ? new DirectoryInfo(folderObj).GetFiles("SourceBuildItems.txt",SearchOption.AllDirectories)
					.OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault() : null;
				Assert.IsNotNull(fileInfo,@"third-party\build\"+name+" is not built.");
				List<string> listLines=File.ReadAllLines(fileInfo.FullName).ToList();
				List<string> listCompiled=listLines.Where(x => x.StartsWith("Compile|")).Select(x => Path.GetFullPath(x.Substring(8)).ToLowerInvariant()).ToList();
				string prefixUpstream=folderCsharp.ToLowerInvariant()+"\\";
				CollectionAssert.AreEquivalent(listUpstream,listCompiled.Where(x => x.StartsWith(prefixUpstream)).ToList(),name+": the upstream files.");
				//Besides upstream's files: the generated attributes (the build's SourceBuildInfo.g.cs, and the SDK's target framework and platform
				//attributes), and for Health.Direct.Common the stand-in for System.Web's cache.
				List<string> listExpectedOwn=new List<string> { "sourcebuildinfo.g.cs",".netcoreapp,version=v10.0.assemblyattributes.cs",
					name.ToLowerInvariant()+".assemblyinfo.cs" };
				if(name=="Health.Direct.Common") {
					listExpectedOwn.Add("systemwebcompat.cs");
				}
				CollectionAssert.AreEquivalent(listExpectedOwn,listCompiled.Where(x => !x.StartsWith(prefixUpstream)).Select(x => Path.GetFileName(x)).ToList(),
					name+": besides upstream's files.");
				Assert.IsFalse(listLines.Any(x => x.StartsWith("EmbeddedResource|")),name+": no resources, as upstream.");
				//The project file names the pin, and is in the solution and the filter.
				string project=File.ReadAllText(Path.Combine(RepoRoot,"third-party","build",name,name+".csproj"));
				Assert.IsFalse(project.Contains("HintPath"),name+": no prebuilt reference.");
				StringAssert.Contains(File.ReadAllText(Path.Combine(RepoRoot,"OpenDental.sln")),@"""third-party\build\"+name+@"\"+name+@".csproj""");
				StringAssert.Contains(File.ReadAllText(Path.Combine(RepoRoot,"OpenDental.Local.slnf")),@"""third-party\\build\\"+name+@"\\"+name+@".csproj""");
			}
			string props=File.ReadAllText(Path.Combine(RepoRoot,"third-party","build","DirectProject.props"));
			StringAssert.Contains(props,"<SourceBuildCommit>"+COMMIT+"</SourceBuildCommit>");
			StringAssert.Contains(props,"<SourceBuildTag>"+TAG+"</SourceBuildTag>");
			StringAssert.Contains(props,"<SourceBuildInformationalVersion>"+INFORMATIONAL_VERSION+"</SourceBuildInformationalVersion>");
		}

		[TestMethod]
		public void RequiredDlls_HoldNoDirectFile_AndNoProjectReferencesOne() {
			Assert.AreEqual(0,Directory.GetFiles(Path.Combine(RepoRoot,"Required dlls"),"Health.Direct.*").Length,"A Direct Project file is back in Required dlls.");
			//Every project file of the repository, but the upstream ones inside the submodules.
			string[] arraySkipped=new[] { "bin","obj","packages",".git",".claude",".vs","TestResults","node_modules" };
			string[] arraySubmodules=new[] { @"third-party\PDFsharp",@"third-party\WeCantSpell.Hunspell",@"third-party\nhin-d" };
			List<string> listProblems=new List<string>();
			Stack<string> stackFolders=new Stack<string>();
			stackFolders.Push(RepoRoot);
			while(stackFolders.Count>0) {
				string folder=stackFolders.Pop();
				foreach(string path in Directory.GetFiles(folder,"*.csproj")) {
					if(Regex.IsMatch(File.ReadAllText(path),@"Required dlls\\Health\.Direct",RegexOptions.IgnoreCase)) {
						listProblems.Add(path.Substring(RepoRoot.Length+1));
					}
				}
				foreach(string subfolder in Directory.GetDirectories(folder)) {
					string relative=subfolder.Substring(RepoRoot.Length+1);
					if(!arraySkipped.Contains(Path.GetFileName(subfolder),StringComparer.OrdinalIgnoreCase)
						&& !arraySubmodules.Contains(relative,StringComparer.OrdinalIgnoreCase))
					{
						stackFolders.Push(subfolder);
					}
				}
			}
			Assert.AreEqual(0,listProblems.Count,"Projects that still reference a prebuilt Direct file: "+string.Join(", ",listProblems));
			//The release takes them from the source build.
			string script=File.ReadAllText(Path.Combine(RepoRoot,"tools","Build-Release.ps1"));
			Assert.IsFalse(Regex.IsMatch(script,@"'Health\.Direct\.[A-Za-z]+\.dll'='Required dlls'"),"Build-Release.ps1 ships a Direct file from Required dlls.");
			StringAssert.Contains(script,"'WeCantSpell.Hunspell','Health.Direct.Agent','Health.Direct.Common','Health.Direct.ResolverPlugins'");
		}

		///<summary>Upstream's cache (Caching\CachingBase.cs, on System.Web's HttpRuntime.Cache), on the stand-in of SystemWebCompat.cs: items are
		///kept, replaced, removed and expire as on the .NET Framework, and an expired item raises CacheItemExpired. The program itself never caches
		///(its resolvers run without one).</summary>
		[TestMethod]
		public void DirectCache_KeepsReplacesRemovesAndExpiresItems() {
			Cache<string> cache=new Cache<string>("CODESIGN-0 "+Guid.NewGuid().ToString("N"));
			List<string> listExpired=new List<string>();
			cache.BaseCache.CacheItemExpired+=(cachingBase,key) => listExpired.Add(key);
			Assert.IsNull(cache.Get("a"));
			cache.Put("a","first");
			Assert.AreEqual("first",cache.Get("a"));
			cache.Put("a","second");
			Assert.AreEqual("second",cache.Get("a"),"A second put replaces the item.");
			Assert.AreEqual(1,cache.BaseCache.CacheCount,"Replacing keeps the one key.");
			Assert.IsTrue(cache.Remove("a"));
			Assert.IsNull(cache.Get("a"));
			Assert.AreEqual(0,cache.BaseCache.CacheCount);
			Assert.AreEqual(0,listExpired.Count,"Replacing and removing are no expiry.");
			cache.Put("b","long",TimeSpan.FromHours(1));
			Assert.AreEqual("long",cache.Get("b"));
			//A time to live of zero has expired when the item is next read.
			cache.Put("c","short",TimeSpan.Zero);
			Assert.IsNull(cache.Get("c"));
			CollectionAssert.AreEqual(new[] { cache.BuildKey("c") },listExpired,"The expired item is reported once.");
			Assert.AreEqual(1,cache.BaseCache.CacheCount,"Only b is left.");
			Assert.IsNull(cache.Get("c"));
			Assert.AreEqual(1,listExpired.Count);
			//Two caches share the process-wide store but not their keys (upstream's unique names).
			Cache<string> cacheOther=new Cache<string>("CODESIGN-0 other "+Guid.NewGuid().ToString("N"));
			Assert.IsNull(cacheOther.Get("b"));
			Assert.IsTrue(cache.Remove("b"));
		}
	}
}
