// Installing a checked release into the program folder: the copy of UpdateFileCopier, moved out of its window (UPDATE-SVC,
// docs/specs/update-service.md section 6.3) so the copier and the updater service install with the same code. Verify the release folder, back
// up the program folder's files, copy the release to a local folder, verify that copy, copy it over the program folder with the release
// manifest last, check the runtime files, and put the backup back when a copy fails. Depends on nothing but .NET and ReleaseManifest, and is
// linked into UpdateFileCopier and OpenPmsDentalUpdater.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>How a release install ended.</summary>
	public enum ReleaseInstallOutcome {
		///<summary>Every file is in place and the release manifest written.</summary>
		Installed,
		///<summary>The release folder is not exactly the release its manifest describes. Nothing was copied; not retried.</summary>
		VerifyFailed,
		///<summary>A program file to replace is in use (the copier only). Nothing was copied; the copier offers Retry.</summary>
		FilesInUse,
		///<summary>A copy failed; the backup was put back where the copy into the program folder had started.</summary>
		CopyFailed,
		///<summary>The files were copied, but a runtime file of the program folder is not the release's runtime (S3b-7). The release manifest is
		///not written; the setup carries the full runtime.</summary>
		RuntimeMismatch,
	}

	public class ReleaseInstallResult {
		public ReleaseInstallOutcome Outcome;
		///<summary>Why, for the person or the log; "" when installed.</summary>
		public string Error="";
		///<summary>The release manifest of the installed release; null until it was read.</summary>
		public ReleaseManifest? Manifest;
	}

	///<summary>Installs a release folder (a pull's download: the files, ForkRelease.manifest, and ForkRuntime.manifest when the runtime part came
	///along) into the program folder. The behaviour of UpdateFileCopier before UPDATE-SVC, unchanged; the updater service also sets
	///DoReplaceFilesInUse.</summary>
	public class ReleaseInstaller {
		///<summary>Sub folders of the program folder whose files are installed too (not recursive): ForkReleases.ListSpecialDirs.</summary>
		public static readonly IReadOnlyList<string> ListSpecialDirs=new[] { "OpenDentalReplicationService","Helper32" };
		///<summary>The ending a file in use gets when DoReplaceFilesInUse renames it; DeleteRenamedLeftovers removes such files.</summary>
		public const string RENAMED_SUFFIX=".opms-old";
		private readonly string _folderSource;
		private readonly string _folderDest;
		private readonly string _folderTemp;
		private readonly Action<string> _actionProgress;
		///<summary>The updater service: a program file in use is renamed (RENAMED_SUFFIX) and replaced instead of refusing the install. The copier
		///leaves this false and refuses, as before.</summary>
		public bool DoReplaceFilesInUse;
		///<summary>The updater service (UPDATE-API, docs/specs/update-through-api.md, section 4): the file that says, while the program folder is being changed, where the files from before are kept.
		///A computer that went off in the middle is put right from them when the service starts (PutBackInterrupted). "": none is written.</summary>
		public string PathMarker="";
		///<summary>UPDATE-API, section 5: asked with the manifest's bytes of the local copy, right before that copy goes into the program folder; a text that is not "" ends the installation. The copier's
		///check of the signature (SignedReleasesOnly.CheckInCopier). Null: none.</summary>
		public Func<byte[],string>? FuncCheckManifest;

		///<param name="folderTemp">A folder of the installer's own; its sub folders "local" (the backup) and "source" (the local copy) are made
		///again for each run.</param>
		public ReleaseInstaller(string folderSource,string folderDest,string folderTemp,Action<string>? actionProgress=null) {
			_folderSource=folderSource;
			_folderDest=folderDest;
			_folderTemp=folderTemp;
			_actionProgress=actionProgress??(x => { });
		}

		private string TempPathDest {
			get { return Path.Combine(_folderTemp,"local"); }
		}

		private string TempPathSource {
			get { return Path.Combine(_folderTemp,"source"); }
		}

		public ReleaseInstallResult Install() {
			ReleaseInstallResult releaseInstallResult=new ReleaseInstallResult();
			//Only a fork release whose manifest names our product and whose every file matches its SHA-256 is ever copied.
			if(!VerifyRelease(_folderSource,releaseInstallResult)) {
				releaseInstallResult.Outcome=ReleaseInstallOutcome.VerifyFailed;
				return releaseInstallResult;
			}
			List<FileEntry> listSourceFiles=GetFilesFromDir(_folderSource);
			List<FileEntry> listDestFiles=GetFilesFromDir(_folderDest);
			if(!CreateTempDirectories()) {
				releaseInstallResult.Outcome=ReleaseInstallOutcome.CopyFailed;
				releaseInstallResult.Error="The temporary folders could not be made.";
				return releaseInstallResult;
			}
			if(!DoReplaceFilesInUse && HasFilesInUse(listSourceFiles,listDestFiles,out string errorInUse)) {
				releaseInstallResult.Outcome=ReleaseInstallOutcome.FilesInUse;
				releaseInstallResult.Error=errorInUse;
				return releaseInstallResult;
			}
			if(!CopyFilesToDir(listDestFiles,TempPathDest,"Backing up: ") || !CopyFilesToDir(listSourceFiles,TempPathSource,"Backing up: ")) {
				releaseInstallResult.Outcome=ReleaseInstallOutcome.CopyFailed;
				return releaseInstallResult;
			}
			//Check the local copy again: it is what gets moved into the installation folder.
			if(!VerifyRelease(TempPathSource,releaseInstallResult)) {
				releaseInstallResult.Outcome=ReleaseInstallOutcome.VerifyFailed;
				return releaseInstallResult;
			}
			if(FuncCheckManifest!=null) {
				string refusal=FuncCheckManifest(File.ReadAllBytes(Path.Combine(TempPathSource,ReleaseManifest.FILE_NAME)));
				if(refusal!="") {
					releaseInstallResult.Outcome=ReleaseInstallOutcome.VerifyFailed;
					releaseInstallResult.Error=refusal;
					return releaseInstallResult;
				}
			}
			if(PathMarker!="") {
				try {
					InterruptedInstall.Write(PathMarker,_folderDest,TempPathDest,listDestFiles.Select(x => Path.Combine(x.SubDir,x.FileInfo.Name)),
						listSourceFiles.Select(x => Path.Combine(x.SubDir,x.FileInfo.Name)));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					releaseInstallResult.Outcome=ReleaseInstallOutcome.CopyFailed;
					releaseInstallResult.Error="Nothing was copied, as the way back could not be written down: "+ex.Message;
					return releaseInstallResult;
				}
			}
			ReleaseInstallOutcome? outcomeMove=MoveFilesToDestDir(listSourceFiles,releaseInstallResult);
			if(outcomeMove==null) {
				bool isPutBack=RevertDestFiles(listDestFiles);//Back to the way the folder was before the copy.
				releaseInstallResult.Outcome=ReleaseInstallOutcome.CopyFailed;
				if(isPutBack) {
					InterruptedInstall.Delete(PathMarker);//else the next start, or the next update, tries again
				}
				return releaseInstallResult;
			}
			InterruptedInstall.Delete(PathMarker);//before the kept files go
			releaseInstallResult.Outcome=outcomeMove.Value;
			CleanUp();
			return releaseInstallResult;
		}

		///<summary>Checks the folder against its release manifest. False with the error when the manifest is missing, unreadable or for another
		///product, or any file is missing, extra, or has the wrong size or SHA-256.</summary>
		private bool VerifyRelease(string folder,ReleaseInstallResult releaseInstallResult) {
			_actionProgress("Verifying the release...");
			string pathManifest=Path.Combine(folder,ReleaseManifest.FILE_NAME);
			try {
				if(!File.Exists(pathManifest)) {
					releaseInstallResult.Error="The update folder has no release manifest ("+ReleaseManifest.FILE_NAME+"). Nothing was copied.";
					return false;
				}
				ReleaseManifest releaseManifest=ReleaseManifest.Parse(File.ReadAllText(pathManifest));
				//The runtime part comes along only when the pull found a new runtime key (S3b-7). Then the folder holds its manifest, which must name the
				//runtime part the release needs, and every runtime file must belong to that one key: never a mix of two runtime versions.
				string pathRuntimeManifest=Path.Combine(folder,ReleaseRuntimePart.MANIFEST_FILE_NAME);
				bool hasRuntimePart=File.Exists(pathRuntimeManifest);
				if(hasRuntimePart) {
					ReleaseRuntimePart releaseRuntimePart=ReleaseRuntimePart.ParseManifest(File.ReadAllText(pathRuntimeManifest));
					if(releaseManifest.RuntimePart==null || !releaseRuntimePart.IsSameAs(releaseManifest.RuntimePart)
						|| releaseRuntimePart.ArchiveSha256!=releaseManifest.RuntimePart.ArchiveSha256)
					{
						releaseInstallResult.Error="The runtime part in the update folder is not the one the release needs. Nothing was copied.";
						return false;
					}
				}
				List<string> listProblems=releaseManifest.VerifyFolder(folder,hasRuntimePart);
				if(listProblems.Count>0) {
					releaseInstallResult.Error="The update files do not match their release manifest. Nothing was copied.\r\n"+string.Join("\r\n",listProblems.Take(10));
					return false;
				}
				releaseInstallResult.Manifest=releaseManifest;
			}
			catch(Exception ex) when(ex is FormatException || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) {
				releaseInstallResult.Error="The release manifest could not be checked: "+ex.Message+" Nothing was copied.";
				return false;
			}
			return true;
		}

		private bool CreateTempDirectories() {
			try {
				foreach(string folder in new[] { TempPathDest,TempPathSource }) {
					if(Directory.Exists(folder)) {
						Directory.Delete(folder,true);
					}
					Directory.CreateDirectory(folder);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return false;
			}
			return true;
		}

		private void CleanUp() {
			_actionProgress("Cleaning up...");
			try {
				foreach(string folder in new[] { TempPathDest,TempPathSource }) {
					if(Directory.Exists(folder)) {
						Directory.Delete(folder,true);
					}
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//The temporary folders stay; the next run makes them again.
			}
		}

		///<summary>The files of the folder and of its special sub folders (not recursive).</summary>
		private static List<FileEntry> GetFilesFromDir(string directory) {
			List<FileEntry> listFileEntries=new DirectoryInfo(directory).GetFiles().Select(x => new FileEntry(x,"")).ToList();
			foreach(string specialDir in ListSpecialDirs) {
				DirectoryInfo directoryInfoSpecial=new DirectoryInfo(Path.Combine(directory,specialDir));
				if(directoryInfoSpecial.Exists) {
					listFileEntries.AddRange(directoryInfoSpecial.GetFiles().Select(x => new FileEntry(x,specialDir)));
				}
			}
			return listFileEntries;
		}

		///<summary>True when a program file the release replaces is in use (opening it for writing fails), with the error naming it.</summary>
		private static bool HasFilesInUse(List<FileEntry> listSourceFiles,List<FileEntry> listDestFiles,out string error) {
			error="";
			HashSet<string> hashSetNames=new HashSet<string>(listSourceFiles.Select(x => x.FileInfo.Name),StringComparer.OrdinalIgnoreCase);
			foreach(FileEntry fileEntryDest in listDestFiles.Where(x => hashSetNames.Contains(x.FileInfo.Name))) {
				try {
					using(FileStream fileStream=fileEntryDest.FileInfo.Open(FileMode.Open,FileAccess.ReadWrite)) {
						//Opened for writing: not in use. This does not rule out a race; nothing can.
					}
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException
					|| ex is ArgumentException)
				{
					error=ex.GetType().Name+" when accessing "+fileEntryDest.FileInfo.Name+": "+ex.Message;
					return true;
				}
			}
			return false;
		}

		private bool CopyFilesToDir(List<FileEntry> listFiles,string folderTo,string progressPrefix) {
			foreach(FileEntry fileEntry in listFiles) {
				_actionProgress(progressPrefix+fileEntry.FileInfo.Name);
				string folderDest=Path.Combine(folderTo,fileEntry.SubDir);
				try {
					Directory.CreateDirectory(folderDest);
					File.Copy(fileEntry.FileInfo.FullName,Path.Combine(folderDest,fileEntry.FileInfo.Name),true);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					return false;
				}
			}
			return true;
		}

		///<summary>Copies the local copy over the program folder, the release manifest last. Null when a copy failed (the caller reverts);
		///RuntimeMismatch when the runtime files are not the release's afterwards; Installed otherwise.</summary>
		private ReleaseInstallOutcome? MoveFilesToDestDir(List<FileEntry> listSourceFiles,ReleaseInstallResult releaseInstallResult) {
			string sourceManifest="";
			foreach(FileEntry fileEntry in listSourceFiles) {
				if(fileEntry.SubDir=="" && fileEntry.FileInfo.Name==ReleaseManifest.FILE_NAME) {
					sourceManifest=Path.Combine(TempPathSource,fileEntry.FileInfo.Name);
					continue;
				}
				if(fileEntry.SubDir=="" && fileEntry.FileInfo.Name==ReleaseRuntimePart.MANIFEST_FILE_NAME) {
					continue;//The runtime part's manifest stays in the update folder; the release manifest lists its files (RuntimeFile lines).
				}
				_actionProgress("Verifying: "+fileEntry.FileInfo.Name);
				string folderDest=Path.Combine(_folderDest,fileEntry.SubDir);
				string pathSource=Path.Combine(TempPathSource,fileEntry.SubDir,fileEntry.FileInfo.Name);
				string pathDest=Path.Combine(folderDest,fileEntry.FileInfo.Name);
				try {
					Directory.CreateDirectory(folderDest);
					CopyOver(pathSource,pathDest);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					releaseInstallResult.Error="Copying "+fileEntry.FileInfo.Name+" failed: "+ex.Message;
					return null;
				}
			}
			//Every runtime file of the installation folder must be the one the release's runtime part lists, whether this run copied the runtime part or
			//the folder kept its own (the same key). Otherwise no release manifest is written (S3b-7). Nothing is reverted; the setup carries the runtime.
			ReleaseManifest? releaseManifest=releaseInstallResult.Manifest;
			if(releaseManifest?.RuntimePart!=null) {
				_actionProgress("Checking the runtime files...");
				List<string> listRuntimeProblems=releaseManifest.RuntimePart.VerifyFiles(_folderDest);
				if(listRuntimeProblems.Count>0) {
					//The previous release's manifest goes too: it would still name the old runtime key, so the next pull would trust it instead of
					//keying on the real runtime files (ForkReleases.GetInstalledRuntimeKey) and would never download the runtime part that repairs them.
					try {
						File.Delete(Path.Combine(_folderDest,ReleaseManifest.FILE_NAME));
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						//Left as it is: the post-copy check fails again on the next run, and the message says to run the setup.
					}
					releaseInstallResult.Error="The runtime files in "+_folderDest+" do not all match the runtime of the release (.NET "
						+releaseManifest.RuntimePart.Version+"), so the release was not recorded as installed.\r\n"+string.Join("\r\n",listRuntimeProblems.Take(10));
					return ReleaseInstallOutcome.RuntimeMismatch;
				}
			}
			//The release manifest last, so the installation folder only claims a release once all of its files are in place.
			if(sourceManifest!="") {
				try {
					File.Copy(sourceManifest,Path.Combine(_folderDest,ReleaseManifest.FILE_NAME),true);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					releaseInstallResult.Error="Writing the release manifest failed: "+ex.Message;
					return null;
				}
			}
			return ReleaseInstallOutcome.Installed;
		}

		///<summary>As CopyOver with DoReplaceFilesInUse.</summary>
		internal static void CopyOverInUse(string pathSource,string pathDest) {
			try {
				File.Copy(pathSource,pathDest,true);
			}
			catch(IOException) when(File.Exists(pathDest)) {
				File.Move(pathDest,pathDest+"."+Guid.NewGuid().ToString("N")+RENAMED_SUFFIX);
				File.Copy(pathSource,pathDest,false);
			}
		}

		///<summary>Copies over the file; with DoReplaceFilesInUse, a file that cannot be overwritten because it is in use is renamed first (Windows
		///lets a running program's file be renamed) and the copy goes in its place. DeleteRenamedLeftovers removes the renamed file later.</summary>
		private void CopyOver(string pathSource,string pathDest) {
			try {
				File.Copy(pathSource,pathDest,true);
			}
			catch(IOException) when(DoReplaceFilesInUse && File.Exists(pathDest)) {
				string pathRenamed=pathDest+"."+Guid.NewGuid().ToString("N")+RENAMED_SUFFIX;
				File.Move(pathDest,pathRenamed);
				File.Copy(pathSource,pathDest,false);
			}
		}

		///<summary>False when a file could not be put back.</summary>
		private bool RevertDestFiles(List<FileEntry> listDestFiles) {
			bool isPutBack=true;
			foreach(FileEntry fileEntry in listDestFiles) {
				_actionProgress("Reverting: "+fileEntry.FileInfo.Name);
				string folderDest=Path.Combine(_folderDest,fileEntry.SubDir);
				try {
					Directory.CreateDirectory(folderDest);
					CopyOver(Path.Combine(TempPathDest,fileEntry.SubDir,fileEntry.FileInfo.Name),Path.Combine(folderDest,fileEntry.FileInfo.Name));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					//A file that cannot be put back stays as the copy left it; the next update or the setup repairs it.
					isPutBack=false;
				}
			}
			return isPutBack;
		}

		///<summary>Deletes the files DoReplaceFilesInUse renamed in the folder and its special sub folders, once nothing holds them. Returns how
		///many were deleted; one still in use stays for the next time.</summary>
		public static int DeleteRenamedLeftovers(string folder) {
			int countDeleted=0;
			List<string> listFolders=new List<string> { folder };
			listFolders.AddRange(ListSpecialDirs.Select(x => Path.Combine(folder,x)));
			foreach(string folderOne in listFolders.Where(x => Directory.Exists(x))) {
				foreach(string path in Directory.GetFiles(folderOne,"*"+RENAMED_SUFFIX)) {
					try {
						File.Delete(path);
						countDeleted++;
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						//Still in use: the next start deletes it.
					}
				}
			}
			return countDeleted;
		}

		private class FileEntry {
			public FileInfo FileInfo;
			///<summary>The special sub folder ("" for the folder itself).</summary>
			public string SubDir;

			public FileEntry(FileInfo fileInfo,string subDir) {
				FileInfo=fileInfo;
				SubDir=subDir;
			}
		}
	}

	public enum InterruptedInstallState {
		///<summary>There was nothing to put back.</summary>
		None,
		///<summary>The program folder is as it was before the update that was cut off.</summary>
		PutBack,
		///<summary>It could not be put back. The marker and the kept files stay, for the next try.</summary>
		Failed,
	}

	///<summary>An installation that was cut off while it changed the program folder: the computer went off, or the service was ended (UPDATE-API, docs/specs/update-through-api.md, section 4). The
	///marker is written and on the disk before the first file is changed, and deleted once the folder is whole again, new or old. Putting back can be cut off too, and begins again.</summary>
	public static class InterruptedInstall {
		private const string HEAD="Open PMS - Dental: an update is changing the program folder 1";
		private const string END="End";

		///<summary>Throws when it cannot be written: then nothing may be changed. listOld: the folder's files, all of which are in folderKept; listNew: those of the release.</summary>
		public static void Write(string pathMarker,string folderDest,string folderKept,IEnumerable<string> listOld,IEnumerable<string> listNew) {
			List<string> listLines=new List<string> { HEAD,"Folder\t"+Path.GetFullPath(folderDest),"Kept\t"+Path.GetFullPath(folderKept) };
			HashSet<string> hashSetOld=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(string relative in listOld) {
				string pathKept=Path.Combine(folderKept,relative);
				using(FileStream fileStream=new FileStream(pathKept,FileMode.Open,FileAccess.ReadWrite)) {
					fileStream.Flush(true);//the copy was made a moment ago and may stand in the computer's memory only
				}
				listLines.Add("Old\t"+relative+"\t"+ComputeSha256(pathKept));
				hashSetOld.Add(relative);
			}
			listLines.AddRange(listNew.Where(x => !hashSetOld.Contains(x)).Select(x => "New\t"+x));
			listLines.Add(END);
			string pathWriting=pathMarker+".writing";
			using(FileStream fileStream=new FileStream(pathWriting,FileMode.Create,FileAccess.Write)) {
				byte[] arrayBytes=new System.Text.UTF8Encoding(false).GetBytes(string.Join("\r\n",listLines));
				fileStream.Write(arrayBytes,0,arrayBytes.Length);
				fileStream.Flush(true);
			}
			File.Move(pathWriting,pathMarker,true);
		}

		public static void Delete(string pathMarker) {
			if(pathMarker=="") {
				return;
			}
			try {
				File.Delete(pathMarker);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//PutBack would put the old files back. The kept ones are deleted next, so it finds none and changes nothing.
			}
		}

		///<summary>Puts the program folder back when a marker is there. folderKeptAllowed: the only folder that the marker may name, and only the caller knows whether nobody else can write there.
		///Every kept file is checked before the first is copied: with one missing or changed nothing is touched.</summary>
		public static InterruptedInstallState PutBack(string pathMarker,string folderDest,string folderKeptAllowed,Action<string> actionLog) {
			if(!File.Exists(pathMarker)) {
				return InterruptedInstallState.None;
			}
			try {
				string[] arrayLines=File.ReadAllLines(pathMarker);
				List<string[]> listRows=arrayLines.Select(x => x.Split('\t')).ToList();
				if(arrayLines.Length<4 || arrayLines[0]!=HEAD || arrayLines[arrayLines.Length-1]!=END || listRows[1].Length!=2 || !IsSame(listRows[1][1],folderDest)
					|| listRows[2].Length!=2 || !IsSame(listRows[2][1],folderKeptAllowed))
				{
					actionLog("put back: refused, the marker is not one of an update of this folder");
					return InterruptedInstallState.Failed;
				}
				List<string[]> listOld=listRows.FindAll(x => x[0]=="Old");
				List<string[]> listNew=listRows.FindAll(x => x[0]=="New");
				if(listOld.Count==0 || listOld.Exists(x => x.Length!=3) || listNew.Exists(x => x.Length!=2) || listOld.Concat(listNew).Any(x => !ReleaseManifest.IsSafeRelativePath(x[1].Replace('\\','/'))
					|| ProgramFolderRules.IsUnderUpdaterFolder(x[1])))
				{
					actionLog("put back: refused, the marker names a file that no update changes");
					return InterruptedInstallState.Failed;
				}
				string[]? rowBad=listOld.Find(x => !File.Exists(Path.Combine(folderKeptAllowed,x[1])) || ComputeSha256(Path.Combine(folderKeptAllowed,x[1]))!=x[2]);
				if(rowBad!=null) {
					actionLog("put back: refused, the kept file "+rowBad[1]+" is missing or changed. The setup puts the program right.");
					return InterruptedInstallState.Failed;
				}
				int count=0;
				//The release manifest last, as when installing: the folder names a release only when it is whole.
				foreach(string[] row in listOld.OrderBy(x => x[1]==ReleaseManifest.FILE_NAME)) {
					string pathDest=Path.Combine(folderDest,row[1]);
					if(File.Exists(pathDest) && ComputeSha256(pathDest)==row[2]) {
						continue;
					}
					Directory.CreateDirectory(Path.GetDirectoryName(pathDest)!);
					ReleaseInstaller.CopyOverInUse(Path.Combine(folderKeptAllowed,row[1]),pathDest);
					count++;
				}
				foreach(string[] row in listNew) {
					File.Delete(Path.Combine(folderDest,row[1]));
				}
				File.Delete(pathMarker);
				actionLog("put back: an update was cut off; "+count+" files of the release before are back");
				return InterruptedInstallState.PutBack;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) {
				actionLog("put back: "+ex.GetType().Name+"; tried again at the next start");
				return InterruptedInstallState.Failed;
			}
		}

		private static bool IsSame(string path1,string path2) {
			return string.Equals(Path.GetFullPath(path1).TrimEnd('\\'),Path.GetFullPath(path2).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
		}

		private static string ComputeSha256(string path) {
			using(System.Security.Cryptography.SHA256 sha256=System.Security.Cryptography.SHA256.Create())
			using(FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
				return Convert.ToHexString(sha256.ComputeHash(fileStream));
			}
		}
	}

	///<summary>Where the updater and the signer may run and what a release may name (UPDATE-SVC, docs/specs/update-service.md sections 5.3 and
	///6.1).</summary>
	public static class ProgramFolderRules {
		///<summary>The updater's own folder under the program folder (ProgramNames.UpdaterFolderName), which a release never writes.</summary>
		public const string UPDATER_FOLDER_NAME="Updater";

		///<summary>True when the folder is under folderProgramFiles and no folder on the way down is a reparse point, so only administrators wrote
		///it.</summary>
		public static bool IsUnderProgramFiles(string folder,string folderProgramFiles) {
			if(string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(folderProgramFiles)) {
				return false;
			}
			string folderFull=Path.GetFullPath(folder).TrimEnd('\\');
			string rootFull=Path.GetFullPath(folderProgramFiles).TrimEnd('\\');
			if(!folderFull.StartsWith(rootFull+"\\",StringComparison.OrdinalIgnoreCase)) {
				return false;
			}
			string current=rootFull;
			foreach(string part in folderFull.Substring(rootFull.Length+1).Split('\\')) {
				current=Path.Combine(current,part);
				DirectoryInfo directoryInfo=new DirectoryInfo(current);
				if(!directoryInfo.Exists || directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
					return false;
				}
			}
			return true;
		}

		///<summary>True for a path in the updater's folder (Updater\), which a release never writes.</summary>
		public static bool IsUnderUpdaterFolder(string relativePath) {
			string path=(relativePath??"").Replace('/','\\').TrimStart('\\');
			return path.StartsWith(UPDATER_FOLDER_NAME+"\\",StringComparison.OrdinalIgnoreCase)
				|| path.Equals(UPDATER_FOLDER_NAME,StringComparison.OrdinalIgnoreCase);
		}
	}
}
