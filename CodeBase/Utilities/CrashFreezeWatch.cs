// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 4): a report of a program that does not answer. When Windows ends it ("Not responding") nothing of it can run any more, so what is known is written while it
// stands still. .NET gives no thread the stack of another one, so the report can't say where it stood.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodeBase {
	///<summary>Asks the thread of the windows for a sign of life. It touches no window.</summary>
	public sealed class CrashFreezeWatch {
		private const int SECONDS_STEP=5;
		///<summary>Without an answer this long, what is known is written on the computer.</summary>
		public const int SecondsNoted=10;
		///<summary>This long, it is a report.</summary>
		public const int SecondsReported=60;
		public const int ReportsPerRun=3;
		private const string PREFIX="standing-still-";
		private const string EXTENSION_COPY=".copy";
		private static CrashFreezeWatch? _watch;
		private readonly object _lock=new object();
		private readonly Action<Action> _actionPost;
		private readonly uint _threadId;
		private readonly ManualResetEventSlim _eventStop=new ManualResetEventSlim();
		private volatile bool _isAnswered=true;
		private bool _isStopped;
		private int _secondsSilent;
		private int _countReports;
		private TimeSpan _timeSpanBusy;
		private string _pathNoted="";

		///<summary>actionPost: runs the action on the thread of the windows as soon as it takes one, and comes back at once. Made on that thread.</summary>
		internal CrashFreezeWatch(Action<Action> actionPost) {
			_actionPost=actionPost;
			_threadId=GetCurrentThreadId();
		}

		///<summary>From the thread of the windows, once its first window is made.</summary>
		public static void Start() {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			if(synchronizationContext==null || _watch!=null) {
				return;
			}
			CrashFreezeWatch watch=new CrashFreezeWatch(x => synchronizationContext.Post(y => x(),null));
			_watch=watch;
			AppDomain.CurrentDomain.ProcessExit+=(sender,e) => Stop();
			new Thread(watch.Run) { IsBackground=true,Name="CrashFreezeWatch" }.Start();
		}

		///<summary>The program ends: its windows take no more questions, and that is as it should be.</summary>
		public static void Stop() {
			_watch?.End();
		}

		internal void End() {
			_eventStop.Set();
			lock(_lock) {
				_isStopped=true;
				DeleteNoted();
			}
		}

		private void Run() {
			//The steps are counted, not the clock: while the computer sleeps, nobody counts.
			while(!_eventStop.Wait(TimeSpan.FromSeconds(SECONDS_STEP))) {
				try {
					Step();
				}
				catch(Exception ex) {//of a thread of its own: thrown, it would end the program
					ODException.SwallowAnyException(() => Logger.WriteLine("A program that stands still could not be noted: "+ex.GetType().Name,"Crash"));
				}
			}
		}

		///<summary>One look, SECONDS_STEP after the last one.</summary>
		internal void Step() {
			lock(_lock) {
				if(_isStopped) {
					return;
				}
				if(_isAnswered) {
					if(_secondsSilent>=SecondsNoted) {
						CrashReport.Note("The windows answer again, after about "+ToText(_secondsSilent)+" seconds");
					}
					DeleteNoted();
					_secondsSilent=0;
					_isAnswered=false;
					_actionPost(() => _isAnswered=true);
					return;
				}
				_secondsSilent+=SECONDS_STEP;
				if(_countReports>=ReportsPerRun) {
					return;
				}
				if(_secondsSilent==SecondsNoted) {
					_timeSpanBusy=GetBusy()??TimeSpan.Zero;
					string path=Path.Combine(CrashReport.GetFolder(),PREFIX+CrashReport.GetStamp(DateTime.Now)+".txt");
					Directory.CreateDirectory(CrashReport.GetFolder());
					File.WriteAllText(path,GetText(false,""),Encoding.UTF8);
					_pathNoted=path;
					if(CrashReportCopies.GetKnownFolder()!="") {
						File.WriteAllText(path+EXTENSION_COPY,GetText(true,"crash-"+Path.GetFileName(path).Substring(PREFIX.Length)),Encoding.UTF8);
					}
				}
				if(_secondsSilent==SecondsReported) {
					_countReports++;
					DeleteNoted();
					CrashReport.WriteStandingStill(x => GetText(x.isCopy,x.localName));
				}
			}
		}

		private string GetText(bool isCopy,string localName) {
			return CrashReport.GetTextStandingStill("The windows have not answered for "+ToText(_secondsSilent)+" seconds.",AppendThread,isCopy,localName);
		}

		///<summary>What Windows says of the thread of the windows: busy, or waiting, and for what kind of thing.</summary>
		private void AppendThread(StringBuilder stringBuilder) {
			using Process process=Process.GetCurrentProcess();
			ProcessThread? processThread=process.Threads.Cast<ProcessThread>().FirstOrDefault(x => x.Id==_threadId);
			if(processThread==null) {
				stringBuilder.AppendLine("The thread of the windows is gone.");
				return;
			}
			stringBuilder.AppendLine("The thread of the windows: "+processThread.ThreadState
				+(processThread.ThreadState==System.Diagnostics.ThreadState.Wait ? ", for "+processThread.WaitReason : "")
				+(_secondsSilent>SecondsNoted ? ". Of the last "+ToText(_secondsSilent-SecondsNoted)+" seconds it computed for "
					+ToText((int)(processThread.TotalProcessorTime-_timeSpanBusy).TotalSeconds) : ""));
			stringBuilder.AppendLine("Where in the program it stood is not known: .NET doesn't tell it to another thread.");
		}

		private TimeSpan? GetBusy() {
			using Process process=Process.GetCurrentProcess();
			return process.Threads.Cast<ProcessThread>().FirstOrDefault(x => x.Id==_threadId)?.TotalProcessorTime;
		}

		private void DeleteNoted() {
			if(_pathNoted=="") {
				return;
			}
			string path=_pathNoted;
			_pathNoted="";
			ODException.SwallowAnyException(() => {
				File.Delete(path);
				File.Delete(path+EXTENSION_COPY);
			});
		}

		private static string ToText(int number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>At the program's start: what an earlier run noted before it was ended while it stood still becomes a report.</summary>
		public static void TakeLeft() {
			try {
				string folder=CrashReport.GetFolder();
				if(!Directory.Exists(folder)) {
					return;
				}
				foreach(string path in Directory.GetFiles(folder,PREFIX+"*.txt")) {
					if(IsRunning(path)) {
						continue;
					}
					string line="Ended while it did not answer. Found at the next start.\r\n";
					string stamp=Path.GetFileNameWithoutExtension(path).Substring(PREFIX.Length);
					if(File.Exists(path+EXTENSION_COPY)) {
						CrashReportCopies.Keep(line+File.ReadAllText(path+EXTENSION_COPY,Encoding.UTF8),stamp);
						File.Delete(path+EXTENSION_COPY);
					}
					File.WriteAllText(Path.Combine(folder,"crash-"+stamp+".txt"),line+File.ReadAllText(path,Encoding.UTF8),Encoding.UTF8);
					File.Delete(path);
				}
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//another program that starts now took it
				ex.DoNothing();
			}
		}

		///<summary>Whether the program that noted it, the last number of the name, still runs: it may go on.</summary>
		private static bool IsRunning(string path) {
			string name=Path.GetFileNameWithoutExtension(path);
			if(!int.TryParse(name.Substring(name.LastIndexOf('-')+1),NumberStyles.None,CultureInfo.InvariantCulture,out int processId)) {
				return false;
			}
			try {
				using Process process=Process.GetProcessById(processId);
				return process.StartTime<File.GetLastWriteTime(path);//else another program has the number by now
			}
			catch(Exception ex) when(ex is ArgumentException || ex is InvalidOperationException) {
				return false;
			}
			catch(System.ComponentModel.Win32Exception) {//of somebody else, so not the program that wrote here
				return false;
			}
		}

		[DllImport("kernel32.dll")]
		private static extern uint GetCurrentThreadId();
	}
}
