// The updater's elevated steps: install (build Updater\, register and start the service, open the log folder, then the trust step), trust
// (the one key it trusts, after an administrator's Yes) and uninstall (UPDATE-SVC, docs/specs/update-service.md section 6.2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text.Json;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalUpdater {
	///<summary>Registers the service (sc.exe, as ServicesHelper does for HL7) and starts and stops it; a recorder in the tests.</summary>
	public interface IServiceRegistrar {
		bool IsRegistered();
		void Stop();
		///<summary>Creates the service, or points it at the program file again: start auto, LocalSystem, failure actions restart, and a security
		///descriptor that lets Users query its status only.</summary>
		void Register(string pathExe);
		void Start();
		///<summary>From now on Windows doesn't start the service by itself, until Register.</summary>
		void SetStartManual();
		void Delete();
		///<summary>The program file that the registered service runs, "" when none is registered.</summary>
		string GetPathExe();
	}

	public class ScServiceRegistrar:IServiceRegistrar {
		///<summary>SYSTEM and Administrators as Windows gives them; the Users group may query the status only (LC).</summary>
		public const string SERVICE_SDDL="D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;LC;;;BU)";
		private readonly Action<string> _actionLog;

		public ScServiceRegistrar(Action<string> actionLog) {
			_actionLog=actionLog;
		}

		public bool IsRegistered() {
			return ServiceController.GetServices().Any(x => {
				using(x) {
					return x.ServiceName.Equals(ProgramNames.UpdaterServiceName,StringComparison.OrdinalIgnoreCase);
				}
			});
		}

		public void Stop() {
			if(!IsRegistered()) {
				return;
			}
			using ServiceController serviceController=new ServiceController(ProgramNames.UpdaterServiceName);
			if(serviceController.Status!=ServiceControllerStatus.Stopped) {
				if(serviceController.Status!=ServiceControllerStatus.StopPending) {//it was told already: only wait
					serviceController.Stop();
				}
				serviceController.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(60));
			}
		}

		public void Register(string pathExe) {
			string binPath="\""+pathExe+"\" service";
			if(IsRegistered()) {
				RunSc("config",ProgramNames.UpdaterServiceName,"binPath=",binPath,"start=","auto","obj=","LocalSystem");
			}
			else {
				RunSc("create",ProgramNames.UpdaterServiceName,"binPath=",binPath,"start=","auto","obj=","LocalSystem","DisplayName=",
					"Open PMS - Dental Updater");
			}
			RunSc("description",ProgramNames.UpdaterServiceName,"Installs releases of Open PMS - Dental signed with the office's release key.");
			RunSc("failure",ProgramNames.UpdaterServiceName,"reset=","86400","actions=","restart/60000/restart/60000/restart/60000");
			RunSc("sdset",ProgramNames.UpdaterServiceName,SERVICE_SDDL);
		}

		public void Start() {
			using ServiceController serviceController=new ServiceController(ProgramNames.UpdaterServiceName);
			if(serviceController.Status==ServiceControllerStatus.StopPending) {
				serviceController.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(60));
			}
			if(serviceController.Status!=ServiceControllerStatus.Running) {
				serviceController.Start();
				serviceController.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(60));
			}
		}

		public void Delete() {
			if(IsRegistered()) {
				Stop();
				RunSc("delete",ProgramNames.UpdaterServiceName);
			}
		}

		public void SetStartManual() {
			RunSc("config",ProgramNames.UpdaterServiceName,"start=","demand");
		}

		public string GetPathExe() {
			return IsRegistered() ? ProcessInspector.GetImagePath(ProgramNames.UpdaterServiceName) : "";
		}

		private void RunSc(params string[] arrayArgs) {
			using Process process=new Process();
			process.StartInfo.FileName=Path.Combine(Environment.SystemDirectory,"sc.exe");
			foreach(string arg in arrayArgs) {
				process.StartInfo.ArgumentList.Add(arg);
			}
			process.StartInfo.UseShellExecute=false;
			process.StartInfo.CreateNoWindow=true;
			process.Start();
			process.WaitForExit(60000);
			if(process.ExitCode!=0) {
				_actionLog("sc "+arrayArgs[0]+": exit code "+process.ExitCode.ToString(CultureInfo.InvariantCulture));
				throw new InvalidOperationException("sc "+arrayArgs[0]+" failed with exit code "+process.ExitCode.ToString(CultureInfo.InvariantCulture)+".");
			}
		}
	}

	public static class UpdaterSetup {
		public const int EXIT_OK=0;
		public const int EXIT_NOT_UNDER_PROGRAM_FILES=10;
		public const int EXIT_FILE_MISMATCH=11;
		public const int EXIT_COPY_FAILED=12;
		public const int EXIT_SERVICE_FAILED=13;
		///<summary>Updater\ is a junction or a link.</summary>
		public const int EXIT_UPDATER_IS_LINK=14;
		public const int EXIT_NOT_TRUSTED=20;
		public const int EXIT_NO_KEY=21;
		public const int EXIT_NO_DATABASE=22;
		///<summary>How long the install step waits for the files of the old service, and how often it looks. Windows calls a service stopped a moment before its process has ended.</summary>
		public const int WAIT_FILES_MS=30000;
		public const int WAIT_FILES_STEP_MS=250;
		private const string NEW_SUFFIX=".new";

		///<summary>The files Updater\ holds: the updater's own four and its number, and every runtime and native asset its .deps.json names (the runtime, CodeBase,
		///DataConnectionBase and their packages), by file name. Throws InvalidDataException for a .deps.json this does not read.</summary>
		public static List<string> GetUpdaterFiles(string folderSource) {
			string baseName=Path.GetFileNameWithoutExtension(ProgramNames.UpdaterExeFileName);
			List<string> listFiles=new List<string> { baseName+".exe",baseName+".dll",baseName+".runtimeconfig.json",baseName+".deps.json" };
			if(File.Exists(Path.Combine(folderSource,ForkReleases.UPDATER_NUMBER_FILE_NAME))) {
				listFiles.Add(ForkReleases.UPDATER_NUMBER_FILE_NAME);
			}
			string pathDeps=Path.Combine(folderSource,baseName+".deps.json");
			try {
				using JsonDocument jsonDocument=JsonDocument.Parse(File.ReadAllBytes(pathDeps));
				JsonElement root=jsonDocument.RootElement;
				string target=root.GetProperty("runtimeTarget").GetProperty("name").GetString()??"";
				foreach(JsonProperty jsonPropertyLibrary in root.GetProperty("targets").GetProperty(target).EnumerateObject()) {
					foreach(string section in new[] { "runtime","native" }) {
						if(!jsonPropertyLibrary.Value.TryGetProperty(section,out JsonElement elementSection)) {
							continue;
						}
						foreach(JsonProperty jsonPropertyAsset in elementSection.EnumerateObject()) {
							string fileName=jsonPropertyAsset.Name.Split('/').Last();
							if(fileName.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || fileName=="") {
								throw new InvalidDataException("A file name in the updater's .deps.json is not one.");
							}
							listFiles.Add(fileName);
						}
					}
				}
			}
			catch(Exception ex) when(ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) {
				throw new InvalidDataException("The updater's .deps.json is not readable: "+ex.Message,ex);
			}
			return listFiles.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x,StringComparer.OrdinalIgnoreCase).ToList();
		}

		///<summary>The files that differ from the installed release manifest (folderSource's ForkRelease.manifest, which the copier and the service
		///write after they checked every file): a file it lists must have its size and SHA-256. Empty when it has no manifest (a fresh install by
		///the setup, whose files an administrator installed).</summary>
		public static List<string> GetMismatches(string folderSource,List<string> listFiles) {
			string pathManifest=Path.Combine(folderSource,ReleaseManifest.FILE_NAME);
			if(!File.Exists(pathManifest)) {
				return new List<string>();
			}
			ReleaseManifest releaseManifest=ReleaseManifest.Parse(File.ReadAllText(pathManifest));
			Dictionary<string,ReleaseManifestFile> dictionaryListed=new Dictionary<string,ReleaseManifestFile>(StringComparer.OrdinalIgnoreCase);
			foreach(ReleaseManifestFile releaseManifestFile in releaseManifest.ListFiles.Concat(releaseManifest.RuntimePart?.ListFiles??new List<ReleaseManifestFile>())) {
				dictionaryListed[releaseManifestFile.RelativePath]=releaseManifestFile;
			}
			List<string> listMismatches=new List<string>();
			foreach(string fileName in listFiles) {
				if(dictionaryListed.TryGetValue(fileName,out ReleaseManifestFile? releaseManifestFile)
					&& ReleaseManifest.VerifyFile(folderSource,releaseManifestFile,"File").Count>0)
				{
					listMismatches.Add(fileName);
				}
			}
			return listMismatches;
		}

		///<summary>True when Updater\ holds every file with the same bytes as the program folder.</summary>
		public static bool IsCurrent(string folderSource,string folderUpdater,List<string> listFiles) {
			foreach(string fileName in listFiles) {
				string pathSource=Path.Combine(folderSource,fileName);
				string pathUpdater=Path.Combine(folderUpdater,fileName);
				if(!File.Exists(pathUpdater) || !File.Exists(pathSource) || new FileInfo(pathSource).Length!=new FileInfo(pathUpdater).Length
					|| ReleaseManifest.ComputeSha256File(pathSource)!=ReleaseManifest.ComputeSha256File(pathUpdater))
				{
					return false;
				}
			}
			return true;
		}

		///<summary>The install step: run from the program folder, as an administrator. Checks the folder, builds Updater\ from the updater's files
		///and the files its .deps.json names (checked against the installed release manifest), registers and starts the service, makes the log
		///folders, then the trust step when a key is published that it does not trust. Nothing is copied when Updater\ is current. While the old service still holds a file, it waits; when that takes too
		///long, nothing is changed and the old service is started again. actionWait: milliseconds; the tests' clock.</summary>
		public static int Install(string folderSource,string folderProgramFiles,IServiceRegistrar serviceRegistrar,Action<string> actionLog,
			Func<int> funcTrust,Action<int>? actionWait=null)
		{
			actionWait??=System.Threading.Thread.Sleep;
			if(!ProgramFolderRules.IsUnderProgramFiles(folderSource,folderProgramFiles)) {
				actionLog("install: refused not-under-program-files");
				return EXIT_NOT_UNDER_PROGRAM_FILES;
			}
			string folderUpdater=Path.Combine(folderSource,ProgramNames.UpdaterFolderName);
			List<string> listFiles;
			try {
				listFiles=GetUpdaterFiles(folderSource);
				List<string> listMismatches=GetMismatches(folderSource,listFiles);
				if(listMismatches.Count>0) {
					actionLog("install: refused, files differ from the installed release: "+string.Join(", ",listMismatches.Take(5)));
					return EXIT_FILE_MISMATCH;
				}
			}
			catch(Exception ex) when(ex is InvalidDataException || ex is FormatException || ex is IOException) {
				actionLog("install: "+ex.GetType().Name+" reading the updater's files");
				return EXIT_FILE_MISMATCH;
			}
			try {
				bool isRegistered=serviceRegistrar.IsRegistered();
				if(!isRegistered || !IsCurrent(folderSource,folderUpdater,listFiles)) {
					if(!TryStop(serviceRegistrar,actionLog)) {
						StartOldService(isRegistered,"",serviceRegistrar,actionLog);
						return EXIT_SERVICE_FAILED;
					}
					DirectoryInfo directoryInfoUpdater=new DirectoryInfo(folderUpdater);
					if(directoryInfoUpdater.Exists && directoryInfoUpdater.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
						actionLog("install: refused, Updater is a reparse point");
						StartOldService(isRegistered,"",serviceRegistrar,actionLog);
						return EXIT_UPDATER_IS_LINK;
					}
					string? fileMissing=listFiles.FirstOrDefault(x => !File.Exists(Path.Combine(folderSource,x)));
					if(fileMissing!=null) {
						actionLog("install: "+fileMissing+" is missing from the program folder");
						StartOldService(isRegistered,"",serviceRegistrar,actionLog);
						return EXIT_FILE_MISMATCH;
					}
					Directory.CreateDirectory(folderUpdater);
					Action actionBeforeChange=() => {
						if(isRegistered) {
							serviceRegistrar.SetStartManual();//else Windows would start files of two versions, as LocalSystem, after a change that broke off
						}
					};
					if(!TryReplaceFiles(folderSource,folderUpdater,listFiles,actionLog,actionWait,actionBeforeChange,out bool isChanged)) {
						if(!isChanged) {//all files are the old service's still
							StartOldService(isRegistered,serviceRegistrar.GetPathExe(),serviceRegistrar,actionLog);
						}
						return EXIT_COPY_FAILED;
					}
					actionLog("install: Updater holds "+listFiles.Count.ToString(CultureInfo.InvariantCulture)+" files");
				}
				serviceRegistrar.Register(Path.Combine(folderUpdater,ProgramNames.UpdaterExeFileName));
				serviceRegistrar.Start();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				actionLog("install: copying failed ("+ex.GetType().Name+")");
				return EXIT_COPY_FAILED;
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception || ex is System.ServiceProcess.TimeoutException) {
				actionLog("install: the service could not be registered or started ("+ex.GetType().Name+")");
				return EXIT_SERVICE_FAILED;
			}
			return funcTrust();
		}

		///<summary>False when the service doesn't stop, also after it was waited for twice.</summary>
		private static bool TryStop(IServiceRegistrar serviceRegistrar,Action<string> actionLog) {
			for(int i=0;i<2;i++) {
				try {
					serviceRegistrar.Stop();
					return true;
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception || ex is System.ServiceProcess.TimeoutException) {
					actionLog("install: the service does not stop ("+ex.GetType().Name+")");
				}
			}
			return false;
		}

		///<summary>Replaces the files of Updater\: first all new ones are written beside the old, then, when no old one is held any more, each takes its place. False when that is not possible; isChanged: whether
		///a file was replaced by then.</summary>
		private static bool TryReplaceFiles(string folderSource,string folderUpdater,List<string> listFiles,Action<string> actionLog,Action<int> actionWait,Action actionBeforeChange,out bool isChanged) {
			isChanged=false;
			try {
				foreach(string fileName in listFiles) {
					File.Copy(Path.Combine(folderSource,fileName),Path.Combine(folderUpdater,fileName+NEW_SUFFIX),true);
				}
				int msWaited=0;
				while(true) {
					string fileHeld=listFiles.FirstOrDefault(x => IsHeld(Path.Combine(folderUpdater,x)))??"";
					if(fileHeld=="") {
						break;
					}
					if(msWaited>=WAIT_FILES_MS) {
						actionLog("install: "+fileHeld+" in Updater is still in use after "+(msWaited/1000).ToString(CultureInfo.InvariantCulture)+" seconds; the updater stays as it was");
						DeleteNewFiles(folderUpdater,actionLog);
						return false;
					}
					actionWait(WAIT_FILES_STEP_MS);
					msWaited+=WAIT_FILES_STEP_MS;
				}
				if(msWaited>0) {
					actionLog("install: waited "+msWaited.ToString(CultureInfo.InvariantCulture)+" ms for the old updater's files");
				}
				actionBeforeChange();
				foreach(string fileName in listFiles) {
					string pathUpdater=Path.Combine(folderUpdater,fileName);
					for(msWaited=0;;msWaited+=WAIT_FILES_STEP_MS) {
						try {
							File.Move(pathUpdater+NEW_SUFFIX,pathUpdater,overwrite:true);
							isChanged=true;
							break;
						}
						catch(Exception ex) when((ex is IOException || ex is UnauthorizedAccessException) && msWaited<WAIT_FILES_MS) {
							actionWait(WAIT_FILES_STEP_MS);//a scanner that looks at the new file, for example
						}
					}
				}
				foreach(string pathOld in Directory.GetFiles(folderUpdater)) {
					if(listFiles.Contains(Path.GetFileName(pathOld),StringComparer.OrdinalIgnoreCase)) {
						continue;
					}
					try {
						File.Delete(pathOld);
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						actionLog("install: "+Path.GetFileName(pathOld)+" of an older updater is left in Updater ("+ex.GetType().Name+")");//no part of this one, which is whole
					}
				}
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is Win32Exception) {
				actionLog("install: copying failed ("+ex.GetType().Name+")");
				if(isChanged) {
					actionLog("install: Updater holds files of two versions, so the service is not started; run the install step again");
				}
				else {
					DeleteNewFiles(folderUpdater,actionLog);
				}
				return false;
			}
		}

		///<summary>True when a program still has the file open or loaded.</summary>
		private static bool IsHeld(string path) {
			if(!File.Exists(path)) {
				return false;
			}
			try {
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
				return false;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return true;
			}
		}

		private static void DeleteNewFiles(string folderUpdater,Action<string> actionLog) {
			try {
				foreach(string path in Directory.GetFiles(folderUpdater,"*"+NEW_SUFFIX)) {
					File.Delete(path);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				actionLog("install: new files are left in Updater ("+ex.GetType().Name+")");//the next install step takes them away
			}
		}

		///<summary>The service as it was before the install step: its files are unchanged. pathExe: its program file when its start type may have been changed meanwhile, else "".</summary>
		private static void StartOldService(bool isRegistered,string pathExe,IServiceRegistrar serviceRegistrar,Action<string> actionLog) {
			if(!isRegistered) {
				return;
			}
			try {
				if(pathExe!="") {
					serviceRegistrar.Register(pathExe);
				}
				serviceRegistrar.Start();
				actionLog("install: the service as it was before runs again");
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception || ex is System.ServiceProcess.TimeoutException) {
				actionLog("install: the service as it was before could not be started ("+ex.GetType().Name+")");
			}
		}

		///<summary>The uninstall step, run from the program folder: takes away the service and the key it trusts, but only when the service is this folder's. The service of another installation on the same
		///computer, and its key, stay.</summary>
		public static int Uninstall(string folderProgram,IServiceRegistrar serviceRegistrar,ITrustedKeyStore trustedKeyStore,Action<string> actionLog) {
			try {
				string pathExe=serviceRegistrar.GetPathExe();
				string pathOwn=Path.Combine(folderProgram.TrimEnd('\\'),ProgramNames.UpdaterFolderName,ProgramNames.UpdaterExeFileName);
				if(pathExe!="" && !pathExe.Equals(pathOwn,StringComparison.OrdinalIgnoreCase)) {
					actionLog("uninstall: the service belongs to another folder, so it and the key it trusts stay");
					return EXIT_OK;
				}
				serviceRegistrar.Delete();
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is Win32Exception || ex is System.ServiceProcess.TimeoutException) {
				actionLog("uninstall: "+ex.GetType().Name);
			}
			trustedKeyStore.Clear();
			return EXIT_OK;
		}

		///<summary>The log folders: the shared Logger folder opens to the Users group (UPDATE-CHECK section 7, on computers installed before), and
		///Logger\Updater is the service's own (SYSTEM and Administrators write, Users read).</summary>
		public static void MakeLogFolders(Action<string> actionLog) {
			string folderLogger=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),ProgramNames.ProgramDataFolderName,"Logger");
			try {
				Directory.CreateDirectory(folderLogger);
				DirectoryInfo directoryInfo=new DirectoryInfo(folderLogger);
				if(!directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
					System.Security.AccessControl.DirectorySecurity directorySecurity=directoryInfo.GetAccessControl();
					directorySecurity.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
						new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid,null),
						System.Security.AccessControl.FileSystemRights.Modify,
						System.Security.AccessControl.InheritanceFlags.ContainerInherit|System.Security.AccessControl.InheritanceFlags.ObjectInherit,
						System.Security.AccessControl.PropagationFlags.None,System.Security.AccessControl.AccessControlType.Allow));
					directoryInfo.SetAccessControl(directorySecurity);
				}
				UpdaterLog.EnsureFolder(UpdaterLog.GetDefaultFolder());
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
				actionLog("install: the log folders could not be set up ("+ex.GetType().Name+")");
			}
		}

		///<summary>The trust step (design section 6.2): reads the published key itself, checks it, and on the administrator's Yes trusts it. With
		///isQuiet, no question: a key not yet trusted stays untrusted (the program asks at the next update).</summary>
		public static int Trust(IUpdaterDatabase? updaterDatabase,ITrustedKeyStore trustedKeyStore,Func<string,bool> funcAsk,Action<string> actionLog,
			Action<string> actionTell)
		{
			if(updaterDatabase==null) {
				actionLog("trust: no database");
				actionTell("The updater got no answer from the OpenPMS API or the database, so no release key was trusted.");
				return EXIT_NO_DATABASE;
			}
			ReleaseKeyRow? releaseKeyRow;
			try {
				releaseKeyRow=ReleaseKeyRow.TryParse(ReleaseSigning.DecodeRow(updaterDatabase.GetPartBase64(ForkReleasePartTypeNumber.ReleaseKey)));
			}
			catch(Exception ex) when(ex is MySqlConnector.MySqlException || ex is InvalidOperationException) {
				actionLog("trust: the database could not be read ("+ex.GetType().Name+")");
				actionTell("The updater got no answer from the OpenPMS API or the database, so no release key was trusted.");
				return EXIT_NO_DATABASE;
			}
			if(releaseKeyRow==null) {
				actionLog("trust: no release key published");
				return EXIT_NO_KEY;
			}
			byte[]? arrayTrusted=trustedKeyStore.GetTrustedKey();
			if(arrayTrusted!=null && ReleaseSigning.ComputeFingerprint(arrayTrusted)==releaseKeyRow.Fingerprint) {
				return EXIT_OK;
			}
			if(!funcAsk(GetTrustQuestion(releaseKeyRow))) {
				actionLog("trust: declined key "+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint));
				return EXIT_NOT_TRUSTED;
			}
			trustedKeyStore.SetTrustedKey(releaseKeyRow.PublicKey);
			actionLog("trust: trusted key "+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint));
			return EXIT_OK;
		}

		public static string GetTrustQuestion(ReleaseKeyRow releaseKeyRow) {
			return "Trust the office's release key? Fingerprint "+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+", created on "
				+releaseKeyRow.Computer+" on "+releaseKeyRow.CreatedUtc.ToLocalTime().ToString("d",CultureInfo.CurrentCulture)+". Compare it with the "
				+"fingerprint Update Setup shows on the update server.\r\n\r\nYes: this computer installs releases signed with this key without asking "
				+"for an administrator.";
		}
	}
}
