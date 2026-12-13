// The pull's last step end to end (UPDATE-CHECK, docs/specs/update-check.md section 9): the real UpdateFileCopier of this build, copied with
// its runtime as PrefL.OpenFileCopier copies it, gets the command line the program builds (ForkReleases.GetFileCopierArguments, a program
// folder ending in a backslash, quoted by .NET as for ShellExecute) and the line of releases 0.1 to 0.3.1, and copies a verified release into
// a synthetic program folder. It stops a process that runs from that folder and leaves one of the same name in another folder running (F3).
// The copier runs on a desktop of its own (never the person's screen), as the invoker (__COMPAT_LAYER=RunAsInvoker, so no consent prompt),
// with its temp folder inside the test's folder. Every folder is under the temp folder; no database; nothing is clicked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;

namespace ReleaseFlowTests {
	[TestClass]
	[DoNotParallelize]
	public class CopierEndToEndTests {
		///<summary>F1, F2 and F3 with the real copier: the program's arguments, the folder ending in a backslash, a copy that ends with the new
		///release's files and manifest in the program folder and exit code 0; the process running from the program folder is stopped, the one
		///of the same name elsewhere is not.</summary>
		[TestMethod]
		public void RealCopier_WithTheProgramsArguments_CopiesTheRelease_AndStopsOnlyTheFoldersProcesses() {
			RunScenario(isLegacyLine:false);
		}

		///<summary>F2 with the real copier: the line of releases 0.1 to 0.3.1 (three arguments as Windows splits it) is repaired and the copy
		///happens, so a workstation on one of those releases updates to a fixed release with the pull it already has.</summary>
		[TestMethod]
		public void RealCopier_WithTheLineOfReleases0_1To0_3_1_CopiesTheRelease() {
			RunScenario(isLegacyLine:true);
		}

