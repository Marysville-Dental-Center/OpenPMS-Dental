// READS-FILES (docs/specs/api-practice-files.md): the templates of letters, and the working copy of one that is being edited while the OpenPMS API keeps them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	///<summary>The templates of letters: with the images area read through the OpenPMS API those of the server's store, else those in the folder of the program's own setup.</summary>
	public static class LetterTemplates {
		///<summary>The template's bytes, or null when there is no such file. Throws ApiException when the server doesn't answer, and IOException when the file can't be read.</summary>
		public static byte[]? Read(LetterMerge letterMerge) {
			Meth.NoCheckMiddleTierRole();
			StoredPracticeFile? storedPracticeFile=PracticeFiles.Get(PracticeFolder.LetterTemplates,letterMerge.TemplateName);
			if(storedPracticeFile!=null) {
				return storedPracticeFile.Bytes;
			}
			string? path=StoredFiles.TryGetLetterTemplatePath(letterMerge);
			return path!=null && File.Exists(path) ? ChartLetterEditSession.ReadShared(path) : null;
		}
	}

	///<summary>What a save of the working copy came to. Error is null when it is stored.</summary>
	public class LetterTemplateSavedEventArgs:EventArgs {
		public Exception? Error;
		///<summary>Somebody else changed the template meanwhile, or the name is in use: it can be stored under another name.</summary>
		public bool CanUseOtherName => Error is ApiException ex && (ex.Code==PracticeFiles.CodeChanged || PracticeFiles.IsNameInUse(ex));
	}

	///<summary>A template of the server's store that is open in a word processor on this computer. The word processor works on a copy, in a folder of its own below the Windows user's folders, and each save
	///goes to the store over the version it was made from; one that somebody else changed meanwhile is never overwritten. The copy stays until it is stored: what the program couldn't store before it was
	///closed is found by FindEnded.</summary>
	public sealed class LetterTemplateEditSession:IDisposable {
		private const string SESSION_FILE_NAME="template.session";
		private const string SESSION_HEADER="LetterTemplateEditSession 1";
		private const int DEBOUNCE_MS=1500;
		private readonly object _lock=new object();
		private readonly FileStream _fileStreamSession;
		private readonly LetterMergeFiles? _letterMergeFiles;
		private readonly long _userNum=Security.CurUser?.UserNum??0;
		private FileSystemWatcher? _fileSystemWatcher;
		private Timer? _timer;
		private int _countRetries;
		private bool _isDisposed;
		///<summary>The fingerprint of the file in the store that this copy goes over; blank when it is to be a new file.</summary>
		private string _sha256Stored;
		///<summary>The fingerprint of the working copy when it was last the same as the store's.</summary>
		private string _sha256Working;
		public string TemplateName { get; private set; }
		public string WorkingFilePath { get; }
		public string FolderPath => Path.GetDirectoryName(WorkingFilePath)!;
		///<summary>Raised on a background thread.</summary>
		public event EventHandler<LetterTemplateSavedEventArgs>? Saved;

		///<summary>letterMergeFiles: the data file that the word processor shows the template with; deleted with this session.</summary>
		public LetterTemplateEditSession(string templateName,byte[] bytesStored,LetterMergeFiles? letterMergeFiles=null,string? root=null) {
			TemplateName=templateName;
			_letterMergeFiles=letterMergeFiles;
			string folder=Path.Combine(root??GetRoot(),"Edit_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			WorkingFilePath=Path.Combine(folder,Path.GetFileName(templateName.Replace('\\','/')));
			byte[] bytesWorking=WithoutDataSource(templateName,bytesStored);
			_sha256Stored=PracticeFiles.GetSha256(bytesStored);
			_sha256Working=PracticeFiles.GetSha256(bytesWorking);
			File.WriteAllBytes(WorkingFilePath,bytesWorking);
			_fileStreamSession=OpenSessionFile(folder,FileMode.CreateNew);
			WriteSessionFile();
		}

		///<summary>Goes on with one that ended.</summary>
		public LetterTemplateEditSession(LetterTemplateEnded letterTemplateEnded) {
			TemplateName=letterTemplateEnded.TemplateName;
			WorkingFilePath=letterTemplateEnded.WorkingFilePath;
			_sha256Stored=letterTemplateEnded.Sha256Stored;
			_sha256Working=letterTemplateEnded.Sha256Working;
			_fileStreamSession=OpenSessionFile(FolderPath,FileMode.Create);
			WriteSessionFile();
		}

		public static string GetRoot() {
			return Path.Combine(Path.GetDirectoryName(LetterMergeFiles.GetRoot())!,"LetterTemplates");
		}

		private static byte[] WithoutDataSource(string templateName,byte[] arrayBytes) {
			return DocxMailMerge.IsSupportedTemplate(templateName) ? DocxMailMerge.RemoveDataSource(arrayBytes) : arrayBytes;
		}

		///<summary>Stores the working copy when it has changed. True when it was stored. templateNameNew: as a new file with this name, and from now on that one. Throws IOException while the word processor is
		///writing, and ApiException when the server refuses it or doesn't answer.</summary>
		public bool Store(string? templateNameNew=null) {
			lock(_lock) {
				if(_isDisposed || !File.Exists(WorkingFilePath)) {
					return false;
				}
				byte[] bytesWorking=ChartLetterEditSession.ReadShared(WorkingFilePath);
				string sha256Working=PracticeFiles.GetSha256(bytesWorking);
				if(bytesWorking.Length==0 || (templateNameNew==null && sha256Working==_sha256Working)) {
					return false;//empty: the word processor has only begun to write
				}
				byte[] bytesStored=WithoutDataSource(TemplateName,bytesWorking);
				string sha256Replaced=templateNameNew==null ? _sha256Stored : "";
				if(Security.CurUser?.UserNum!=_userNum) {//the server records who is signed in
					throw new ODException(Lans.g("LetterTemplates","The user who opened this template is no longer signed in."));
				}
				PracticeFiles.Upload(PracticeFolder.LetterTemplates,templateNameNew??TemplateName,bytesStored,sha256Replaced);
				TemplateName=templateNameNew??TemplateName;
				_sha256Stored=PracticeFiles.GetSha256(bytesStored);
				_sha256Working=sha256Working;
				WriteSessionFile();
				return true;
			}
		}

		///<summary>From now on each save of the word processor is stored.</summary>
		public void StartWatching() {
			lock(_lock) {
				if(_isDisposed || _fileSystemWatcher!=null) {
					return;
				}
				_timer=new Timer(Timer_Tick,null,Timeout.Infinite,Timeout.Infinite);
				_fileSystemWatcher=new FileSystemWatcher(FolderPath) { NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size };
				//Word saves to a temporary file and gives it the name, so the whole folder is watched.
				_fileSystemWatcher.Changed+=FileSystemWatcher_Event;
				_fileSystemWatcher.Created+=FileSystemWatcher_Event;
				_fileSystemWatcher.Renamed+=FileSystemWatcher_Event;
				_fileSystemWatcher.EnableRaisingEvents=true;
			}
		}

		private void FileSystemWatcher_Event(object sender,FileSystemEventArgs e) {
			if(!string.Equals(e.FullPath,WorkingFilePath,StringComparison.OrdinalIgnoreCase)) {
				return;
			}
			lock(_lock) {
				_countRetries=0;
				_timer?.Change(DEBOUNCE_MS,Timeout.Infinite);
			}
		}

		private void Timer_Tick(object? state) {
			try {
				if(Store()) {
					Saved?.Invoke(this,new LetterTemplateSavedEventArgs());
				}
			}
			catch(IOException) when(_countRetries<20) {
				lock(_lock) {
					_countRetries++;
					_timer?.Change(DEBOUNCE_MS,Timeout.Infinite);//the word processor is still writing it
				}
			}
			catch(Exception ex) {
				Saved?.Invoke(this,new LetterTemplateSavedEventArgs { Error=ex });
			}
		}

		public bool IsOpenInEditor() {
			return IsOpenInEditor(WorkingFilePath);
		}

		///<summary>Stops watching. The folder is deleted when its copy is stored and no longer open; else FindEnded finds it.</summary>
		public void Dispose() {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				_fileSystemWatcher?.Dispose();
				_timer?.Dispose();
				_timer=null;
				_fileStreamSession.Dispose();
			}
			_letterMergeFiles?.Dispose();
			LetterTemplateEnded? letterTemplateEnded=LetterTemplateEnded.Read(FolderPath);
			if(letterTemplateEnded!=null && !letterTemplateEnded.IsChanged && !letterTemplateEnded.IsOpen) {
				letterTemplateEnded.TryDelete();
			}
		}

		private static FileStream OpenSessionFile(string folder,FileMode fileMode) {
			return new FileStream(Path.Combine(folder,SESSION_FILE_NAME),fileMode,FileAccess.ReadWrite,FileShare.Read);
		}

		private void WriteSessionFile() {
			byte[] arrayBytes=Encoding.UTF8.GetBytes(string.Join("\r\n",SESSION_HEADER,"Name="+TemplateName,"File="+Path.GetFileName(WorkingFilePath),"Stored="+_sha256Stored,"Working="+_sha256Working));
			_fileStreamSession.SetLength(0);
			_fileStreamSession.Write(arrayBytes,0,arrayBytes.Length);
			_fileStreamSession.Flush(true);
		}

		///<summary>Those of earlier runs of the program that are still there. One that is in use, by this program or another copy of it, is left out.</summary>
		public static List<LetterTemplateEnded> FindEnded(string? root=null) {
			root=root??GetRoot();
			if(!Directory.Exists(root)) {
				return new List<LetterTemplateEnded>();
			}
			return Directory.GetDirectories(root,"Edit_*").Select(LetterTemplateEnded.Read).Where(x => x!=null).Select(x => x!).ToList();
		}

		///<summary>Word and LibreOffice put a file ("~$..." or ".~lock...#") beside a document that they have open, and Word also keeps others from writing it.</summary>
		internal static bool IsOpenInEditor(string path) {
			try {
				string folder=Path.GetDirectoryName(path)!;
				if(Directory.EnumerateFiles(folder).Select(x => Path.GetFileName(x)).Any(x => x.StartsWith("~$",StringComparison.Ordinal) || x.StartsWith(".~lock.",StringComparison.Ordinal))) {
					return true;
				}
				if(File.Exists(path)) {
					using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
				}
				return false;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return true;
			}
		}

		internal static Dictionary<string,string>? ReadSessionFile(string folder) {
			try {
				//In use, the file is open for writing: asking that nobody writes it then fails.
				using FileStream fileStream=new FileStream(Path.Combine(folder,SESSION_FILE_NAME),FileMode.Open,FileAccess.Read,FileShare.Read);
				using StreamReader streamReader=new StreamReader(fileStream,Encoding.UTF8);
				string[] arrayLines=streamReader.ReadToEnd().Replace("\r","").Split('\n');
				if(arrayLines[0]!=SESSION_HEADER) {
					return null;
				}
				return arrayLines.Skip(1).Select(x => x.Split(new[] { '=' },2)).Where(x => x.Length==2).GroupBy(x => x[0]).ToDictionary(x => x.Key,x => x.First()[1]);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return null;
			}
		}
	}

	///<summary>A template's working copy whose program was closed.</summary>
	public class LetterTemplateEnded {
		public string FolderPath="";
		public string WorkingFilePath="";
		public string TemplateName="";
		public string Sha256Stored="";
		public string Sha256Working="";
		///<summary>It holds a change that was never stored.</summary>
		public bool IsChanged;
		public bool IsOpen;

		///<summary>Null when it is in use, or not one.</summary>
		public static LetterTemplateEnded? Read(string folder) {
			Dictionary<string,string>? dictValues=LetterTemplateEditSession.ReadSessionFile(folder);
			if(dictValues==null || !dictValues.TryGetValue("Name",out string? name) || !dictValues.TryGetValue("File",out string? file) || !dictValues.TryGetValue("Stored",out string? sha256Stored)
				|| !dictValues.TryGetValue("Working",out string? sha256Working) || file=="" || file!=Path.GetFileName(file))
			{
				return null;
			}
			LetterTemplateEnded letterTemplateEnded=new LetterTemplateEnded { FolderPath=folder,WorkingFilePath=Path.Combine(folder,file),TemplateName=name,Sha256Stored=sha256Stored,Sha256Working=sha256Working };
			letterTemplateEnded.IsOpen=LetterTemplateEditSession.IsOpenInEditor(letterTemplateEnded.WorkingFilePath);
			if(File.Exists(letterTemplateEnded.WorkingFilePath)) {
				try {
					byte[] arrayBytes=ChartLetterEditSession.ReadShared(letterTemplateEnded.WorkingFilePath);
					letterTemplateEnded.IsChanged=arrayBytes.Length>0 && PracticeFiles.GetSha256(arrayBytes)!=sha256Working;
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					return null;//it is being written: the next time
				}
			}
			return letterTemplateEnded;
		}

		public bool TryDelete() {
			try {
				Directory.Delete(FolderPath,true);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return false;
			}
		}

		///<summary>For a change that nobody wants to store: it is kept, but not offered again. The new folder, or null when it can't be moved.</summary>
		public string? PutAside() {
			try {
				string root=Path.Combine(Path.GetDirectoryName(FolderPath)!,"NotStored");
				Directory.CreateDirectory(root);
				string folder=Path.Combine(root,Path.GetFileName(FolderPath));
				Directory.Move(FolderPath,folder);
				return folder;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return null;
			}
		}
	}
}
