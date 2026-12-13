// The program's side of the updater service (UPDATE-SVC, docs/specs/update-service.md sections 6.5 and 8): is the service installed and
// running, which key does it trust (the registry value Users may read), and its pipe: "status" and "update", sent only after the pipe's server
// process is checked to be the service's. Blocks for up to its timeout: never call it on the UI thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using CodeBase;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace OpenPmsDentalBusiness {
	///<summary>The updater service as the program sees it.</summary>
	public class UpdaterServiceInfo {
		public bool IsInstalled;
		public bool IsRunning;
		///<summary>The service's process id, 0 when it is not running or cannot be read.</summary>
		public int ProcessId;
	}

	///<summary>The program's view of the updater: the seam Help > Update and the pull use; the tests answer it themselves.</summary>
	public interface IUpdaterProbe {
		UpdaterServiceInfo GetService();
		///<summary>The fingerprint (64 hex digits) of the key the updater trusts, "" when none or unreadable.</summary>
		string GetTrustedFingerprint();
		///<summary>Sends a request (status or update) and returns the answer; null when the pipe is not the service's or does not answer.</summary>
		UpdaterAnswer? Send(string request);
	}

	///<summary>Where the updater keeps the key it trusts (design section 6.2): SYSTEM and Administrators write, Users read.</summary>
	public static class UpdaterRegistry {
		public const string KEY_PATH=@"SOFTWARE\OpenPMS-Dental\Updater";
		public const string VALUE_TRUSTED_KEY="TrustedReleaseKey";
		public const string VALUE_TRUSTED_FINGERPRINT="TrustedFingerprint";
		public const string VALUE_TRUSTED_UTC="TrustedUtc";
	}

	public class UpdaterClient:IUpdaterProbe {
		private const uint SC_MANAGER_CONNECT=0x0001;
		private const uint SERVICE_QUERY_STATUS=0x0004;
		private const int SC_STATUS_PROCESS_INFO=0;
		private const int SERVICE_RUNNING=4;
		private const int ERROR_SERVICE_DOES_NOT_EXIST=1060;
		private readonly int _timeoutMs;

		public UpdaterClient(int timeoutMs=10000) {
			_timeoutMs=timeoutMs;
		}

		public UpdaterServiceInfo GetService() {
			UpdaterServiceInfo updaterServiceInfo=new UpdaterServiceInfo();
			IntPtr handleManager=OpenSCManagerW(null,null,SC_MANAGER_CONNECT);
			if(handleManager==IntPtr.Zero) {
				return updaterServiceInfo;
			}
			try {
				IntPtr handleService=OpenServiceW(handleManager,ProgramNames.UpdaterServiceName,SERVICE_QUERY_STATUS);
				if(handleService==IntPtr.Zero) {
					//ERROR_SERVICE_DOES_NOT_EXIST: not installed. Access denied: it exists, but its status is not readable here.
					updaterServiceInfo.IsInstalled=Marshal.GetLastWin32Error()!=ERROR_SERVICE_DOES_NOT_EXIST;
					return updaterServiceInfo;
				}
				try {
					updaterServiceInfo.IsInstalled=true;
					int[] arrayStatus=new int[9];//SERVICE_STATUS_PROCESS
					if(QueryServiceStatusEx(handleService,SC_STATUS_PROCESS_INFO,arrayStatus,arrayStatus.Length*4,out int bytesNeeded)) {
						updaterServiceInfo.IsRunning=arrayStatus[1]==SERVICE_RUNNING;
						updaterServiceInfo.ProcessId=updaterServiceInfo.IsRunning ? arrayStatus[7] : 0;
					}
				}
				finally {
					CloseServiceHandle(handleService);
				}
			}
			finally {
				CloseServiceHandle(handleManager);
			}
			return updaterServiceInfo;
		}

		public string GetTrustedFingerprint() {
			try {
				//The 64-bit view, where the 64-bit updater writes it.
				using RegistryKey registryKeyBase=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
				using RegistryKey? registryKey=registryKeyBase.OpenSubKey(UpdaterRegistry.KEY_PATH,writable:false);
				string value=registryKey?.GetValue(UpdaterRegistry.VALUE_TRUSTED_FINGERPRINT) as string??"";
				return ReleaseManifest.IsSha256Hex(value) ? value.ToLowerInvariant() : "";
			}
			catch(Exception ex) when(ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException) {
				return "";
			}
		}

		public UpdaterAnswer? Send(string request) {
			UpdaterServiceInfo updaterServiceInfo=GetService();
			if(!updaterServiceInfo.IsRunning || updaterServiceInfo.ProcessId==0) {
				return null;
			}
			try {
				using NamedPipeClientStream namedPipeClientStream=new NamedPipeClientStream(".",ProgramNames.UpdaterPipeName,PipeDirection.InOut,
					PipeOptions.None,TokenImpersonationLevel.Impersonation);
				namedPipeClientStream.Connect(_timeoutMs);
				//A user's own pipe of the same name is never trusted: its server must be the service's process.
				if(!GetNamedPipeServerProcessId(namedPipeClientStream.SafePipeHandle,out uint processIdServer)
					|| processIdServer!=(uint)updaterServiceInfo.ProcessId)
				{
					Logger.WriteLine("The updater pipe's server is not the updater service; nothing was sent.","Updater");
					return null;
				}
				//No read timeout (pipes have none): for update the service answers after its checks and the download; the caller is a worker thread.
				SignerProtocol.WriteLine(namedPipeClientStream,request);
				return UpdaterAnswer.Parse(SignerProtocol.ReadLine(namedPipeClientStream,64));
			}
			catch(Exception ex) when(ex is IOException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is InvalidDataException
				|| ex is InvalidOperationException)
			{
				Logger.WriteLine("The updater pipe did not answer: "+ex.GetType().Name,"Updater");
				return null;
			}
		}

		[DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern IntPtr OpenSCManagerW(string? machineName,string? databaseName,uint desiredAccess);

		[DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
		private static extern IntPtr OpenServiceW(IntPtr handleManager,string serviceName,uint desiredAccess);

		[DllImport("advapi32.dll",SetLastError=true)]
		private static extern bool QueryServiceStatusEx(IntPtr handleService,int infoLevel,int[] buffer,int bufferSize,out int bytesNeeded);

		[DllImport("advapi32.dll",SetLastError=true)]
		private static extern bool CloseServiceHandle(IntPtr handle);

		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool GetNamedPipeServerProcessId(SafePipeHandle handlePipe,out uint processId);
	}

	///<summary>What this computer's updater does with the published release (design section 8.1, Help > Update's "Updates here" row).</summary>
	public enum UpdaterReadiness {
		///<summary>The updater service is not installed: the next update, with an administrator, installs it.</summary>
		NotInstalled,
		///<summary>Installed, but it trusts no key, or not the published one: an administrator confirms it once (Trust Release Key).</summary>
		TrustNeeded,
		///<summary>It trusts the published key: updates need no administrator.</summary>
		WithoutAdministrator,
		///<summary>No release key is published: every update needs an administrator.</summary>
		NoKeyPublished,
	}

	public static class UpdaterReadinessRules {
		public static UpdaterReadiness Get(UpdaterServiceInfo updaterServiceInfo,string trustedFingerprint,ReleaseKeyRow? releaseKeyRow) {
			if(!updaterServiceInfo.IsInstalled) {
				return UpdaterReadiness.NotInstalled;
			}
			if(releaseKeyRow==null) {
				//Nothing published is signed without a key, so the updater refuses it whatever it trusts.
				return UpdaterReadiness.NoKeyPublished;
			}
			return trustedFingerprint==releaseKeyRow.Fingerprint ? UpdaterReadiness.WithoutAdministrator : UpdaterReadiness.TrustNeeded;
		}

		public static string Describe(UpdaterReadiness updaterReadiness,string trustedFingerprint) {
			switch(updaterReadiness) {
				case UpdaterReadiness.WithoutAdministrator:
					return "Without an administrator (the updater trusts key "+ReleaseKeys.ShortGroups(trustedFingerprint)+")";
				case UpdaterReadiness.TrustNeeded:
					return "With an administrator once: the updater does not trust the published key yet";
				case UpdaterReadiness.NoKeyPublished:
					return "With an administrator: no release key is published";
				default:
					return "With an administrator: the updater is not installed yet; the next update installs it";
			}
		}
	}
}
