// The updater's Windows parts: the processes and services of the program folder, the program's restart in the caller's session, and the pipe
// (UPDATE-SVC, docs/specs/update-service.md sections 6.3, 6.5 and 6.6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using CodeBase;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	public class ProcessInspector:IProcessInspector {
		private readonly string _folderUpdater;

		public ProcessInspector(string folderUpdater) {
			_folderUpdater=folderUpdater;
		}

		public bool IsOtherServiceRunningFrom(string folderProgram) {
			string folderFull=Path.GetFullPath(folderProgram).TrimEnd('\\')+"\\";
			foreach(ServiceController serviceController in ServiceController.GetServices()) {
				using(serviceController) {
					try {
						if(serviceController.ServiceName.Equals(ProgramNames.UpdaterServiceName,StringComparison.OrdinalIgnoreCase)
							|| serviceController.Status==ServiceControllerStatus.Stopped)
						{
							continue;
						}
						string imagePath=GetImagePath(serviceController.ServiceName);
						if(imagePath!="" && imagePath.StartsWith(folderFull,StringComparison.OrdinalIgnoreCase)) {
							return true;
						}
					}
					catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception) {
						//A service that went away meanwhile.
					}
				}
			}
			return false;
		}

		///<summary>The service's program file from HKLM\SYSTEM\CurrentControlSet\Services\name\ImagePath, without quotes and arguments.</summary>
		internal static string GetImagePath(string serviceName) {
			using RegistryKey? registryKey=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+serviceName);
			string value=Environment.ExpandEnvironmentVariables(registryKey?.GetValue("ImagePath") as string??"").Trim();
			if(value.StartsWith("\"",StringComparison.Ordinal)) {
				int indexEnd=value.IndexOf('"',1);
				return indexEnd>0 ? value.Substring(1,indexEnd-1) : "";
			}
			int indexExe=value.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
			return indexExe>0 ? value.Substring(0,indexExe+4) : value;
		}

		private List<(Process process,string path)> GetProgramProcesses(string folderProgram) {
			string folderFull=Path.GetFullPath(folderProgram).TrimEnd('\\')+"\\";
			string folderUpdaterFull=Path.GetFullPath(_folderUpdater).TrimEnd('\\')+"\\";
			List<(Process process,string path)> listProcesses=new List<(Process process,string path)>();
			foreach(Process process in Process.GetProcesses()) {
				string path;
				try {
					path=process.MainModule?.FileName??"";
				}
				catch(Exception ex) when(ex is Win32Exception || ex is InvalidOperationException) {
					path="";
				}
				if(path!="" && path.StartsWith(folderFull,StringComparison.OrdinalIgnoreCase) && !path.StartsWith(folderUpdaterFull,StringComparison.OrdinalIgnoreCase)) {
					listProcesses.Add((process,path));
					continue;
				}
				process.Dispose();
			}
			return listProcesses;
		}

		public bool HasProcessInOtherSession(string folderProgram,int sessionId) {
			List<(Process process,string path)> listProcesses=GetProgramProcesses(folderProgram);
			try {
				return listProcesses.Any(x => x.process.SessionId!=sessionId);
			}
			finally {
				listProcesses.ForEach(x => x.process.Dispose());
			}
		}

		public void WaitForExitOrEnd(int processId,TimeSpan timeSpan) {
			try {
				using Process process=Process.GetProcessById(processId);
				if(!process.WaitForExit((int)timeSpan.TotalMilliseconds)) {
					process.Kill();
				}
			}
			catch(Exception ex) when(ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) {
				//Already gone.
			}
		}

		public void EndProcessesInSession(string folderProgram,int sessionId) {
			List<(Process process,string path)> listProcesses=GetProgramProcesses(folderProgram);
			foreach((Process process,string path) in listProcesses) {
				try {
					if(process.SessionId==sessionId) {
						process.Kill();
						process.WaitForExit(10000);
					}
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception) {
					//Ended meanwhile; the install renames a file it still holds.
				}
				finally {
					process.Dispose();
				}
			}
		}
	}

	///<summary>CreateProcessAsUser with the caller's duplicated primary token, on winsta0\default, its environment block, no arguments.</summary>
	public class UserProcessLauncher:IUserProcessLauncher {
		private const uint CREATE_UNICODE_ENVIRONMENT=0x00000400;

		public void Launch(UpdateCaller updateCaller,string pathExe) {
			if(updateCaller.Token is not SafeAccessTokenHandle safeAccessTokenHandle || safeAccessTokenHandle.IsInvalid) {
				throw new InvalidOperationException("No caller token.");
			}
			IntPtr environmentBlock=IntPtr.Zero;
			if(!CreateEnvironmentBlock(out environmentBlock,safeAccessTokenHandle,false)) {
				environmentBlock=IntPtr.Zero;
			}
			try {
				STARTUPINFO startupInfo=new STARTUPINFO();
				startupInfo.cb=Marshal.SizeOf<STARTUPINFO>();
				startupInfo.lpDesktop=@"winsta0\default";
				StringBuilder commandLine=new StringBuilder("\""+pathExe+"\"");
				if(!CreateProcessAsUserW(safeAccessTokenHandle,pathExe,commandLine,IntPtr.Zero,IntPtr.Zero,false,CREATE_UNICODE_ENVIRONMENT,environmentBlock,
					Path.GetDirectoryName(pathExe),ref startupInfo,out PROCESS_INFORMATION processInformation))
				{
					throw new Win32Exception(Marshal.GetLastWin32Error());
				}
				CloseHandle(processInformation.hThread);
				CloseHandle(processInformation.hProcess);
			}
			finally {
				if(environmentBlock!=IntPtr.Zero) {
					DestroyEnvironmentBlock(environmentBlock);
				}
			}
		}

		[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
		private struct STARTUPINFO {
			public int cb;
			public string? lpReserved;
			public string? lpDesktop;
			public string? lpTitle;
			public int dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;
			public short wShowWindow,cbReserved2;
			public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct PROCESS_INFORMATION {
			public IntPtr hProcess,hThread;
			public int dwProcessId,dwThreadId;
		}

		[DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern bool CreateProcessAsUserW(SafeAccessTokenHandle hToken,string lpApplicationName,StringBuilder lpCommandLine,IntPtr lpProcessAttributes,
			IntPtr lpThreadAttributes,bool bInheritHandles,uint dwCreationFlags,IntPtr lpEnvironment,string? lpCurrentDirectory,ref STARTUPINFO lpStartupInfo,
			out PROCESS_INFORMATION lpProcessInformation);

		[DllImport("userenv.dll",SetLastError=true)]
		private static extern bool CreateEnvironmentBlock(out IntPtr lpEnvironment,SafeAccessTokenHandle hToken,bool bInherit);

		[DllImport("userenv.dll",SetLastError=true)]
		private static extern bool DestroyEnvironmentBlock(IntPtr lpEnvironment);

		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool CloseHandle(IntPtr handle);
	}

	///<summary>The pipe \\.\pipe\OpenPmsDentalUpdater (design section 6.5): FirstPipeInstance (a squatter makes the service refuse to start), one
	///instance, SYSTEM and Administrators full, INTERACTIVE read and write, NETWORK denied. One request of at most 16 ASCII bytes, status or update;
	///anything else closes the connection. The answer is one line of the fixed list.</summary>
	public class PipeServer {
		private const uint TOKEN_DUPLICATE=0x0002;
		private const uint TOKEN_QUERY=0x0008;
		private const uint TOKEN_ASSIGN_PRIMARY=0x0001;
		private const uint TOKEN_ADJUST_DEFAULT=0x0080;
		private const uint TOKEN_ADJUST_SESSIONID=0x0100;
		private const uint MAXIMUM_ALLOWED=0x02000000;
		private readonly string _pipeName;
		private readonly UpdateRunner _updateRunner;
		private readonly Action<string> _actionLog;
		private readonly bool _doTakeToken;
		private volatile bool _isStopping;
		private NamedPipeServerStream? _namedPipeServerStream;

		///<param name="doTakeToken">The service: take the caller's token for the restart. The tests leave it false (no impersonation).</param>
		public PipeServer(string pipeName,UpdateRunner updateRunner,Action<string> actionLog,bool doTakeToken) {
			_pipeName=pipeName;
			_updateRunner=updateRunner;
			_actionLog=actionLog;
			_doTakeToken=doTakeToken;
		}

		public static PipeSecurity GetPipeSecurity() {
			PipeSecurity pipeSecurity=new PipeSecurity();
			pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,
				AccessControlType.Deny));
			pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),PipeAccessRights.FullControl,
				AccessControlType.Allow));
			pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.FullControl,
				AccessControlType.Allow));
			pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid,null),PipeAccessRights.ReadWrite,
				AccessControlType.Allow));
			return pipeSecurity;
		}

		///<summary>Creates the pipe; throws IOException or UnauthorizedAccessException when another process holds the name (FirstPipeInstance).
		///</summary>
		public void Open(PipeSecurity? pipeSecurity=null) {
			_namedPipeServerStream=NamedPipeServerStreamAcl.Create(_pipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.FirstPipeInstance,
				0,0,pipeSecurity??GetPipeSecurity());
		}

		///<summary>Serves requests until Stop. Each connection gets one answer.</summary>
		public void Run() {
			NamedPipeServerStream namedPipeServerStream=_namedPipeServerStream??throw new InvalidOperationException("Open the pipe first.");
			while(!_isStopping) {
				try {
					namedPipeServerStream.WaitForConnection();
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException) {
					if(_isStopping) {
						return;
					}
					_actionLog("pipe: "+ex.GetType().Name);
					Thread.Sleep(1000);
					continue;
				}
				PreparedUpdate? preparedUpdate=null;
				UpdateCaller? updateCaller=null;
				try {
					string request=SignerProtocol.ReadLine(namedPipeServerStream,UpdaterCodes.MAX_REQUEST_BYTES);
					UpdaterAnswer updaterAnswer;
					if(request==UpdaterCodes.REQUEST_STATUS) {
						updaterAnswer=_updateRunner.Status();
					}
					else if(request==UpdaterCodes.REQUEST_UPDATE) {
						updateCaller=GetCaller(namedPipeServerStream);
						updaterAnswer=_updateRunner.Prepare(updateCaller,out preparedUpdate);
					}
					else {
						throw new InvalidDataException("Not a request.");
					}
					SignerProtocol.WriteLine(namedPipeServerStream,updaterAnswer.Format());
					namedPipeServerStream.WaitForPipeDrain();
				}
				catch(Exception ex) when(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is Win32Exception || ex is InvalidOperationException) {//ObjectDisposedException: the service stops
					_actionLog("pipe: request closed ("+ex.GetType().Name+")");
				}
				finally {
					DisconnectQuietly(namedPipeServerStream);
				}
				if(preparedUpdate!=null && updateCaller!=null) {
					try {
						_updateRunner.Install(preparedUpdate,updateCaller);
					}
					finally {
						(updateCaller.Token as IDisposable)?.Dispose();
					}
				}
				else {
					(updateCaller?.Token as IDisposable)?.Dispose();
				}
			}
		}

		public void Stop() {
			_isStopping=true;
			_namedPipeServerStream?.Dispose();
		}

		///<summary>Also after a client that left before its answer: IsConnected is false then, and a pipe that was not disconnected takes nobody any more.</summary>
		private static void DisconnectQuietly(NamedPipeServerStream namedPipeServerStream) {
			try {
				namedPipeServerStream.Disconnect();
			}
			catch(Exception ex) when(ex is IOException || ex is InvalidOperationException) {
				//Disconnected already, or the service stops (ObjectDisposedException).
			}
		}

		///<summary>The caller's process, session (0 is refused by the checks) and, for the service, a primary token duplicated from the caller's
		///impersonation token.</summary>
		private UpdateCaller GetCaller(NamedPipeServerStream namedPipeServerStream) {
			UpdateCaller updateCaller=new UpdateCaller();
			if(!GetNamedPipeClientProcessId(namedPipeServerStream.SafePipeHandle,out uint processId)) {
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			updateCaller.ProcessId=(int)processId;
			updateCaller.SessionId=ProcessIdToSessionId(processId,out uint sessionId) ? (int)sessionId : 0;
			if(!_doTakeToken) {
				return updateCaller;
			}
			SafeAccessTokenHandle? safeAccessTokenHandlePrimary=null;
			namedPipeServerStream.RunAsClient(() => {
				if(!OpenThreadToken(GetCurrentThread(),TOKEN_DUPLICATE|TOKEN_QUERY,true,out SafeAccessTokenHandle safeAccessTokenHandleThread)) {
					return;
				}
				using(safeAccessTokenHandleThread) {
					//SecurityImpersonation (2), TokenPrimary (1).
					if(DuplicateTokenEx(safeAccessTokenHandleThread,TOKEN_ASSIGN_PRIMARY|TOKEN_DUPLICATE|TOKEN_QUERY|TOKEN_ADJUST_DEFAULT|TOKEN_ADJUST_SESSIONID,
						IntPtr.Zero,2,1,out SafeAccessTokenHandle safeAccessTokenHandleDuplicate))
					{
						safeAccessTokenHandlePrimary=safeAccessTokenHandleDuplicate;
					}
				}
			});
			updateCaller.Token=safeAccessTokenHandlePrimary;
			return updateCaller;
		}

		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool GetNamedPipeClientProcessId(SafePipeHandle handlePipe,out uint processId);

		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool ProcessIdToSessionId(uint processId,out uint sessionId);

		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentThread();

		[DllImport("advapi32.dll",SetLastError=true)]
		private static extern bool OpenThreadToken(IntPtr threadHandle,uint desiredAccess,bool openAsSelf,out SafeAccessTokenHandle tokenHandle);

		[DllImport("advapi32.dll",SetLastError=true)]
		private static extern bool DuplicateTokenEx(SafeAccessTokenHandle existingToken,uint desiredAccess,IntPtr tokenAttributes,int impersonationLevel,
			int tokenType,out SafeAccessTokenHandle newToken);
	}
}