		private static void RunScenario(bool isLegacyLine) {
			string configuration=Path.GetFileName(Path.GetDirectoryName(typeof(CopierEndToEndTests).Assembly.Location));
			string folderCopierBuild=Path.Combine(TestPaths.RepoRoot,"UpdateFileCopier","bin",configuration);
			string folderProgramBuild=Path.Combine(TestPaths.RepoRoot,"OpenPmsDental","bin",configuration);
			BuildOutput.RequireFile(Path.Combine(folderCopierBuild,"UpdateFileCopier.exe"),"UpdateFileCopier ("+configuration+"|x64) is not built.");
			BuildOutput.RequireFile(Path.Combine(folderProgramBuild,"OpenPmsDental.deps.json"),"OpenPmsDental ("+configuration+"|x64) is not built.");
			string folderRoot=TestPaths.NewTempFolder(isLegacyLine?"copier_e2e_legacy":"copier_e2e");
			Process processInFolder=null;
			Process processElsewhere=null;
			try {
				string folderInstall=Path.Combine(folderRoot,"Program Files","Open PMS - Dental");
				string folderBuild=Path.Combine(folderRoot,"build");
				string folderTemp=Path.Combine(folderRoot,"temp");
				string folderDownload=Path.Combine(folderTemp,"openpms-dental","ForkRelease");
				string folderCopier=Path.Combine(folderTemp,"openpms-dental",ForkReleases.FILE_COPIER_FOLDER_NAME);
				string folderElsewhere=Path.Combine(folderRoot,"elsewhere");
				SyntheticBuild.Write(folderInstall,"10.0.15");
				SyntheticBuild.Write(folderBuild,"10.0.15",programSalt:"new");
				//The release as the update server publishes it and the pull extracts it: the program part only, since the runtime is the same.
				ReleaseRuntimePart releaseRuntimePart=ForkReleases.GetRuntimePart(folderBuild);
				ForkReleases.BuildRuntimeArchive(folderBuild,releaseRuntimePart);
				ReleaseIdentity releaseIdentity=new ReleaseIdentity { ReleaseVersion="1.0",BuildId=ForkReleases.ComputeBuildId(folderBuild),
					Runtime=ReleaseRuntime.GetRunning() };
				ReleaseManifest releaseManifest=ForkReleases.BuildRelease(folderBuild,releaseIdentity,"SERVER1",DateTime.UtcNow,out byte[] arrayArchive,
					releaseRuntimePart);
				List<string> listProblems=ForkReleases.ExtractArchive(arrayArchive,folderDownload,releaseManifest);
				Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
				string pathCopier=ForkReleases.CopyFileCopier(folderCopierBuild,folderCopier,folderProgramBuild);
				//F3: a process that runs from the program folder, and one of the same name in another folder.
				bool doKill=!isLegacyLine;
				if(doKill) {
					processInFolder=StartWaiter(folderInstall);
					processElsewhere=StartWaiter(folderElsewhere);
				}
				string arguments;
				if(isLegacyLine) {
					arguments=CopierCommandLineTests.BuildLegacyLine(folderDownload,Environment.ProcessId,folderInstall+"\\",false,false,"127.0.0.1",
						"opms_synthetic","synthetic_user","");
					Assert.AreEqual(3,CopierCommandLineTests.SplitAsWindows(arguments).Length,"The line of 0.1 to 0.3.1 joins into three arguments.");
				}
				else {
					List<string> listArguments=ForkReleases.GetFileCopierArguments(folderDownload,Environment.ProcessId,folderInstall+"\\",doKill,false,
						"127.0.0.1","opms_synthetic","synthetic_user","");
					arguments=CopierCommandLineTests.GetCommandLineArguments(ForkReleases.GetFileCopierStartInfo(pathCopier,listArguments));
					Assert.AreEqual(9,CopierCommandLineTests.SplitAsWindows(arguments).Length);
				}
				HiddenDesktopRun hiddenDesktopRun=HiddenDesktopRun.Run(pathCopier,arguments,folderCopier,folderTemp,TimeSpan.FromSeconds(90));
				Assert.IsFalse(hiddenDesktopRun.IsTimedOut,"The copier did not finish. Its windows: "+hiddenDesktopRun.WindowTexts);
				Assert.AreEqual(0,hiddenDesktopRun.ExitCode,"Its windows: "+hiddenDesktopRun.WindowTexts);
				Assert.AreEqual("synthetic program new",File.ReadAllText(Path.Combine(folderInstall,"OpenPmsDental.dll")),"The new release's file.");
				Assert.AreEqual("synthetic helper new",File.ReadAllText(Path.Combine(folderInstall,"Helper32","OpenPmsDentalHelper32.dll")));
				Assert.AreEqual(File.ReadAllText(Path.Combine(folderDownload,ReleaseManifest.FILE_NAME)),
					File.ReadAllText(Path.Combine(folderInstall,ReleaseManifest.FILE_NAME)),"The release manifest is written last.");
				Assert.AreEqual(0,releaseManifest.VerifyFolder(folderInstall).Count(x => !x.StartsWith("Not in the manifest:",StringComparison.Ordinal)),
					string.Join("\r\n",releaseManifest.VerifyFolder(folderInstall)));
				if(doKill) {
					Assert.IsTrue(processInFolder.WaitForExit(10000),"The process that runs from the program folder is stopped.");
					Assert.IsFalse(processElsewhere.HasExited,"A process of the same name in another folder keeps running.");
				}
			}
			finally {
				StopQuietly(processInFolder);
				StopQuietly(processElsewhere);
				for(int i=0;i<20;i++) {
					try {
						Directory.Delete(folderRoot,true);
						break;
					}
					catch(IOException) {
						System.Threading.Thread.Sleep(250);
					}
					catch(UnauthorizedAccessException) {
						System.Threading.Thread.Sleep(250);
					}
				}
			}
		}

		///<summary>Starts a copy of Windows' ping.exe, named UpdChkWaiter.exe, from the folder: a harmless process that runs for two minutes without a
		///window. The name is the test's own, so nothing else on the computer is ever touched.</summary>
		private static Process StartWaiter(string folder) {
			Directory.CreateDirectory(folder);
			string path=Path.Combine(folder,"UpdChkWaiter.exe");
			File.Copy(Path.Combine(Environment.SystemDirectory,"PING.EXE"),path,true);
			ProcessStartInfo processStartInfo=new ProcessStartInfo(path);
			processStartInfo.ArgumentList.Add("-n");
			processStartInfo.ArgumentList.Add("120");
			processStartInfo.ArgumentList.Add("127.0.0.1");
			processStartInfo.UseShellExecute=false;
			processStartInfo.CreateNoWindow=true;
			processStartInfo.RedirectStandardOutput=true;
			Process process=Process.Start(processStartInfo);
			process.BeginOutputReadLine();
			return process;
		}

