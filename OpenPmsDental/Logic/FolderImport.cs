// Import Automatically (the Images module): the files that come into a folder go to the patient for whom it was started, and to nobody else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenPmsDental {
	///<summary>One run of Import Automatically, from Start to its end: a folder, and the one patient whose images its files become. Another Start is another FolderImport.
	///All but the watcher's own event is on the window's thread.</summary>
	internal sealed class FolderImport {
		public const string TEXT_STOPPED="Import Automatically was stopped.";
		public const string TEXT_LEFT="Import Automatically ended, because another patient was chosen or the Imaging module was left.";
		private const int COUNT_PATHS_SHOWN=10;
		///<summary>The patient for whom Start was pressed.</summary>
		public readonly long PatNum;
		///<summary>Runs something later on the window's thread. It does nothing when the window is gone.</summary>
		private readonly Action<Action> _actionPost;
		///<summary>One file, as the folder reported it: imports it, or calls AddLate.</summary>
		private readonly Action<FolderImport,string> _actionFile;
		///<summary>Why it ended, and the files that were not imported and are still in the folder.</summary>
		private readonly Action<string,List<string>> _actionLate;
		private readonly FileSystemWatcher _fileSystemWatcher;
		private readonly object _lock=new object();
		private readonly Queue<string> _queuePaths=new Queue<string>();
		private readonly List<string> _listPathsLate=new List<string>();
		///<summary>Null while it runs.</summary>
		private string? _textEnded;
		private bool _isLatePosted;
		private bool _isBusy;

		///<summary>Throws ArgumentException when there is no such folder.</summary>
		public FolderImport(string folder,long patNum,Action<Action> actionPost,Action<FolderImport,string> actionFile,Action<string,List<string>> actionLate) {
			PatNum=patNum;
			_actionPost=actionPost;
			_actionFile=actionFile;
			_actionLate=actionLate;
			_fileSystemWatcher=new FileSystemWatcher(folder);
			_fileSystemWatcher.Created+=FileSystemWatcher_Created;
		}

		public bool IsRunning {
			get {
				lock(_lock) {
					return _textEnded==null;
				}
			}
		}

		public void Start() {
			_fileSystemWatcher.EnableRaisingEvents=true;
		}

		///<summary>Nothing of the folder is taken any more. Files that had come and were not imported yet are told, once for all of them. text: one of the two above.</summary>
		public void End(string text) {
			lock(_lock) {
				if(_textEnded!=null) {
					return;
				}
				_textEnded=text;
			}
			_fileSystemWatcher.Dispose();
			List<string> listPaths;
			lock(_lock) {
				listPaths=_queuePaths.ToList();
				_queuePaths.Clear();
			}
			listPaths.ForEach(AddLate);
		}

		///<summary>A file that is not for the patient who is shown now. It stays in the folder.</summary>
		public void AddLate(string path) {
			lock(_lock) {
				_listPathsLate.Add(path);
				if(_isLatePosted) {
					return;
				}
				_isLatePosted=true;
			}
			_actionPost(TellLate);
		}

		private void TellLate() {
			List<string> listPaths;
			string text;
			lock(_lock) {
				listPaths=_listPathsLate.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
				_listPathsLate.Clear();
				_isLatePosted=false;
				text=_textEnded??TEXT_LEFT;
			}
			listPaths.RemoveAll(x => !File.Exists(x));//Windows can report a file twice, and the first time it was imported
			if(listPaths.Count>0) {
				_actionLate(text,listPaths);
			}
		}

		///<summary>The paths for a message, a line each, not more than fit.</summary>
		public static string GetTextOfPaths(List<string> listPaths) {
			return string.Join("\r\n",listPaths.Take(COUNT_PATHS_SHOWN))+(listPaths.Count>COUNT_PATHS_SHOWN ? "\r\n... ("+listPaths.Count+")" : "");
		}

		///<summary>On a thread of Windows.</summary>
		private void FileSystemWatcher_Created(object sender,FileSystemEventArgs e) {
			bool isRunning;
			lock(_lock) {
				isRunning=_textEnded==null;
				if(isRunning) {
					_queuePaths.Enqueue(e.FullPath);
				}
			}
			if(isRunning) {
				_actionPost(TakeNext);
				return;
			}
			AddLate(e.FullPath);
		}

		///<summary>One at a time: while the message about one file is open, the next one waits.</summary>
		private void TakeNext() {
			if(_isBusy) {
				return;
			}
			string path;
			lock(_lock) {
				if(_queuePaths.Count==0) {
					return;
				}
				path=_queuePaths.Dequeue();
			}
			_isBusy=true;
			try {
				_actionFile(this,path);
			}
			finally {
				_isBusy=false;
				bool isMore;
				lock(_lock) {
					isMore=_queuePaths.Count>0;
				}
				if(isMore) {
					_actionPost(TakeNext);
				}
			}
		}
	}
}
