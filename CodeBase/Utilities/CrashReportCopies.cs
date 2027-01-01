// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 3): the copy of each crash report in the practice's folder. The report is on the computer first; the copy waits beside it until a thread of its own has put
// it there. Nothing ever waits for that thread, so a folder that is slow or gone holds up neither the program nor its end.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace CodeBase {
	///<summary>Nothing here is shown to anybody, and nothing it throws reaches the program.</summary>
	public static class CrashReportCopies {
		///<summary>As many as reports are kept.</summary>
		public const int WaitingKept=CrashReport.ReportsKept;
		private const string FILE_KNOWN="copy-to.txt";
		private const string FILE_LOCK="copying.lock";
		private const string FOLDER_WAITING="ToCopy";
		private const string EXTENSION=".txt";
		///<summary>A copy that is being written. One that is found so was cut off.</summary>
		private const string EXTENSION_SENDING=".sending";
		private const string SECOND="-2";
		private static readonly object _lock=new object();
		private static readonly object _lockKnown=new object();
		private static Thread? _thread;
		private static bool _isAgain;
		private static string _logged="";

		///<summary>For tests: creates the copy instead of CreateNew.</summary>
		internal static Action<string,byte[],Action>? ActionCreateOverride { get; set; }

		///<summary>A test that doesn't say where keeps and copies nothing.</summary>
		private static bool IsOff() {
			return ODBuild.IsUnitTest && string.IsNullOrEmpty(CrashReport.FolderOverride);
		}

		private static string GetWaitingFolder() {
			return Path.Combine(CrashReport.GetFolder(),FOLDER_WAITING);
		}

		///<summary>The last folder this Windows user's program read: "" when the practice has none, null when it never read the setting. Asks nobody, so it can be used before the sign-in and at a crash.</summary>
		public static string? GetKnownFolder() {
			try {
				string path=Path.Combine(CrashReport.GetFolder(),FILE_KNOWN);
				return File.Exists(path) ? File.ReadAllText(path,Encoding.UTF8).Trim() : null;
			}
			catch(Exception ex) when(IsOfFile(ex)) {
				return null;
			}
		}

		///<summary>The setting as it was read just now. What waits is copied there; without a folder no copy is wanted any more.</summary>
		public static void Learn(string? folder) {
			if(IsOff()) {
				return;
			}
			try {
				string folderNew=(folder??"").Trim();
				lock(_lockKnown) {
					if(GetKnownFolder()!=folderNew) {
						Directory.CreateDirectory(CrashReport.GetFolder());
						string path=Path.Combine(CrashReport.GetFolder(),FILE_KNOWN);
						string pathNew=path+"."+Environment.ProcessId.ToString(CultureInfo.InvariantCulture)+".new";
						File.WriteAllText(pathNew,folderNew,Encoding.UTF8);
						File.Move(pathNew,path,true);
					}
				}
				if(folderNew=="") {
					foreach(string path in GetWaiting()) {
						File.Delete(path);
					}
					return;
				}
				Start();
			}
			catch(Exception ex) when(IsOfFile(ex)) {
				Log("The folder for crash reports could not be kept on this computer: "+ex.GetType().Name);
			}
		}

		///<summary>Keeps a copy to be sent, which Start does. No other computer, and no other program on this one, uses the same name.</summary>
		internal static void Keep(string text,string stamp) {
			if(IsOff() || GetKnownFolder()=="") {
				return;
			}
			string folder=GetWaitingFolder();
			Directory.CreateDirectory(folder);
			string path=Path.Combine(folder,"crash-"+GetComputer()+"-"+stamp+EXTENSION);
			File.WriteAllText(path+".new",text,Encoding.UTF8);
			File.Move(path+".new",path,true);
			foreach(string pathOld in GetWaiting().OrderByDescending(x => File.GetLastWriteTimeUtc(x)).Skip(WaitingKept)) {
				File.Delete(pathOld);
			}
		}

		private static string GetComputer() {
			return new string(Environment.MachineName.Select(x => char.IsLetterOrDigit(x) || x=='-' || x=='_' ? x : '_').ToArray());
		}

		private static List<string> GetWaiting() {
			string folder=GetWaitingFolder();
			return Directory.Exists(folder)
				? Directory.GetFiles(folder,"crash-*").Where(x => x.EndsWith(EXTENSION,StringComparison.OrdinalIgnoreCase) || x.EndsWith(EXTENSION_SENDING,StringComparison.OrdinalIgnoreCase)).ToList()
				: new List<string>();
		}

		///<summary>Copies what waits, in the background, and comes back at once. While a copy is on its way, once more after it.</summary>
		public static void Start() {
			if(IsOff()) {
				return;
			}
			lock(_lock) {
				if(_thread!=null) {
					_isAgain=true;
					return;
				}
				_thread=new Thread(Run) { IsBackground=true,Name="CrashReportCopies" };//in the background: the end of the program doesn't wait for it
				_thread.Start();
			}
		}

		///<summary>For tests: false when it still copies after this time.</summary>
		internal static bool WaitUntilDone(TimeSpan timeSpan) {
			return SpinWait.SpinUntil(() => {
				lock(_lock) {
					return _thread==null;
				}
			},timeSpan);
		}

		private static void Run() {
			while(true) {
				try {
					CopyWaiting();
				}
				catch(Exception ex) {//of a thread of its own: thrown, it would end the program
					Log("Crash reports could not be copied: "+ex.GetType().Name);
				}
				lock(_lock) {
					if(!_isAgain) {
						_thread=null;
						return;
					}
					_isAgain=false;
				}
			}
		}

		private static void CopyWaiting() {
			string folder=GetKnownFolder()??"";
			if(folder=="" || GetWaiting().Count==0) {
				return;
			}
			//Another program of the same Windows user copies the same files. A program that is ended lets go of the lock.
			using FileStream? fileStream=TryLock();
			if(fileStream==null) {
				return;//that one copies them, or the next start does
			}
			foreach(string pathCut in GetWaiting().Where(x => x.EndsWith(EXTENSION_SENDING,StringComparison.OrdinalIgnoreCase))) {
				File.Move(pathCut,GetSecondName(pathCut),true);
			}
			foreach(string path in GetWaiting().OrderBy(x => x,StringComparer.Ordinal)) {
				if(!TryCopy(path,folder)) {
					return;//the folder can't be reached or written to: the others wait too
				}
			}
			_logged="";
		}

		private static FileStream? TryLock() {
			for(int i=0;i<20;i++) {
				try {
					return new FileStream(Path.Combine(GetWaitingFolder(),FILE_LOCK),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
				}
				catch(IOException) {
					Thread.Sleep(250);
				}
			}
			return null;
		}

		///<summary>The name for the second and last try of a copy that was cut off in the middle: the first one can be neither read nor replaced there.</summary>
		private static string GetSecondName(string path) {
			string name=Path.GetFileNameWithoutExtension(path);
			return Path.Combine(Path.GetDirectoryName(path)??"",name+(name.EndsWith(SECOND,StringComparison.Ordinal) ? "" : SECOND)+EXTENSION);
		}

		///<summary>False when the folder takes nothing now.</summary>
		private static bool TryCopy(string path,string folder) {
			byte[] arrayBytes;
			string pathSending=Path.ChangeExtension(path,EXTENSION_SENDING);
			try {
				arrayBytes=File.ReadAllBytes(path);
				File.Move(path,pathSending,true);
			}
			catch(FileNotFoundException) {
				return true;//too old by now, or not wanted any more
			}
			bool isMade=false;
			try {
				Create(Path.Combine(folder,Path.GetFileName(path)),arrayBytes,() => isMade=true);
				File.Delete(pathSending);
				return true;
			}
			catch(Exception ex) {
				const int ERROR_FILE_EXISTS=unchecked((int)0x80070050);
				const int ERROR_ALREADY_EXISTS=unchecked((int)0x800700B7);
				if(!isMade && (ex.HResult==ERROR_FILE_EXISTS || ex.HResult==ERROR_ALREADY_EXISTS)) {
					File.Delete(pathSending);//copied before
					return true;
				}
				File.Move(pathSending,isMade ? GetSecondName(path) : path,true);
				Log("Crash reports wait on this computer, the practice's folder takes none: "+ex.GetType().Name+" 0x"+ex.HResult.ToString("X8",CultureInfo.InvariantCulture));
				return false;
			}
		}

		///<summary>Only ever makes a new file: the folder is not listed, and no file in it is opened, renamed or deleted, so the right to create files is enough.</summary>
		private static void Create(string path,byte[] arrayBytes,Action actionMade) {
			if(ActionCreateOverride!=null) {
				ActionCreateOverride(path,arrayBytes,actionMade);
				return;
			}
			using FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
			actionMade();
			fileStream.Write(arrayBytes,0,arrayBytes.Length);
			fileStream.Flush(true);
		}

		private static bool IsOfFile(Exception exception) {
			return exception is IOException || exception is UnauthorizedAccessException || exception is System.Security.SecurityException;
		}

		///<summary>The same line once, until the folder took a copy again.</summary>
		private static void Log(string line) {
			if(_logged==line) {
				return;
			}
			_logged=line;
			ODException.SwallowAnyException(() => Logger.WriteLine(line,"Crash"));
		}
	}
}