		private static void StopQuietly(Process process) {
			if(process==null) {
				return;
			}
			try {
				if(!process.HasExited) {
					process.Kill();
					process.WaitForExit(5000);
				}
			}
			catch(InvalidOperationException) {
				//It ended meanwhile.
			}
			catch(Win32Exception) {
				//It is ending.
			}
			finally {
				process.Dispose();
			}
		}
	}

	///<summary>Runs a program on a new desktop of its own (CreateDesktop, then CreateProcess with lpDesktop), so its windows never reach the
	///person's screen, with __COMPAT_LAYER=RunAsInvoker (no consent prompt for a requireAdministrator manifest) and TEMP and TMP set to the given
	///folder. Waits for it to end; on a timeout it reads the texts of the program's windows (WM_GETTEXT) and ends it. Sends no input.</summary>
	internal sealed class HiddenDesktopRun {
		public bool IsTimedOut;
		public int ExitCode;
		public string WindowTexts="";

		private const uint GENERIC_ALL=0x10000000;
		private const uint CREATE_UNICODE_ENVIRONMENT=0x00000400;
		private const uint WAIT_TIMEOUT=0x00000102;
		private const uint WM_GETTEXT=0x000D;
		private const uint SMTO_ABORTIFHUNG=0x0002;

		[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
		private struct STARTUPINFO {
			public int cb;
			public string lpReserved;
			public string lpDesktop;
			public string lpTitle;
			public int dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;
			public short wShowWindow,cbReserved2;
			public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct PROCESS_INFORMATION {
			public IntPtr hProcess,hThread;
			public int dwProcessId,dwThreadId;
		}

		private delegate bool EnumWindowsProc(IntPtr hWnd,IntPtr lParam);

		[DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern IntPtr CreateDesktop(string lpszDesktop,IntPtr lpszDevice,IntPtr pDevmode,int dwFlags,uint dwDesiredAccess,IntPtr lpsa);
		[DllImport("user32.dll",SetLastError=true)]
		private static extern bool CloseDesktop(IntPtr hDesktop);
		[DllImport("user32.dll")]
		private static extern bool EnumDesktopWindows(IntPtr hDesktop,EnumWindowsProc lpfn,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumChildWindows(IntPtr hWndParent,EnumWindowsProc lpEnumFunc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint lpdwProcessId);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr SendMessageTimeout(IntPtr hWnd,uint msg,IntPtr wParam,StringBuilder lParam,uint fuFlags,uint uTimeout,out IntPtr lpdwResult);
		[DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern bool CreateProcess(string lpApplicationName,StringBuilder lpCommandLine,IntPtr lpProcessAttributes,IntPtr lpThreadAttributes,
			bool bInheritHandles,uint dwCreationFlags,IntPtr lpEnvironment,string lpCurrentDirectory,ref STARTUPINFO lpStartupInfo,
			out PROCESS_INFORMATION lpProcessInformation);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern uint WaitForSingleObject(IntPtr hHandle,uint dwMilliseconds);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool GetExitCodeProcess(IntPtr hProcess,out int lpExitCode);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool TerminateProcess(IntPtr hProcess,uint uExitCode);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool CloseHandle(IntPtr hObject);

		public static HiddenDesktopRun Run(string pathExe,string arguments,string folderWorking,string folderTemp,TimeSpan timeSpanTimeout) {
			Directory.CreateDirectory(folderTemp);
			HiddenDesktopRun hiddenDesktopRun=new HiddenDesktopRun();
			string desktopName="releaseflow_"+Guid.NewGuid().ToString("N").Substring(0,12);
			IntPtr intPtrDesktop=CreateDesktop(desktopName,IntPtr.Zero,IntPtr.Zero,0,GENERIC_ALL,IntPtr.Zero);
			if(intPtrDesktop==IntPtr.Zero) {
				throw new Win32Exception(Marshal.GetLastWin32Error(),"CreateDesktop");
			}
			IntPtr intPtrEnvironment=IntPtr.Zero;
			try {
				intPtrEnvironment=Marshal.StringToHGlobalUni(BuildEnvironmentBlock(folderTemp));
				STARTUPINFO startupInfo=new STARTUPINFO();
				startupInfo.cb=Marshal.SizeOf(typeof(STARTUPINFO));
				startupInfo.lpDesktop=desktopName;
				StringBuilder stringBuilderCommand=new StringBuilder("\""+pathExe+"\" "+arguments);
				if(!CreateProcess(pathExe,stringBuilderCommand,IntPtr.Zero,IntPtr.Zero,false,CREATE_UNICODE_ENVIRONMENT,intPtrEnvironment,folderWorking,
					ref startupInfo,out PROCESS_INFORMATION processInformation))
				{
					throw new Win32Exception(Marshal.GetLastWin32Error(),"CreateProcess "+pathExe);
				}
				try {
					if(WaitForSingleObject(processInformation.hProcess,(uint)timeSpanTimeout.TotalMilliseconds)==WAIT_TIMEOUT) {
						hiddenDesktopRun.IsTimedOut=true;
						hiddenDesktopRun.WindowTexts=ReadWindowTexts(intPtrDesktop,(uint)processInformation.dwProcessId);
						TerminateProcess(processInformation.hProcess,1);
						WaitForSingleObject(processInformation.hProcess,10000);
					}
					GetExitCodeProcess(processInformation.hProcess,out hiddenDesktopRun.ExitCode);
				}
				finally {
					CloseHandle(processInformation.hThread);
					CloseHandle(processInformation.hProcess);
				}
			}
			finally {
				if(intPtrEnvironment!=IntPtr.Zero) {
					Marshal.FreeHGlobal(intPtrEnvironment);
				}
				CloseDesktop(intPtrDesktop);
			}
			return hiddenDesktopRun;
		}

		///<summary>This process's environment with __COMPAT_LAYER=RunAsInvoker and TEMP and TMP set to folderTemp, sorted by name as Windows wants
		///it, each entry ending in a null character and the block in another.</summary>
		private static string BuildEnvironmentBlock(string folderTemp) {
			SortedDictionary<string,string> dictionary=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(DictionaryEntry dictionaryEntry in Environment.GetEnvironmentVariables()) {
				dictionary[(string)dictionaryEntry.Key]=(string)dictionaryEntry.Value;
			}
			dictionary["__COMPAT_LAYER"]="RunAsInvoker";
			dictionary["TEMP"]=folderTemp;
			dictionary["TMP"]=folderTemp;
			StringBuilder stringBuilder=new StringBuilder();
			foreach(KeyValuePair<string,string> keyValuePair in dictionary) {
				stringBuilder.Append(keyValuePair.Key).Append('=').Append(keyValuePair.Value).Append('\0');
			}
			stringBuilder.Append('\0');
			return stringBuilder.ToString();
		}

		private static string ReadWindowTexts(IntPtr intPtrDesktop,uint processId) {
			List<string> listTexts=new List<string>();
			EnumDesktopWindows(intPtrDesktop,(hWnd,lParam) => {
				GetWindowThreadProcessId(hWnd,out uint processIdWindow);
				if(processIdWindow!=processId) {
					return true;
				}
				listTexts.Add(GetText(hWnd));
				EnumChildWindows(hWnd,(hWndChild,lParamChild) => {
					string text=GetText(hWndChild);
					if(text!="") {
						listTexts.Add(text);
					}
					return true;
				},IntPtr.Zero);
				return true;
			},IntPtr.Zero);
			return string.Join(" | ",listTexts);
		}

		private static string GetText(IntPtr hWnd) {
			StringBuilder stringBuilder=new StringBuilder(4096);
			SendMessageTimeout(hWnd,WM_GETTEXT,(IntPtr)stringBuilder.Capacity,stringBuilder,SMTO_ABORTIFHUNG,1000,out IntPtr _);
			return stringBuilder.ToString();
		}
	}
}
