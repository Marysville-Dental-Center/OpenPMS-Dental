// What the updater checks before an update, and the update itself (UPDATE-SVC, docs/specs/update-service.md sections 6.3, 6.4 and 6.6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	///<summary>Who asked for the update: the pipe client's process, its session, and its token (a primary token duplicated from the caller's,
	///to start the program again in that session; null in the tests).</summary>
	public class UpdateCaller {
		public int ProcessId;
		public int SessionId;
		public object? Token;
	}

	///<summary>The processes and services the checks look at, and the program's restart (the real ones in ProcessInspector and
	///UserProcessLauncher; recorders in the tests).</summary>
	public interface IProcessInspector {
		///<summary>True when a service other than the updater runs from the program folder (the HL7 service as LocalSystem, for example).</summary>
		bool IsOtherServiceRunningFrom(string folderProgram);
		///<summary>True when a program from the folder (not the updater's folder) runs in another session than sessionId.</summary>
		bool HasProcessInOtherSession(string folderProgram,int sessionId);
		///<summary>Waits for the process to end; ends it after the timeout.</summary>
		void WaitForExitOrEnd(int processId,TimeSpan timeSpan);
		///<summary>Ends every program of the folder (not the updater's folder) running in the session.</summary>
		void EndProcessesInSession(string folderProgram,int sessionId);
	}

	public interface IUserProcessLauncher {
		///<summary>Starts the program file, without arguments, in the caller's session with the caller's token. Never anything else, and nothing
		///as SYSTEM.</summary>
		void Launch(UpdateCaller updateCaller,string pathExe);
	}

	///<summary>An update whose every check passed and whose files are downloaded and checked, ready to install.</summary>
	public class PreparedUpdate {
		public ReleaseManifest Manifest=new ReleaseManifest();
		public string FolderDownload="";
	}

	///<summary>Runs the checks of section 6.3 in their order and installs. The trust (whose releases) is IReleaseTrust's; everything else here does
	///not change with it, the known-newer rule included.</summary>
	public class UpdateRunner {
		public const string PREF_UPDATE_IN_PROGRESS="UpdateInProgressOnComputerName";
		public const string PREF_UPDATE_SERVER_NAME="WebServiceServerName";
		private static readonly TimeSpan _timeSpanCallerExit=TimeSpan.FromSeconds(30);
		private readonly string _folderProgram;
		private readonly string _folderTemp;
		private readonly Func<IUpdaterDatabase?> _funcDatabase;
		private readonly IReleaseTrust _releaseTrust;
		private readonly IProcessInspector _processInspector;
		private readonly IUserProcessLauncher _userProcessLauncher;
		private readonly Func<string,bool> _funcIsThisComputer;
		private readonly Action<string> _actionLog;
		private readonly Func<string,ReleaseIdentity> _funcReadInstalled;
		private readonly object _lock=new object();
		///<summary>How often an update begins again because another release was published while it was read.</summary>
		private const int TRIES_WHEN_REPLACED=3;
		///<summary>WorkFolder.Begin: false when the service's own folder can't be used, or an update that was cut off could not be put back. Then no update is made.</summary>
		public bool IsFolderReady=true;
		private bool _isBusy;
		private string _lastFailedCode="";

		///<param name="funcDatabase">Opens the program's database (null when it cannot: no-database).</param>
		///<param name="funcReadInstalled">The installed build of the program folder: InstalledBuild.Read, or the tests' own.</param>
		public UpdateRunner(string folderProgram,string folderTemp,Func<IUpdaterDatabase?> funcDatabase,IReleaseTrust releaseTrust,
			IProcessInspector processInspector,IUserProcessLauncher userProcessLauncher,Func<string,bool> funcIsThisComputer,Action<string> actionLog,
			Func<string,ReleaseIdentity>? funcReadInstalled=null)
		{
			_funcReadInstalled=funcReadInstalled??InstalledBuild.Read;
			_folderProgram=folderProgram;
			_folderTemp=folderTemp;
			_funcDatabase=funcDatabase;
			_releaseTrust=releaseTrust;
			_processInspector=processInspector;
			_userProcessLauncher=userProcessLauncher;
			_funcIsThisComputer=funcIsThisComputer;
			_actionLog=actionLog;
		}

		public UpdaterAnswer Status() {
			lock(_lock) {
				if(_isBusy) {
					return UpdaterAnswer.Installing();
				}
				return _lastFailedCode=="" ? UpdaterAnswer.Idle() : UpdaterAnswer.LastFailed(_lastFailedCode);
			}
		}

		///<summary>The checks of 6.3, the download included. Refused with a code, or ok installing with the prepared update.</summary>
		public UpdaterAnswer Prepare(UpdateCaller updateCaller,out PreparedUpdate? preparedUpdate) {
			preparedUpdate=null;
			lock(_lock) {
				if(_isBusy) {
					return Refuse(UpdaterCodes.BUSY,"another request");
				}
				_isBusy=true;
			}
			try {
				UpdaterAnswer? updaterAnswer=null;
				for(int i=1;updaterAnswer==null;i++) {
					try {
						updaterAnswer=PrepareCore(updateCaller,out preparedUpdate);
					}
					catch(ReleaseReplacedException) when(i<TRIES_WHEN_REPLACED) {
						_actionLog("update: another release was published meanwhile; beginning again");
					}
					catch(ReleaseReplacedException) {
						updaterAnswer=Refuse(UpdaterCodes.BUSY,"another release was published each time");
					}
					catch(ReleaseBusyException ex) {
						updaterAnswer=Refuse(UpdaterCodes.BUSY,"the OpenPMS API asked to wait ("+ex.Message+")");
					}
				}
				if(!updaterAnswer.IsOk) {
					lock(_lock) {
						_isBusy=false;
						_lastFailedCode=updaterAnswer.Code;
					}
				}
				return updaterAnswer;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is MySqlConnector.MySqlException
				|| ex is InvalidOperationException || ex is System.Text.Json.JsonException || ex is System.Net.Http.HttpRequestException || ex is OperationCanceledException)
			{
				lock(_lock) {
					_isBusy=false;
					_lastFailedCode=UpdaterCodes.DOWNLOAD_FAILED;
				}
				_actionLog("update: "+ex.GetType().Name+" while checking");
				return UpdaterAnswer.Refused(UpdaterCodes.DOWNLOAD_FAILED);
			}
		}

		private UpdaterAnswer PrepareCore(UpdateCaller updateCaller,out PreparedUpdate? preparedUpdate) {
			preparedUpdate=null;
			if(updateCaller.SessionId<=0) {
				return Refuse(UpdaterCodes.OTHER_SESSION,"session 0");
			}
			if(!IsFolderReady) {
				return Refuse(UpdaterCodes.COPY_FAILED,"the service's folder can't be used, see its start");
			}
			//An update of this run whose files could not be put back: the kept ones must not be overwritten by the next.
			if(InterruptedInstall.PutBack(WorkFolder.GetPathMarker(_folderTemp),_folderProgram,WorkFolder.GetFolderKept(_folderTemp),_actionLog)==InterruptedInstallState.Failed) {
				return Refuse(UpdaterCodes.COPY_FAILED,"the update before could not be put back");
			}
			IUpdaterDatabase? updaterDatabase=_funcDatabase();
			if(updaterDatabase==null) {
				return Refuse(UpdaterCodes.NO_DATABASE,"no database");
			}
			using IDisposable? disposable=updaterDatabase as IDisposable;//the connection to the API; everything is read before the answer
			//1. Busy: a publish is writing the rows.
			if(updaterDatabase.GetPref(PREF_UPDATE_IN_PROGRESS).Trim()!="") {
				return Refuse(UpdaterCodes.BUSY,"a publish is in progress");
			}
			string? manifestBase64=updaterDatabase.GetPartBase64(ForkReleasePartTypeNumber.ProgramManifest);
			if(manifestBase64==null) {
				return Refuse(UpdaterCodes.NOTHING_TO_UPDATE,"nothing published");
			}
			byte[] arrayManifest;
			try {
				arrayManifest=Convert.FromBase64String(manifestBase64);
			}
			catch(FormatException) {
				return Refuse(UpdaterCodes.NOT_SIGNED,"the manifest row is not base64");
			}
			//2 and 3. The trust: the trusted key, then the signature over the manifest's bytes as read once.
			string? signatureRowText=ReleaseSigning.DecodeRow(updaterDatabase.GetPartBase64(ForkReleasePartTypeNumber.ProgramManifestSignature));
			ReleaseTrustResult releaseTrustResult=_releaseTrust.CheckManifest(arrayManifest,signatureRowText);
			if(!releaseTrustResult.IsTrusted) {
				return Refuse(releaseTrustResult.RefusalCode,releaseTrustResult.Detail);
			}
			//Parsed from the very bytes whose signature was checked.
			ReleaseManifest releaseManifest;
			try {
				releaseManifest=ReleaseManifest.Parse(new UTF8Encoding(false,true).GetString(arrayManifest));
			}
			catch(Exception ex) when(ex is FormatException || ex is ArgumentException) {
				return Refuse(UpdaterCodes.CHECK_FAILED,"the signed manifest does not parse");
			}
			if(!releaseManifest.IsOurProduct()) {
				return Refuse(UpdaterCodes.CHECK_FAILED,"another product");
			}
			//4. The decision, and known newer: independent of the trust.
			ReleaseIdentity releaseIdentityInstalled=_funcReadInstalled(_folderProgram);
			string updateServerName=updaterDatabase.GetPref(PREF_UPDATE_SERVER_NAME);
			UpdateServerRole updateServerRole=ForkReleases.GetUpdateServerRole(updateServerName,_funcIsThisComputer);
			ReleaseDecision releaseDecision=ForkReleases.Decide(releaseManifest,"",releaseIdentityInstalled,updateServerRole,isDebugBuild:false,updateServerName);
			if(releaseManifest.BuildId==releaseIdentityInstalled.BuildId) {
				return Refuse(UpdaterCodes.NOTHING_TO_UPDATE,"the installed build is the published one");
			}
			if(releaseDecision.Action==ReleaseAction.RefuseOtherRuntime || releaseDecision.Action==ReleaseAction.RefuseUnreadable) {
				return Refuse(UpdaterCodes.CHECK_FAILED,"another runtime or architecture");
			}
			if(releaseDecision.Action!=ReleaseAction.Pull || !ForkReleases.IsKnownNewer(releaseManifest,releaseIdentityInstalled)) {
				return Refuse(UpdaterCodes.NOT_NEWER,"release "+releaseManifest.ReleaseVersion+" is not known to be newer than "+releaseIdentityInstalled);
			}
			//6. Nothing under the updater's folder, and the copier's path rules.
			List<ReleaseManifestFile> listFiles=releaseManifest.ListFiles.ToList();
			if(releaseManifest.RuntimePart!=null) {
				listFiles.AddRange(releaseManifest.RuntimePart.ListFiles);
			}
			if(listFiles.Any(x => ProgramFolderRules.IsUnderUpdaterFolder(x.RelativePath))) {
				return Refuse(UpdaterCodes.UPDATER_PATH,"a path under the updater's folder");
			}
			if(listFiles.Any(x => !ReleaseManifest.IsSafeRelativePath(x.RelativePath))) {
				return Refuse(UpdaterCodes.CHECK_FAILED,"an unsafe path");
			}
			foreach(string specialDir in ReleaseInstaller.ListSpecialDirs) {
				DirectoryInfo directoryInfo=new DirectoryInfo(Path.Combine(_folderProgram,specialDir));
				if(directoryInfo.Exists && directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
					return Refuse(UpdaterCodes.CHECK_FAILED,"a reparse point in the program folder");
				}
			}
			//5. The files: downloaded into a new folder of the service's own temporary folder and checked in full.
			string folderDownload=Path.Combine(_folderTemp,"download-"+Guid.NewGuid().ToString("N"));
			ReleaseDownloadResult releaseDownloadResult;
			try {
				releaseDownloadResult=ForkReleases.DownloadAndVerify(new UpdaterRowSource(updaterDatabase,manifestBase64),folderDownload,releaseIdentityInstalled,_folderProgram);
			}
			catch {
				DeleteFolder(folderDownload);
				throw;
			}
			if(!releaseDownloadResult.IsOk) {
				DeleteFolder(folderDownload);
				return Refuse(UpdaterCodes.CHECK_FAILED,string.Join(" | ",releaseDownloadResult.ListProblems.Take(3)));
			}
			ReleaseTrustResult releaseTrustResultFiles=_releaseTrust.CheckFiles(folderDownload,releaseManifest);
			if(!releaseTrustResultFiles.IsTrusted) {
				DeleteFolder(folderDownload);
				return Refuse(releaseTrustResultFiles.RefusalCode,releaseTrustResultFiles.Detail);
			}
			//The manifest row must still be the one whose signature was checked.
			try {
				if(!updaterDatabase.IsStillPublished(manifestBase64)) {
					DeleteFolder(folderDownload);
					return Refuse(UpdaterCodes.BUSY,"the manifest changed during the download");
				}
			}
			catch {
				DeleteFolder(folderDownload);
				throw;
			}
			//7 and 8. Nobody else's work is cut off.
			if(_processInspector.IsOtherServiceRunningFrom(_folderProgram)) {
				DeleteFolder(folderDownload);
				return Refuse(UpdaterCodes.OTHER_SERVICE,"another service runs from the program folder");
			}
			if(_processInspector.HasProcessInOtherSession(_folderProgram,updateCaller.SessionId)) {
				DeleteFolder(folderDownload);
				return Refuse(UpdaterCodes.OTHER_SESSION,"the program runs in another session");
			}
			preparedUpdate=new PreparedUpdate { Manifest=releaseManifest,FolderDownload=folderDownload };
			_actionLog("update: release "+releaseManifest.ReleaseVersion+" build "+Short(releaseManifest.BuildId)+" checked; installing for session "
				+updateCaller.SessionId);
			return UpdaterAnswer.Installing();
		}

		///<summary>After "ok installing" was answered: waits for the caller to exit (ends it after 30 seconds), ends the program's processes of its
		///session, installs with ReleaseInstaller (a file in use is renamed and replaced), and starts the program again in the caller's session.
		///</summary>
		public ReleaseInstallOutcome Install(PreparedUpdate preparedUpdate,UpdateCaller updateCaller) {
			ReleaseInstallOutcome releaseInstallOutcome=ReleaseInstallOutcome.CopyFailed;
			try {
				_processInspector.WaitForExitOrEnd(updateCaller.ProcessId,_timeSpanCallerExit);
				_processInspector.EndProcessesInSession(_folderProgram,updateCaller.SessionId);
				ReleaseInstaller releaseInstaller=new ReleaseInstaller(preparedUpdate.FolderDownload,_folderProgram,Path.Combine(_folderTemp,WorkFolder.INSTALL_FOLDER_NAME));
				releaseInstaller.DoReplaceFilesInUse=true;
				releaseInstaller.PathMarker=WorkFolder.GetPathMarker(_folderTemp);
				ReleaseInstallResult releaseInstallResult=releaseInstaller.Install();
				releaseInstallOutcome=releaseInstallResult.Outcome;
				_actionLog("update: release "+preparedUpdate.Manifest.ReleaseVersion+" build "+Short(preparedUpdate.Manifest.BuildId)+": "+releaseInstallOutcome);
				lock(_lock) {
					_lastFailedCode=releaseInstallOutcome==ReleaseInstallOutcome.Installed ? ""
						: releaseInstallOutcome==ReleaseInstallOutcome.VerifyFailed ? UpdaterCodes.CHECK_FAILED : UpdaterCodes.COPY_FAILED;
				}
			}
			finally {
				DeleteFolder(preparedUpdate.FolderDownload);
				lock(_lock) {
					_isBusy=false;
				}
			}
			//The program again, whatever happened: it shows this computer's state and offers the administrator's way when it is still old.
			try {
				_userProcessLauncher.Launch(updateCaller,Path.Combine(_folderProgram,ProgramNames.ExeFileName));
			}
			catch(Exception ex) when(ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) {
				_actionLog("update: the program could not be started again ("+ex.GetType().Name+")");
			}
			return releaseInstallOutcome;
		}

		private UpdaterAnswer Refuse(string code,string detail) {
			_actionLog("update: refused "+code+" ("+detail+")");
			return UpdaterAnswer.Refused(code);
		}

		private static string Short(string buildId) {
			return buildId.Length>12 ? buildId.Substring(0,12) : buildId;
		}

		private static void DeleteFolder(string folder) {
			try {
				if(Directory.Exists(folder)) {
					Directory.Delete(folder,true);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//Deleted at the next start (the service empties its temporary folder).
			}
		}
	}
}
