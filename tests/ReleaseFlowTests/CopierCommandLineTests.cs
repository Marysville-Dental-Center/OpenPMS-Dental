// The command line between the program and UpdateFileCopier (UPDATE-CHECK F1 and F2, docs/specs/update-check.md sections 2.1 and 3): the
// program's arguments reach the copier as they were, a program folder ending in a backslash included; the copier reads them strictly
// (CopierArguments.Parse), repairs the line of releases 0.1 to 0.3.1, and refuses anything else; it falls back to no fixed folder and stops
// only the processes that run from the program folder (F3). Synthetic folders under the temp folder; no database, no process started.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;

namespace ReleaseFlowTests {
	[TestClass]
	public class CopierCommandLineTests {
		[DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CommandLineToArgvW(string lpCmdLine,out int pNumArgs);

		[DllImport("kernel32.dll")]
		private static extern IntPtr LocalFree(IntPtr hMem);

		///<summary>The arguments as Windows splits a command line for the program it starts (CommandLineToArgvW), without the program name. The
		///copier is a .NET program, whose Main gets its arguments split by the same rules.</summary>
		internal static string[] SplitAsWindows(string arguments) {
			IntPtr intPtrArgv=CommandLineToArgvW("UpdateFileCopier.exe "+arguments,out int count);
			Assert.AreNotEqual(IntPtr.Zero,intPtrArgv);
			try {
				string[] arrayArgs=new string[count-1];
				for(int i=1;i<count;i++) {
					arrayArgs[i-1]=Marshal.PtrToStringUni(Marshal.ReadIntPtr(intPtrArgv,i*IntPtr.Size));
				}
				return arrayArgs;
			}
			finally {
				LocalFree(intPtrArgv);
			}
		}

		///<summary>The parameters .NET hands to ShellExecuteEx (lpParameters) or puts after the program in CreateProcess's command line for this
		///start info: ProcessStartInfo's own BuildArguments, which quotes ArgumentList. It is internal, so it is read by reflection; the test fails
		///with a clear message if a later .NET renames it.</summary>
		internal static string GetCommandLineArguments(ProcessStartInfo processStartInfo) {
			MethodInfo methodInfo=typeof(ProcessStartInfo).GetMethod("BuildArguments",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
			Assert.IsNotNull(methodInfo,"ProcessStartInfo.BuildArguments, which .NET uses for both CreateProcess and ShellExecuteEx, is not found on this .NET.");
			return (string)methodInfo.Invoke(processStartInfo,null);
		}

		///<summary>The line releases 0.1 to 0.3.1 built in PrefL.OpenFileCopier, each value quoted by hand (docs/specs/update-check.md section 2.1).
		///</summary>
		internal static string BuildLegacyLine(string folderSource,int processId,string folderDest,bool doKill,bool doLaunch,string serverName=null,
			string databaseName=null,string mySqlUser=null,string mySqlPassHash=null)
		{
			string arguments="\""+folderSource+"\""+" "+processId.ToString()+" \""+folderDest+"\""+" "+doKill.ToString()+" "+doLaunch.ToString();
			if(serverName!=null) {
				arguments+=" \""+serverName+"\""+" \""+databaseName+"\""+" \""+mySqlUser+"\""+" \""+mySqlPassHash+"\"";
			}
			return arguments;
		}

		private static string[] ArgumentsOfTheProgram(List<string> listArguments) {
			ProcessStartInfo processStartInfo=ForkReleases.GetFileCopierStartInfo(@"C:\Temp\openpms-dental\ForkReleaseCopier\UpdateFileCopier.exe",listArguments);
			Assert.IsTrue(processStartInfo.UseShellExecute);
			return SplitAsWindows(GetCommandLineArguments(processStartInfo));
		}

		///<summary>F1: what the program passes reaches the copier as it was: a program folder with a trailing backslash and spaces, a UNC folder,
		///the five and nine argument forms, an empty and a set password hash. Parse reads the same values back, the folders without their trailing
		///backslash.</summary>
		[TestMethod]
		public void ProgramArguments_ReachTheCopierAsTheyWere() {
			string[] arrayFoldersDest=new[] { @"C:\Program Files\Open PMS - Dental\",@"C:\Program Files\Open PMS - Dental",
				@"\\server.example.test\apps\Open PMS - Dental\",@"D:\" };
			foreach(string folderDest in arrayFoldersDest) {
				List<List<string>> listCases=new List<List<string>>() {
					ForkReleases.GetFileCopierArguments(@"C:\Users\Synthetic User\AppData\Local\Temp\openpms-dental\ForkRelease",4321,folderDest,true,true),
					ForkReleases.GetFileCopierArguments(@"C:\Users\Synthetic User\AppData\Local\Temp\openpms-dental\ForkRelease",4321,folderDest,true,true,
						"127.0.0.1","opms_synthetic","synthetic_user",""),
					ForkReleases.GetFileCopierArguments(@"C:\Users\Synthetic User\AppData\Local\Temp\openpms-dental\ForkRelease\",4321,folderDest,false,false,
						"db.example.test","opms_synthetic","synthetic_user","c3ludGhldGlj+/="),
				};
				foreach(List<string> listArguments in listCases) {
					string[] arrayArgs=ArgumentsOfTheProgram(listArguments);
					CollectionAssert.AreEqual(listArguments,arrayArgs,folderDest+": "+string.Join(" | ",arrayArgs));
					Assert.IsTrue(arrayArgs.Length==5 || arrayArgs.Length==9);
					CopierArguments copierArguments=CopierArguments.Parse(arrayArgs,out string error);
					Assert.IsNotNull(copierArguments,error);
					Assert.AreEqual("",error);
					Assert.IsFalse(copierArguments.IsLegacyLineRepaired);
					Assert.AreEqual(@"C:\Users\Synthetic User\AppData\Local\Temp\openpms-dental\ForkRelease",copierArguments.FolderSource);
					Assert.AreEqual(folderDest=="D:\\" ? folderDest : folderDest.TrimEnd('\\'),copierArguments.FolderDest);
					Assert.AreEqual(4321,copierArguments.ProcessId);
					Assert.AreEqual(listArguments[3]=="True",copierArguments.DoKillProcesses);
					Assert.AreEqual(listArguments[4]=="True",copierArguments.DoLaunchProgram);
					if(listArguments.Count==9) {
						Assert.AreEqual(listArguments[5],copierArguments.ServerName);
						Assert.AreEqual("opms_synthetic",copierArguments.DatabaseName);
						Assert.AreEqual("synthetic_user",copierArguments.MySqlUser);
						Assert.AreEqual(listArguments[8],copierArguments.MySqlPassHash);
					}
					else {
						Assert.AreEqual("",copierArguments.ServerName);
					}
				}
			}
			//Before F1, the same values joined: the hand-quoted folder ends in \", a literal quote, so the copier got three arguments.
			Assert.AreEqual(3,SplitAsWindows(BuildLegacyLine(@"C:\T\ForkRelease",1,@"C:\Program Files\Open PMS - Dental\",true,true)).Length);
		}

		///<summary>F2: the line of releases 0.1 to 0.3.1, as Windows splits it (three arguments), is read back in its five or nine places, so a
		///workstation on one of those releases updates to a fixed one: without a connection, with the empty hash a network server gets (the lone
		///quote), and with a hash.</summary>
		[TestMethod]
		public void LegacyLine_0_1To0_3_1_IsRepaired() {
			string folderSource=@"C:\Users\Synthetic User\AppData\Local\Temp\openpms-dental\ForkRelease";
			string folderDest=@"C:\Program Files\Open PMS - Dental\";
			string[] arrayArgs=SplitAsWindows(BuildLegacyLine(folderSource,77,folderDest,true,true));
			Assert.AreEqual(3,arrayArgs.Length);
			CopierArguments copierArguments=CopierArguments.Parse(arrayArgs,out string error);
			Assert.IsNotNull(copierArguments,error);
			Assert.IsTrue(copierArguments.IsLegacyLineRepaired);
			Assert.AreEqual(folderSource,copierArguments.FolderSource);
			Assert.AreEqual(@"C:\Program Files\Open PMS - Dental",copierArguments.FolderDest);
			Assert.AreEqual(77,copierArguments.ProcessId);
			Assert.IsTrue(copierArguments.DoKillProcesses);
			Assert.IsTrue(copierArguments.DoLaunchProgram);
			Assert.AreEqual("",copierArguments.ServerName);
			arrayArgs=SplitAsWindows(BuildLegacyLine(folderSource,77,folderDest,false,true,"db.example.test","opms_synthetic","synthetic_user",""));
			Assert.AreEqual(3,arrayArgs.Length);
			StringAssert.EndsWith(arrayArgs[2],"\"","The empty hash leaves a lone quote.");
			copierArguments=CopierArguments.Parse(arrayArgs,out error);
			Assert.IsNotNull(copierArguments,error);
			Assert.IsTrue(copierArguments.IsLegacyLineRepaired);
			Assert.AreEqual(@"C:\Program Files\Open PMS - Dental",copierArguments.FolderDest);
			Assert.IsFalse(copierArguments.DoKillProcesses);
			Assert.IsTrue(copierArguments.DoLaunchProgram);
			Assert.AreEqual("db.example.test",copierArguments.ServerName);
			Assert.AreEqual("opms_synthetic",copierArguments.DatabaseName);
			Assert.AreEqual("synthetic_user",copierArguments.MySqlUser);
			Assert.AreEqual("",copierArguments.MySqlPassHash);
			arrayArgs=SplitAsWindows(BuildLegacyLine(folderSource,77,folderDest,true,false,"127.0.0.1","opms_synthetic","root","c3ludGhldGlj+/="));
			copierArguments=CopierArguments.Parse(arrayArgs,out error);
			Assert.IsNotNull(copierArguments,error);
			Assert.AreEqual("127.0.0.1",copierArguments.ServerName);
			Assert.AreEqual("root",copierArguments.MySqlUser);
			Assert.AreEqual("c3ludGhldGlj+/=",copierArguments.MySqlPassHash);
			Assert.IsFalse(copierArguments.DoLaunchProgram);
			//A folder without the trailing backslash (the .NET Framework release 0.0) never joined: five or nine arguments, read as they are.
			arrayArgs=SplitAsWindows(BuildLegacyLine(folderSource,77,@"C:\Program Files\Open PMS - Dental",true,true,"127.0.0.1","opms_synthetic","root",""));
			Assert.AreEqual(9,arrayArgs.Length);
			copierArguments=CopierArguments.Parse(arrayArgs,out error);
			Assert.IsNotNull(copierArguments,error);
			Assert.IsFalse(copierArguments.IsLegacyLineRepaired);
		}

		///<summary>F2: anything else is refused with a reason, before anything is stopped or copied: another count (the copier's old 2, 3 and
		///4 argument forms and its no-argument fallback to fixed folders are gone), a folder that is not a full path, the same folder twice, a
		///process id or flag that does not read, a quote or control character, a value that is too long, three arguments that are not the old line.
		///</summary>
		[TestMethod]
		public void Parse_RefusesAnythingElse() {
			string source=@"C:\Synthetic\ForkRelease";
			string dest=@"C:\Synthetic\Open PMS - Dental";
			List<string[]> listBad=new List<string[]>() {
				new string[0],
				new[] { source },
				new[] { source,"1" },
				new[] { source,"1",dest,"True" },
				new[] { source,"1",dest,"True","True","127.0.0.1" },
				new[] { source,"1",dest,"True","True","127.0.0.1","db","user" },
				new[] { source,"1",dest,"True","True","127.0.0.1","db","user","","extra" },
				new[] { "ForkRelease","1",dest,"True","True" },
				new[] { source,"1",@"Open PMS - Dental","True","True" },
				new[] { source,"1",@"C:Open PMS","True","True" },
				new[] { source,"1",@"\Open PMS","True","True" },
				new[] { source,"1",source+"\\","True","True" },
				new[] { source,"-1",dest,"True","True" },
				new[] { source,"12a",dest,"True","True" },
				new[] { source,"",dest,"True","True" },
				new[] { source,"1",dest,"yes","True" },
				new[] { source,"1",dest,"True","1" },
				new[] { source,"1",dest+"\"","True","True" },
				new[] { source,"1",dest,"True","True","127.0.0.1","db\r\nx","user","" },
				new[] { source,"1",dest,"True","True","","db","user","" },
				new[] { source,"1",dest,"True","True",new string('a',CopierArguments.MAX_NAME_LENGTH+1),"db","user","" },
				new[] { source,"1",dest },
				new[] { source,"1",dest+"\" True" },
				new[] { source,"1",dest+"\" True True extra" },
				new[] { source,"1",dest+"\" True True 127.0.0.1 db user hash extra" },
				new[] { source,"1",dest+"\" True True 127.0.0.1 db user" },
				new[] { source,"1",dest+"\" True True\"" },
				new[] { source,"1","\" True True" },
				new[] { source,"1",dest+"\" maybe True" },
			};
			foreach(string[] arrayArgs in listBad) {
				CopierArguments copierArguments=CopierArguments.Parse(arrayArgs,out string error);
				Assert.IsNull(copierArguments,string.Join(" | ",arrayArgs));
				Assert.AreNotEqual("",error,string.Join(" | ",arrayArgs));
			}
			Assert.IsNull(CopierArguments.Parse(null,out string errorNull));
			Assert.AreNotEqual("",errorNull);
			Assert.IsNotNull(CopierArguments.Parse(new[] { source,"0",dest,"false","TRUE" },out string errorOk),errorOk);
		}

		///<summary>F2: the folders must be what a pull leaves: the source holds the release manifest, the destination holds the program.</summary>
		[TestMethod]
		public void GetFolderProblem_NeedsTheDownloadsManifest_AndAProgramFolder() {
			string folderRoot=TestPaths.NewTempFolder("copier_args");
			try {
				string folderSource=Path.Combine(folderRoot,"ForkRelease");
				string folderDest=Path.Combine(folderRoot,"Open PMS - Dental");
				CopierArguments copierArguments=CopierArguments.Parse(ForkReleases.GetFileCopierArguments(folderSource,1,folderDest+"\\",true,true).ToArray(),
					out string error);
				Assert.IsNotNull(copierArguments,error);
				StringAssert.Contains(copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName),"is not there");
				Directory.CreateDirectory(folderSource);
				StringAssert.Contains(copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName),"no release manifest");
				File.WriteAllText(Path.Combine(folderSource,ReleaseManifest.FILE_NAME),"synthetic");
				StringAssert.Contains(copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName),"The program folder is not there");
				Directory.CreateDirectory(folderDest);
				StringAssert.Contains(copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName),"not a program folder");
				File.WriteAllText(Path.Combine(folderDest,CodeBase.ProgramNames.ExeFileName),"synthetic");
				Assert.AreEqual("",copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName));
			}
			finally {
				try {
					Directory.Delete(folderRoot,true);
				}
				catch(IOException) {
				}
			}
		}

		///<summary>The copier's own code: Main reads its arguments with CopierArguments.Parse and GetFolderProblem before any window, with no
		///argument-count branches and no fixed folder; it stops only the processes of the program folder (F3), never a process by its name; the
		///project compiles the shared CopierArguments.cs.</summary>
		[TestMethod]
		public void Copier_ReadsItsArgumentsStrictly_AndStopsOnlyThePrograms() {
			string program=FileCopierStartTests.StripComments(TestPaths.ReadSource("UpdateFileCopier","Program.cs"));
			int indexParse=program.IndexOf("CopierArguments.Parse(arguments,out string error)",StringComparison.Ordinal);
			int indexFolders=program.IndexOf("copierArguments.GetFolderProblem(CodeBase.ProgramNames.ExeFileName)",StringComparison.Ordinal);
			int indexRun=program.IndexOf("Application.Run(",StringComparison.Ordinal);
			Assert.IsTrue(indexParse>0 && indexParse<indexFolders && indexFolders<indexRun,"Parsed and checked before the window runs.");
			Assert.AreEqual(1,program.Split(new[] { "Application.Run(" },StringSplitOptions.None).Length-1,"One way in.");
			Assert.IsFalse(program.Contains("arguments.Length"),"No argument-count branches.");
			Assert.IsFalse(program.Contains("DefaultInstallFolder"),"No fixed program folder.");
			Assert.IsFalse(program.Contains("DefaultAtoZFolderName"),"No fixed update folder.");
			string copier=FileCopierStartTests.StripComments(TestPaths.ReadSource("UpdateFileCopier","FormMain.cs"));
			Assert.IsFalse(copier.Contains("GetProcessesByName"),"No process is stopped by its name.");
			Assert.IsFalse(copier.Contains("KillProcess("),"Only KillProcessesInFolder.");
			string start=FileCopierStartTests.GetMethodBody(copier,"private void StartFileCopierThread(");
			CollectionAssert.AreEqual(new[] { "KillProcessesInFolder(" },Regex.Matches(start,@"Kill\w*\(").Select(x => x.Value).ToArray(),start);
			StringAssert.Contains(start,"KillProcessesInFolder(_destDirectory);");
			StringAssert.Contains(TestPaths.ReadSource("UpdateFileCopier","UpdateFileCopier.csproj"),
				@"<Compile Include=""..\OpenPmsDentalBusiness\Misc\ForkRelease\CopierArguments.cs"">");
		}
	}
}
