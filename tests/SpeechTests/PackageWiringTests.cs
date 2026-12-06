// The package wiring of SCRIBE-0 (docs/specs/scribing.md section 8.1): Whisper.net beside the tests, whisper.cpp's CPU and Vulkan runtimes for
// win-x64 in the folders Whisper.net's loader reads (Directory.Build.targets, ODWhisperRuntimes), x64, and no other platform's files; the same in
// the program's output when it is built; and nothing in the business library that downloads a model or opens a network connection for speech.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mono.Cecil;
using ProjectFileTests;

namespace SpeechTests {
	[TestClass]
	public class PackageWiringTests {
		private static readonly string[] _arrayCpuFiles={ "whisper.dll","ggml-whisper.dll","ggml-base-whisper.dll","ggml-cpu-whisper.dll" };
		private static readonly string[] _arrayVulkanFiles={ "whisper.dll","ggml-whisper.dll","ggml-base-whisper.dll","ggml-cpu-whisper.dll","ggml-vulkan-whisper.dll" };

		private static string FolderTests {
			get { return AppContext.BaseDirectory; }
		}

		///<summary>The repository's root: the first folder above the test assembly that holds OpenDental.sln.</summary>
		private static string RepoRoot {
			get {
				DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
					directoryInfo=directoryInfo.Parent;
				}
				Assert.IsNotNull(directoryInfo,"No OpenDental.sln above "+AppContext.BaseDirectory);
				return directoryInfo!.FullName;
			}
		}

		///<summary>The PE machine of a file (0x8664 x64), or -1.</summary>
		private static int GetPeMachine(string path) {
			byte[] array=File.ReadAllBytes(path);
			if(array.Length<64 || array[0]!='M' || array[1]!='Z') {
				return -1;
			}
			int offset=BitConverter.ToInt32(array,0x3C);
			if(offset<0 || offset+6>array.Length || array[offset]!='P' || array[offset+1]!='E') {
				return -1;
			}
			return BitConverter.ToUInt16(array,offset+4);
		}

		///<summary>The problems of a folder's Whisper.net files: the managed assembly at the top, the runtimes' win-x64 files in runtimes\win-x64 and
		///runtimes\vulkan\win-x64, each x64, and nothing else under runtimes\ (no Linux, x86, arm64 or macOS file).</summary>
		private static List<string> CheckFolder(string folder) {
			List<string> listProblems=new List<string>();
			if(!File.Exists(Path.Combine(folder,"Whisper.net.dll"))) {
				listProblems.Add("No Whisper.net.dll in "+folder);
			}
			if(!File.Exists(Path.Combine(folder,"Microsoft.Extensions.AI.Abstractions.dll"))) {
				listProblems.Add("No Microsoft.Extensions.AI.Abstractions.dll in "+folder);
			}
			Dictionary<string,string[]> dictFolders=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase) {
				{ Path.Combine("runtimes","win-x64"),_arrayCpuFiles },
				{ Path.Combine("runtimes","vulkan","win-x64"),_arrayVulkanFiles },
			};
			HashSet<string> setExpected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(KeyValuePair<string,string[]> pair in dictFolders) {
				foreach(string name in pair.Value) {
					string relative=Path.Combine(pair.Key,name);
					setExpected.Add(relative);
					string path=Path.Combine(folder,relative);
					if(!File.Exists(path)) {
						listProblems.Add("Missing: "+relative);
						continue;
					}
					int machine=GetPeMachine(path);
					if(machine!=0x8664) {
						listProblems.Add("Not x64: "+relative+" (PE machine 0x"+machine.ToString("X")+")");
					}
				}
			}
			string folderRuntimes=Path.Combine(folder,"runtimes");
			if(Directory.Exists(folderRuntimes)) {
				foreach(string path in Directory.EnumerateFiles(folderRuntimes,"*",SearchOption.AllDirectories)) {
					string relative=path.Substring(folder.TrimEnd('\\').Length+1);
					if(!setExpected.Contains(relative)) {
						listProblems.Add("Another platform's or an unknown file: "+relative);
					}
				}
			}
			if(File.Exists(Path.Combine(folder,"ggml-metal.metal"))) {
				listProblems.Add("macOS's Metal file: ggml-metal.metal");
			}
			return listProblems;
		}

		[TestMethod]
		public void TestOutput_HasTheWin64RuntimesOnly() {
			List<string> listProblems=CheckFolder(FolderTests);
			Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
		}

		[TestMethod]
		public void ProgramOutput_HasTheWin64RuntimesOnly() {
			string folderProgram=Path.Combine(RepoRoot,"OpenPmsDental","bin","Debug");
			if(!File.Exists(Path.Combine(folderProgram,"OpenPmsDental.dll"))) {
				BuildOutput.NotBuilt(@"OpenPmsDental\bin\Debug\OpenPmsDental.dll is not built. Build OpenDental.Local.slnf first.");
			}
			List<string> listProblems=CheckFolder(folderProgram);
			Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
		}

		///<summary>The business library references no type of Whisper.net's model downloader (Whisper.net.Ggml), which would fetch a model over the
		///network; the program's models come with the setup (section 3).</summary>
		[TestMethod]
		public void BusinessLibrary_NeverUsesTheModelDownloader() {
			string path=Path.Combine(FolderTests,"OpenPmsDentalBusiness.dll");
			Assert.IsTrue(File.Exists(path),path);
			using(ModuleDefinition moduleDefinition=ModuleDefinition.ReadModule(path)) {
				List<string> listTypes=moduleDefinition.GetTypeReferences().Select(x => x.FullName)
					.Where(x => x.StartsWith("Whisper.net.Ggml.",StringComparison.Ordinal)).ToList();
				Assert.AreEqual(0,listTypes.Count,string.Join(", ",listTypes));
				List<string> listWhisper=moduleDefinition.GetTypeReferences().Select(x => x.FullName)
					.Where(x => x.StartsWith("Whisper.net",StringComparison.Ordinal)).ToList();
				Assert.IsTrue(listWhisper.Contains("Whisper.net.WhisperFactory"),"The layer uses Whisper.net: "+string.Join(", ",listWhisper));
			}
		}

		///<summary>The speech layer's own code (comments aside) opens no network connection.</summary>
		[TestMethod]
		public void SpeechLayer_OpensNoConnection() {
			string folder=Path.Combine(RepoRoot,"OpenPmsDentalBusiness","Speech");
			string[] arrayFiles=Directory.GetFiles(folder,"*.cs");
			Assert.IsTrue(arrayFiles.Length>=5,"The layer's files: "+string.Join(", ",arrayFiles));
			Regex regexForbidden=new Regex(@"\b(HttpClient|WebClient|WebRequest|Socket|TcpClient|Dns|WhisperGgmlDownloader|GetGgmlModelAsync)\b");
			List<string> listProblems=new List<string>();
			foreach(string path in arrayFiles) {
				foreach(string line in File.ReadAllLines(path)) {
					string code=line;
					int indexComment=code.IndexOf("//",StringComparison.Ordinal);
					if(indexComment>=0) {
						code=code.Substring(0,indexComment);
					}
					Match match=regexForbidden.Match(code);
					if(match.Success) {
						listProblems.Add(Path.GetFileName(path)+": "+line.Trim());
					}
				}
			}
			Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
		}
	}
}
