// Shared helpers of the updater tests: temporary folders, a synthetic program folder, a test release signed with a test key, the database in
// memory and recorders for the updater's seams. Synthetic files and names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	internal static class TestPaths {
		///<summary>The repository root: the first folder above the test assembly that holds LICENSE and NOTICE.</summary>
		public static string RepoRoot {
			get {
				DirectoryInfo? directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				while(directoryInfo!=null) {
					if(File.Exists(Path.Combine(directoryInfo.FullName,"LICENSE")) && File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
						return directoryInfo.FullName;
					}
					directoryInfo=directoryInfo.Parent;
				}
				throw new InvalidOperationException("LICENSE and NOTICE not found above "+AppDomain.CurrentDomain.BaseDirectory);
			}
		}

		public static string ReadSource(params string[] arrayParts) {
			return File.ReadAllText(Path.Combine(RepoRoot,Path.Combine(arrayParts)));
		}

		///<summary>A new empty folder under the temp folder.</summary>
		public static string NewTempFolder(string name) {
			string folder=Path.Combine(Path.GetTempPath(),"UpdaterServiceTests",name+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
			Directory.CreateDirectory(folder);
			return folder;
		}

		public static void DeleteFolder(string folder) {
			try {
				if(Directory.Exists(folder)) {
					Directory.Delete(folder,true);
				}
			}
			catch(IOException) {
				//Left in the temp folder.
			}
			catch(UnauthorizedAccessException) {
				//Left in the temp folder.
			}
		}
	}

	///<summary>The database in memory: the release rows by part type and the preferences.</summary>
	internal class MemoryUpdaterDatabase:IUpdaterDatabase {
		public readonly Dictionary<ForkReleasePartTypeNumber,string> DictParts=new Dictionary<ForkReleasePartTypeNumber,string>();
		public readonly Dictionary<ForkReleasePartTypeNumber,List<string>> DictSegments=new Dictionary<ForkReleasePartTypeNumber,List<string>>();
		public readonly Dictionary<string,string> DictPrefs=new Dictionary<string,string>();
		///<summary>Run on every read of the program manifest after the first (a publish that changes the row during the download).</summary>
		public Action? ActionAfterFirstManifestRead;
		private int _countManifestReads;

		public string? GetPartBase64(ForkReleasePartTypeNumber partType) {
			if(partType==ForkReleasePartTypeNumber.ProgramManifest) {
				_countManifestReads++;
				if(_countManifestReads>1) {
					ActionAfterFirstManifestRead?.Invoke();
				}
			}
			return DictParts.TryGetValue(partType,out string? value) ? value : null;
		}

		public List<string> GetSegmentsBase64(ForkReleasePartTypeNumber partType) {
			return DictSegments.TryGetValue(partType,out List<string>? list) ? list.ToList() : new List<string>();
		}

		public bool IsStillPublished(string manifestBase64) {
			return GetPartBase64(ForkReleasePartTypeNumber.ProgramManifest)==manifestBase64;
		}

		public string GetPref(string prefName) {
			return DictPrefs.TryGetValue(prefName,out string? value) ? value : "";
		}
	}

	///<summary>A synthetic program folder and a release of a newer build, published into a MemoryUpdaterDatabase and signed with a test key.
	///</summary>
	internal sealed class TestRelease:IDisposable {
		public readonly string FolderRoot;
		public readonly string FolderProgram;
		public readonly string FolderBuild;
		public readonly string FolderTemp;
		public readonly MemoryUpdaterDatabase Database=new MemoryUpdaterDatabase();
		public readonly ECDsa Key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
		public readonly MemoryTrustedKeyStore TrustedKeyStore=new MemoryTrustedKeyStore();
		public ReleaseIdentity Installed=new ReleaseIdentity();
		public ReleaseManifest Manifest=new ReleaseManifest();
		public byte[] ManifestBytes=new byte[0];
		public byte[] Archive=new byte[0];

		public TestRelease(string name,string versionInstalled="0.3.1",string versionPublished="0.4",IEnumerable<string>? listExtraFiles=null) {
			FolderRoot=TestPaths.NewTempFolder(name);
			FolderProgram=Path.Combine(FolderRoot,"Program Files","Open PMS - Dental");
			FolderBuild=Path.Combine(FolderRoot,"build");
			FolderTemp=Path.Combine(FolderRoot,"temp");
			Directory.CreateDirectory(FolderTemp);
			WriteProgram(FolderProgram,"installed");
			WriteProgram(FolderBuild,"new");
			foreach(string relative in listExtraFiles??Enumerable.Empty<string>()) {
				string path=Path.Combine(FolderBuild,relative);
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllText(path,"synthetic "+relative);
			}
			Installed=new ReleaseIdentity { ReleaseVersion=versionInstalled,BuildId=ForkReleases.ComputeBuildId(FolderProgram),
				BuildUtc=new DateTime(2026,12,7,15,36,0,DateTimeKind.Utc),Runtime=ReleaseRuntime.GetRunning() };
			ReleaseIdentity releaseIdentityNew=new ReleaseIdentity { ReleaseVersion=versionPublished,BuildId=ForkReleases.ComputeBuildId(FolderBuild),
				BuildUtc=new DateTime(2026,12,12,14,2,0,DateTimeKind.Utc),Runtime=ReleaseRuntime.GetRunning() };
			Publish(releaseIdentityNew);
			TrustedKeyStore.SetTrustedKey(Key.ExportSubjectPublicKeyInfo());
		}

		public static void WriteProgram(string folder,string salt) {
			Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.exe"),"synthetic apphost "+salt);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.dll"),"synthetic program "+salt);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalBusiness.dll"),"synthetic business layer "+salt);
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.exe"),"synthetic copier "+salt);
		}

		///<summary>Builds the release of the build folder and writes its rows, the manifest signed with the test key.</summary>
		public void Publish(ReleaseIdentity releaseIdentity) {
			Manifest=ForkReleases.BuildRelease(FolderBuild,releaseIdentity,"SERVER1",new DateTime(2026,12,12,14,20,0,DateTimeKind.Utc),out Archive);
			ManifestBytes=Encoding.UTF8.GetBytes(Manifest.Serialize());
			Database.DictParts[ForkReleasePartTypeNumber.ProgramManifest]=Convert.ToBase64String(ManifestBytes);
			Database.DictSegments[ForkReleasePartTypeNumber.ProgramSegment]=new List<string> { Convert.ToBase64String(Archive) };
			Sign(Key);
		}

		///<summary>Writes the signature row of the manifest's bytes with the key.</summary>
		public void Sign(ECDsa ecdsa) {
			byte[] arraySignature=ReleaseSigning.SignManifest(ecdsa,ManifestBytes);
			string row=ReleaseSignatureRow.Create(ManifestBytes,arraySignature,ecdsa.ExportSubjectPublicKeyInfo()).Serialize();
			Database.DictParts[ForkReleasePartTypeNumber.ProgramManifestSignature]=ReleaseSigning.EncodeRow(row);
		}

		public RecordingInspector Inspector=new RecordingInspector();
		public RecordingLauncher Launcher=new RecordingLauncher();
		public List<string> ListLog=new List<string>();

		public UpdateRunner NewRunner(IReleaseTrust? releaseTrust=null,bool hasDatabase=true) {
			return new UpdateRunner(FolderProgram,FolderTemp,() => hasDatabase ? Database : null,releaseTrust??new OfficeKeyTrust(TrustedKeyStore),Inspector,
				Launcher,x => x=="THIS-PC",ListLog.Add,folder => Installed);
		}

		public void Dispose() {
			Key.Dispose();
			TestPaths.DeleteFolder(FolderRoot);
		}
	}

	internal class RecordingInspector:IProcessInspector {
		public bool IsOtherService;
		public bool IsOtherSession;
		public readonly List<string> ListCalls=new List<string>();

		public bool IsOtherServiceRunningFrom(string folderProgram) {
			return IsOtherService;
		}

		public bool HasProcessInOtherSession(string folderProgram,int sessionId) {
			return IsOtherSession;
		}

		public void WaitForExitOrEnd(int processId,TimeSpan timeSpan) {
			ListCalls.Add("wait "+processId);
		}

		public void EndProcessesInSession(string folderProgram,int sessionId) {
			ListCalls.Add("end session "+sessionId);
		}
	}

	internal class RecordingLauncher:IUserProcessLauncher {
		public readonly List<string> ListLaunched=new List<string>();

		public void Launch(UpdateCaller updateCaller,string pathExe) {
			ListLaunched.Add(updateCaller.SessionId+" "+pathExe);
		}
	}
}
