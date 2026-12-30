// The runtime's settings compared: the same start and the same steps with the program as it is built, with its own files compiled ahead of
// time (ReadyToRun, a copy in the temp folder) and with the runtime's settings for compiling while it runs. The variants take turns, so a
// computer that gets busier or slower during the run slows all of them. Needs a quiet computer and, for figures of what staff run, the
// Release output (OPMS_PERF_PROGRAM): a Debug build's own code is never optimized.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PerfTests {
	[TestClass]
	public class PerfRuntimeTests {
		///<summary>crossgen2.exe of the package microsoft.netcore.app.crossgen2.win-x64, of the version of the program's runtime. Without it the
		///ReadyToRun variant is left out.</summary>
		public const string VARIABLE_CROSSGEN="OPMS_PERF_CROSSGEN";
		///<summary>Another folder with the program, a release's staging folder for example (docs/port-notes/PRECOMPILED.md): then it, the program as it is built and, with the variable above, the copy take turns, and
		///the runtime's settings are left out.</summary>
		public const string VARIABLE_OTHER="OPMS_PERF_OTHER";
		private static readonly string[] _arraySteps=new[] { "patient:10","patient:40","day:1","day:0","clickappt:5","openappt","closewindow","module:Family","module:Account",
			"module:TreatPlan","module:Chart","module:Imaging","patient:205","module:Appointments" };

		private class Variant {
			internal string Name;
			internal string Folder;
			internal string[] ArrayEnvironment=new string[0];
		}

		[TestMethod]
		public void CompareRuntimes() {
			PerfEnv.RequireOn();
			string folder=PerfEnv.ProgramFolder;
			List<Variant> listVariants=new List<Variant> {
				new Variant { Name="as built",Folder=folder },
				new Variant { Name="TieredPGO=0",Folder=folder,ArrayEnvironment=new[] { "DOTNET_TieredPGO=0" } },
				new Variant { Name="TieredCompilation=0",Folder=folder,ArrayEnvironment=new[] { "DOTNET_TieredCompilation=0" } },
			};
			string folderOther=Environment.GetEnvironmentVariable(VARIABLE_OTHER);
			if(!string.IsNullOrEmpty(folderOther)) {
				listVariants.RemoveRange(1,listVariants.Count-1);
				listVariants.Add(new Variant { Name="other",Folder=Path.GetFullPath(folderOther) });
			}
			string folderCopy=Path.Combine(Path.GetTempPath(),"opms-perf","r2r_"+Environment.ProcessId);
			try {
				string pathCrossgen=Environment.GetEnvironmentVariable(VARIABLE_CROSSGEN);
				if(!string.IsNullOrEmpty(pathCrossgen)) {
					string sizes=MakeReadyToRunCopy(pathCrossgen,folder,folderCopy);
					File.WriteAllText(PerfEnv.GetOutFile("runtimes-copy.txt"),sizes);
					listVariants.Add(new Variant { Name="ReadyToRun",Folder=folderCopy });
					if(string.IsNullOrEmpty(folderOther)) {
						listVariants.Add(new Variant { Name="ReadyToRun, TieredPGO=0",Folder=folderCopy,ArrayEnvironment=new[] { "DOTNET_TieredPGO=0" } });
					}
				}
				using PerfDb perfDb=new PerfDb();
				PerfReport perfReport=new PerfReport("runtimes",false);
				for(int i=1;i<=PerfEnv.Runs;i++) {
					foreach(Variant variant in listVariants) {
						Dictionary<string,string> dictBefore=new Dictionary<string,string>();
						foreach(string setting in variant.ArrayEnvironment.Append(PerfEnv.VARIABLE_PROGRAM+"="+variant.Folder)) {
							string name=setting.Substring(0,setting.IndexOf('='));
							dictBefore[name]=Environment.GetEnvironmentVariable(name);
							Environment.SetEnvironmentVariable(name,setting.Substring(name.Length+1));//the program inherits it
						}
						try {
							using PerfSession perfSession=new PerfSession(perfDb,false);
							perfReport.Add(variant.Name+"\u007c"+i+"\u007cfirst","start",perfSession.ListWire,perfSession.ListLines);
							foreach(string pass in new[] { "first","second" }) {
								foreach(string step in _arraySteps) {
									perfSession.Run(step);
									perfReport.Add(variant.Name+"\u007c"+i+"\u007c"+pass,step,perfSession.ListWire,perfSession.ListLines);
								}
							}
						}
						finally {
							foreach(KeyValuePair<string,string> pair in dictBefore) {
								Environment.SetEnvironmentVariable(pair.Key,pair.Value);
							}
						}
					}
				}
			}
			finally {
				if(Directory.Exists(folderCopy)) {
					Directory.Delete(folderCopy,true);
				}
				PerfDb.DeleteFolderBase();
			}
		}

		///<summary>A copy of the program's folder in which every managed file that holds only IL also holds compiled code. Returns the sizes.</summary>
		private static string MakeReadyToRunCopy(string pathCrossgen,string folder,string folderCopy) {
			foreach(string path in Directory.GetFiles(folder,"*",SearchOption.AllDirectories)) {
				string pathCopy=Path.Combine(folderCopy,Path.GetRelativePath(folder,path));
				Directory.CreateDirectory(Path.GetDirectoryName(pathCopy));
				File.Copy(path,pathCopy);
				File.SetLastWriteTimeUtc(pathCopy,DateTime.UtcNow);//a clean-up of the temp folder takes old files, also those of a new copy
			}
			long bytesBefore=0;
			long bytesAfter=0;
			int count=0;
			List<string> listFailed=new List<string>();
			foreach(string path in Directory.GetFiles(folder,"*.dll").Where(IsIlOnly)) {
				string pathCopy=Path.Combine(folderCopy,Path.GetFileName(path));
				ProcessStartInfo processStartInfo=new ProcessStartInfo(pathCrossgen) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
				foreach(string argument in new[] { path,"-o",pathCopy,"-r",Path.Combine(folder,"*.dll"),"--targetos","windows","--targetarch","x64","-O" }) {
					processStartInfo.ArgumentList.Add(argument);
				}
				File.Delete(pathCopy);
				using Process process=Process.Start(processStartInfo);
				process.OutputDataReceived+=(sender,e) => { };
				process.BeginOutputReadLine();
				string error=process.StandardError.ReadToEnd();
				process.WaitForExit();
				if(process.ExitCode!=0 || !File.Exists(pathCopy)) {
					File.Copy(path,pathCopy,true);
					listFailed.Add(Path.GetFileName(path)+": "+error.Split('\n')[0].Trim());
					continue;
				}
				count++;
				bytesBefore+=new FileInfo(path).Length;
				bytesAfter+=new FileInfo(pathCopy).Length;
			}
			Assert.IsTrue(count>0,"No file was compiled ahead of time: "+listFailed.FirstOrDefault());
			return string.Format(CultureInfo.InvariantCulture,"{0} files compiled, {1:0} MB became {2:0} MB; {3} left as they were\r\n",count,bytesBefore/1048576.0,
				bytesAfter/1048576.0,listFailed.Count)+string.Join("\r\n",listFailed);
		}

		///<summary>A managed file without compiled code (the runtime's own files have it already), and not a satellite of resources only.</summary>
		private static bool IsIlOnly(string path) {
			using FileStream fileStream=File.OpenRead(path);
			using PEReader peReader=new PEReader(fileStream);
			try {
				return peReader.HasMetadata && peReader.PEHeaders.CorHeader.ManagedNativeHeaderDirectory.Size==0
					&& (peReader.PEHeaders.CorHeader.Flags&CorFlags.ILOnly)!=0 && peReader.GetMetadataReader().MethodDefinitions.Count>0;
			}
			catch(BadImageFormatException) {
				return false;//a native library
			}
		}
	}
}
