// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CodeBase {
	///<summary>FB-1: one text file per unhandled exception, with what is needed to debug it later: the exception chain (type, message,
	///HResult, data, stack of every inner exception), the program's version and build, Windows and .NET, the process's memory, handle, GDI and
	///USER object counts, the thread, the program's state (module, windows open; given by FuncAppState) and the last things the user did
	///(Note). Before, a crash that ended the process (a WPF exception on the UI thread, for example the tooltip crash of 2026-11-25) left only
	///Windows' own event log entry, and the handled paths wrote one line of exception text.
	///
	///Files go to %LOCALAPPDATA%\OpenPMS-Dental\CrashReports (always writable, unlike the program folder), named crash-yyyyMMdd-HHmmss-fff-pid.txt;
	///the newest ReportsKept are kept. A line naming the file also goes to the Logger's "Crash" folder. No password and no command-line value is
	///written, and the state lines carry numbers and type names only; an exception's message can quote what was typed. A practice may have a folder
	///for copies (CrashReportCopies, docs/specs/crash-report-folder.md): the copy is a text of its own, without what a message quotes.
	///Never throws: a report that cannot be written is skipped.</summary>
	public static class CrashReport {
		#region Fields
		///<summary>The last things done, oldest first.</summary>
		public const int BreadcrumbCount=60;
		///<summary>The last lines of the OpenPmsApi log that go into a report.</summary>
		public const int ApiLinesCount=200;
		private const int API_LINE_LENGTH=1000;
		private const int WM_DISPLAYCHANGE=0x007E;
		private const int WM_DPICHANGED=0x02E0;
		private const int WM_THEMECHANGED=0x031A;
		///<summary>Reports kept in the folder; older ones are deleted when a new one is written.</summary>
		public const int ReportsKept=50;
		private static readonly object _lock=new object();
		private static readonly Queue<Breadcrumb> _queueBreadcrumbs=new Queue<Breadcrumb>();
		private static Breadcrumb _breadcrumbLast;
		private static readonly Queue<string> _queueApiLines=new Queue<string>();
		///<summary>The last exception reported, so the same exception reaching two handlers (the WPF dispatcher, then the AppDomain) gives one
		///report.</summary>
		private static Exception _exceptionLast;
		[ThreadStatic]
		private static bool _isWriting;
		#endregion Fields

		#region Properties
		///<summary>The program's state for the report: lines such as "Module: Imaging", "PatNum: 42", "Windows open: FormOpenDental, FormVideo".
		///Set by the program at start. Called on the thread that crashed; it must not show anything, and what it throws is caught.</summary>
		public static Func<List<string>> FuncAppState { get; set; }

		///<summary>For tests: the folder to write to instead of %LOCALAPPDATA%\OpenPMS-Dental\CrashReports. Null for the default.</summary>
		public static string FolderOverride { get; set; }
		#endregion Properties

		#region Public methods
		///<summary>The folder reports go to.</summary>
		public static string GetFolder() {
			if(!string.IsNullOrEmpty(FolderOverride)) {
				return FolderOverride;
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.ProgramDataFolderName,"CrashReports");
		}

		///<summary>Remembers one thing the user or the program did ("Module: Imaging", "Window opened: FormVideo"), for the next report. Cheap and
		///thread-safe; keeps the last BreadcrumbCount. The same once more, with nothing in between, is counted there and takes no second place.</summary>
		public static void Note(string text) {
			lock(_lock) {
				DateTime dateTimeNow=DateTime.Now;
				int threadId=Thread.CurrentThread.ManagedThreadId;
				if(_breadcrumbLast!=null && _breadcrumbLast.ThreadId==threadId && _breadcrumbLast.Text==(text??"")) {
					_breadcrumbLast.Count++;
					_breadcrumbLast.DateTimeLast=dateTimeNow;
					return;
				}
				_breadcrumbLast=new Breadcrumb { Text=text??"",ThreadId=threadId,Count=1,DateTimeFirst=dateTimeNow,DateTimeLast=dateTimeNow };
				_queueBreadcrumbs.Enqueue(_breadcrumbLast);
				while(_queueBreadcrumbs.Count>BreadcrumbCount) {
					_queueBreadcrumbs.Dequeue();
				}
			}
		}

		///<summary>Notes what Windows tells the main window and what can reach every open window: a changed theme (WPF then unloads the content of its windows and loads it again), another
		///display or another scale. The kind only.</summary>
		public static void NoteWindowsMessage(int msg,IntPtr wParam) {
			switch(msg) {
				case WM_THEMECHANGED:
					Note("Windows: theme changed");
					return;
				case WM_DISPLAYCHANGE:
					Note("Windows: display changed");
					return;
				case WM_DPICHANGED:
					Note("Windows: scale changed to "+((long)wParam & 0xFFFF).ToString(CultureInfo.InvariantCulture)+" dpi");
					return;
			}
		}

		///<summary>The remembered notes, oldest first.</summary>
		public static List<string> GetBreadcrumbs() {
			lock(_lock) {
				return _queueBreadcrumbs.Select(x => x.ToString()).ToList();
			}
		}

		///<summary>Remembers a line of the OpenPmsApi log: that file has the lines of every program that runs on the computer, a report those of its own run.</summary>
		public static void NoteApiLine(string text) {
			string line=text??"";
			line=DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+" "+(line.Length>API_LINE_LENGTH ? line.Substring(0,API_LINE_LENGTH)+"..." : line);
			lock(_lock) {
				_queueApiLines.Enqueue(line);
				while(_queueApiLines.Count>ApiLinesCount) {
					_queueApiLines.Dequeue();
				}
			}
		}

		internal static List<string> GetApiLines() {
			lock(_lock) {
				return _queueApiLines.ToList();
			}
		}

		///<summary>Writes a report for ex and returns its path, or "" when nothing was written (no exception, the same exception again, a report
		///already being written on this thread, or the file could not be written). source names the handler ("AppDomain.UnhandledException");
		///isTerminating says whether the process ends now.</summary>
		public static string Write(Exception ex,string source,bool isTerminating) {
			if(ex==null || _isWriting) {
				return "";
			}
			lock(_lock) {
				if(ReferenceEquals(ex,_exceptionLast)) {
					return "";
				}
				_exceptionLast=ex;
			}
			_isWriting=true;
			try {
				DateTime dateTimeNow=DateTime.Now;
				string path=WriteLocal(GetText(ex,source,isTerminating,dateTimeNow),dateTimeNow);
				ODException.SwallowAnyException(() => Logger.WriteLine(source+": "+ex.GetType().FullName+": "+ex.Message+" Crash report: "+path,"Crash"));
				ODException.SwallowAnyException(() => CrashReportCopies.Keep(GetTextCopy(ex,source,isTerminating,dateTimeNow,Path.GetFileName(path)),GetStamp(dateTimeNow)));
				if(!isTerminating) {//else at the next start: the process ends as fast as without a copy
					CrashReportCopies.Start();
				}
				return path;
			}
			catch(Exception exWrite) {
				exWrite.DoNothing();
				return "";
			}
			finally {
				_isWriting=false;
			}
		}

		///<summary>CRASH-FOLDER: the report of a program that does not answer (CrashFreezeWatch), on the computer and, when the practice has a folder, its copy. funcGetText: whether it is for the copy, and the
		///name of the report on the computer.</summary>
		internal static void WriteStandingStill(Func<(bool isCopy,string localName),string> funcGetText) {
			DateTime dateTimeNow=DateTime.Now;
			string path=WriteLocal(funcGetText((false,"")),dateTimeNow);
			CrashReportCopies.Keep(funcGetText((true,Path.GetFileName(path))),GetStamp(dateTimeNow));
			CrashReportCopies.Start();
		}

		private static string WriteLocal(string text,DateTime dateTime) {
			string folder=GetFolder();
			Directory.CreateDirectory(folder);
			string path=Path.Combine(folder,"crash-"+GetStamp(dateTime)+".txt");
			File.WriteAllText(path,text,Encoding.UTF8);
			PruneOldReports(folder);
			return path;
		}

		///<summary>The time to the millisecond and the process: no two reports of a computer have the same.</summary>
		internal static string GetStamp(DateTime dateTime) {
			return dateTime.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+"-"+Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The report's text. Each section is written on its own, so one that fails still leaves the others.</summary>
		public static string GetText(Exception ex,string source,bool isTerminating,DateTime dateTimeNow) {
			StringBuilder stringBuilder=new StringBuilder();
			AppendHead(stringBuilder,"Crash report",dateTimeNow);
			stringBuilder.AppendLine("Caught by: "+(source??"")+(isTerminating ? " (the process ends)" : ""));
			stringBuilder.AppendLine("Exception: "+(ex==null ? "(none)" : ex.GetType().FullName+": "+ex.Message));
			AppendSection(stringBuilder,"Thread",AppendThread);
			AppendFacts(stringBuilder,isCopy:false);
			AppendSection(stringBuilder,"Program state",AppendAppState);
			AppendLast(stringBuilder,isCopy:false);
			AppendSection(stringBuilder,"Exception detail",x => AppendException(x,ex,0,"",isCopy:false));
			AppendSection(stringBuilder,"Exception.ToString()",x => x.AppendLine(ex?.ToString()??""));
			return stringBuilder.ToString();
		}

		///<summary>CRASH-FOLDER (docs/specs/crash-report-folder.md, section 3): the text that leaves the computer: the same facts, without what a message can quote.</summary>
		internal static string GetTextCopy(Exception ex,string source,bool isTerminating,DateTime dateTimeNow,string localName) {
			StringBuilder stringBuilder=new StringBuilder();
			AppendHead(stringBuilder,"Crash report (copy)",dateTimeNow);
			AppendLocalName(stringBuilder,localName);
			stringBuilder.AppendLine("Caught by: "+CrashReportMask.Mask(source)+(isTerminating ? " (the process ends)" : ""));
			stringBuilder.AppendLine("Exception: "+(ex==null ? "(none)" : ex.GetType().FullName));
			AppendSection(stringBuilder,"Thread",AppendThread,isCopy:true);
			AppendFacts(stringBuilder,isCopy:true);
			AppendSection(stringBuilder,"Program state",AppendAppState,isCopy:true);
			AppendLast(stringBuilder,isCopy:true);
			AppendSection(stringBuilder,"Exception detail",x => AppendException(x,ex,0,"",isCopy:true),isCopy:true);
			return WithoutProfile(stringBuilder.ToString());
		}

		///<summary>For CrashFreezeWatch, from its own thread: nothing here asks a window or the program's state, which belong to the thread that stands still.</summary>
		internal static string GetTextStandingStill(string line,Action<StringBuilder> actionAppendThread,bool isCopy,string localName) {
			StringBuilder stringBuilder=new StringBuilder();
			AppendHead(stringBuilder,"The program does not answer"+(isCopy ? " (copy)" : ""),DateTime.Now);
			if(isCopy) {
				AppendLocalName(stringBuilder,localName);
			}
			stringBuilder.AppendLine(line);
			AppendSection(stringBuilder,"Thread",actionAppendThread,isCopy);
			AppendFacts(stringBuilder,isCopy);
			AppendLast(stringBuilder,isCopy);
			return isCopy ? WithoutProfile(stringBuilder.ToString()) : stringBuilder.ToString();
		}
		#endregion Public methods

		#region Sections
		private static void AppendHead(StringBuilder stringBuilder,string title,DateTime dateTimeNow) {
			stringBuilder.AppendLine("===== "+title+" =====");
			stringBuilder.AppendLine("Time: "+dateTimeNow.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)
				+" local, "+dateTimeNow.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+" UTC");
		}

		private static void AppendLocalName(StringBuilder stringBuilder,string localName) {
			stringBuilder.AppendLine("The whole report is on that computer: "+localName+", in %LOCALAPPDATA%\\"+ProgramNames.ProgramDataFolderName+"\\CrashReports of the Windows user.");
		}

		private static void AppendFacts(StringBuilder stringBuilder,bool isCopy) {
			AppendSection(stringBuilder,"Program",AppendProgram,isCopy);
			AppendSection(stringBuilder,"Computer",x => AppendComputer(x,isCopy),isCopy);
			AppendSection(stringBuilder,"Process",AppendProcess,isCopy);
		}

		private static void AppendLast(StringBuilder stringBuilder,bool isCopy) {
			AppendSection(stringBuilder,"Last actions (oldest first)",x => {
				foreach(string line in GetBreadcrumbs()) {
					x.AppendLine(line);
				}
			},isCopy);
			AppendSection(stringBuilder,"OpenPmsApi log, the last lines of this run (oldest first)",x => {
				foreach(string line in GetApiLines()) {
					x.AppendLine(isCopy ? CrashReportMask.Mask(line) : line);
				}
			},isCopy);
		}

		///<summary>The folder of the Windows user has their name.</summary>
		private static string WithoutProfile(string text) {
			string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			return profile.Length<4 ? text : text.Replace(profile,"%USERPROFILE%",StringComparison.OrdinalIgnoreCase);
		}

		private static void AppendSection(StringBuilder stringBuilder,string title,Action<StringBuilder> actionAppend,bool isCopy=false) {
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("--- "+title+" ---");
			try {
				actionAppend(stringBuilder);
			}
			catch(Exception ex) {
				stringBuilder.AppendLine("(not available: "+ex.GetType().Name+(isCopy ? "" : ": "+ex.Message)+")");
			}
		}

		private static void AppendThread(StringBuilder stringBuilder) {
			Thread thread=Thread.CurrentThread;
			stringBuilder.AppendLine("Managed id: "+thread.ManagedThreadId+", name: "+(thread.Name??"(none)")+", background: "+thread.IsBackground
				+", apartment: "+thread.GetApartmentState()+", thread pool: "+thread.IsThreadPoolThread);
			stringBuilder.AppendLine("Culture: "+thread.CurrentCulture.Name+", UI culture: "+thread.CurrentUICulture.Name);
		}

		private static void AppendProgram(StringBuilder stringBuilder) {
			string pathExe=Environment.ProcessPath??"";
			stringBuilder.AppendLine("Executable: "+pathExe);
			if(pathExe!="" && File.Exists(pathExe)) {
				FileVersionInfo fileVersionInfo=FileVersionInfo.GetVersionInfo(pathExe);
				stringBuilder.AppendLine("File version: "+fileVersionInfo.FileVersion+", product version: "+fileVersionInfo.ProductVersion);
				stringBuilder.AppendLine("Executable written: "+File.GetLastWriteTime(pathExe).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
			}
			stringBuilder.AppendLine("Build: "+(ODBuild.IsDebug() ? "Debug" : "Release")+", "+(Environment.Is64BitProcess ? "64-bit" : "32-bit")+" process");
			//Only the names of the arguments: a value can be a user name or a password.
			string[] arrayArgs=Environment.GetCommandLineArgs().Skip(1).ToArray();
			stringBuilder.AppendLine("Arguments: "+(arrayArgs.Length==0 ? "(none)"
				: string.Join(" ",arrayArgs.Select(x => x.Contains("=") ? x.Substring(0,x.IndexOf('='))+"=..." : "(value)"))));
		}

		private static void AppendComputer(StringBuilder stringBuilder,bool isCopy) {
			stringBuilder.AppendLine("Windows: "+RuntimeInformation.OSDescription+" ("+Environment.OSVersion.Version+"), "+RuntimeInformation.OSArchitecture);
			stringBuilder.AppendLine(".NET: "+RuntimeInformation.FrameworkDescription);
			stringBuilder.AppendLine("Computer: "+Environment.MachineName+(isCopy ? "" : ", user: "+Environment.UserName)+", processors: "+Environment.ProcessorCount
				+", remote session: "+System.Windows.Forms.SystemInformation.TerminalServerSession);
			stringBuilder.AppendLine("Screens: "+string.Join("; ",System.Windows.Forms.Screen.AllScreens.Select(x => x.Bounds.Width+"x"+x.Bounds.Height
				+(x.Primary ? " primary" : ""))));
		}

		private static void AppendProcess(StringBuilder stringBuilder) {
			using Process process=Process.GetCurrentProcess();
			stringBuilder.AppendLine("Pid: "+process.Id+", started: "+process.StartTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)
				+", running for: "+(DateTime.Now-process.StartTime).ToString(@"d\.hh\:mm\:ss",CultureInfo.InvariantCulture));
			stringBuilder.AppendLine("Memory: working set "+ToMB(process.WorkingSet64)+", private "+ToMB(process.PrivateMemorySize64)
				+", managed heap "+ToMB(GC.GetTotalMemory(false))+", GC counts "+GC.CollectionCount(0)+"/"+GC.CollectionCount(1)+"/"+GC.CollectionCount(2));
			stringBuilder.AppendLine("Handles: "+process.HandleCount+", threads: "+process.Threads.Count
				+", GDI objects: "+GetGuiResources(process.Handle,0)+", USER objects: "+GetGuiResources(process.Handle,1)
				+" (Windows ends a process at 10000 of either)");
		}

		private static void AppendAppState(StringBuilder stringBuilder) {
			Func<List<string>> funcAppState=FuncAppState;
			if(funcAppState==null) {
				stringBuilder.AppendLine("(not given)");
				return;
			}
			foreach(string line in funcAppState()??new List<string>()) {
				stringBuilder.AppendLine(line);
			}
		}

		///<summary>Every exception of the chain: type, message, HResult, source, method, data and stack; the inner exceptions after it, each
		///AggregateException's all of them, at most 10 deep. In the copy without what the program or a user can have put into one: the source, the
		///data and most messages.</summary>
		private static void AppendException(StringBuilder stringBuilder,Exception ex,int depth,string label,bool isCopy) {
			if(ex==null) {
				return;
			}
			if(depth>=10) {
				stringBuilder.AppendLine("(more inner exceptions not shown)");
				return;
			}
			if(depth>0) {
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("Inner exception "+label+":");
			}
			stringBuilder.AppendLine("Type: "+ex.GetType().FullName);
			stringBuilder.AppendLine("Message: "+(isCopy ? CrashReportMask.GetMessage(ex) : ex.Message));
			stringBuilder.AppendLine("HResult: 0x"+ex.HResult.ToString("X8",CultureInfo.InvariantCulture));
			stringBuilder.AppendLine((isCopy ? "Method: " : "Source: "+(ex.Source??"")+", method: ")+(SafeTargetSite(ex)??""));
			if(isCopy && ex.Data!=null && ex.Data.Count>0) {
				stringBuilder.AppendLine("Data: "+ex.Data.Count.ToString(CultureInfo.InvariantCulture)+" (only in the report on the computer)");
			}
			if(!isCopy && ex.Data!=null && ex.Data.Count>0) {
				foreach(DictionaryEntry dictionaryEntry in ex.Data) {
					string value=dictionaryEntry.Value?.ToString()??"";
					stringBuilder.AppendLine("Data: "+dictionaryEntry.Key+" = "+(value.Length>500 ? value.Substring(0,500)+"..." : value));
				}
			}
			stringBuilder.AppendLine("Stack:");
			stringBuilder.AppendLine(ex.StackTrace??"(none)");
			if(ex is AggregateException aggregateException) {
				for(int i=0;i<aggregateException.InnerExceptions.Count;i++) {
					AppendException(stringBuilder,aggregateException.InnerExceptions[i],depth+1,(label=="" ? "" : label+".")+(i+1),isCopy);
				}
				return;
			}
			AppendException(stringBuilder,ex.InnerException,depth+1,(label=="" ? "" : label+".")+"1",isCopy);
		}
		#endregion Sections

		#region Helpers
		private static string SafeTargetSite(Exception ex) {
			try {
				return ex.TargetSite==null ? null : ex.TargetSite.DeclaringType?.FullName+"."+ex.TargetSite.Name;
			}
			catch {
				return null;
			}
		}

		private static string ToMB(long bytes) {
			return (bytes/(1024.0*1024.0)).ToStringNetFx("0.0",CultureInfo.InvariantCulture)+" MB";
		}

		private static void PruneOldReports(string folder) {
			List<FileInfo> listFiles=new DirectoryInfo(folder).GetFiles("crash-*.txt").OrderByDescending(x => x.Name).ToList();
			foreach(FileInfo fileInfo in listFiles.Skip(ReportsKept)) {
				ODException.SwallowAnyException(() => fileInfo.Delete());
			}
		}

		///<summary>uiFlags 0: GDI objects, 1: USER objects.</summary>
		[DllImport("user32.dll")]
		private static extern int GetGuiResources(IntPtr hProcess,int uiFlags);

		private sealed class Breadcrumb {
			public string Text;
			public int ThreadId;
			public int Count;
			public DateTime DateTimeFirst;
			public DateTime DateTimeLast;

			public override string ToString() {
				return DateTimeFirst.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+" ["+ThreadId+"] "+Text
					+(Count==1 ? "" : " ("+Count.ToString(CultureInfo.InvariantCulture)+" times, the last at "+DateTimeLast.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+")");
			}
		}
		#endregion Helpers
	}
}
