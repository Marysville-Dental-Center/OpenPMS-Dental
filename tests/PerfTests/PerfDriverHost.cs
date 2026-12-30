// The measurement's side inside the program's own process (the startup hook's handler, ProbeProcess.StartInProgram): starts the main window
// (ProgramDriver), runs one step at a time as a click would run it, and records what the step did: each database command with the thread and
// the code that asked for it (MySqlConnector's own activities), each question whether an area goes to the OpenPMS API, each image file the
// program's File Monitor sees, the methods compiled, the bytes read from files and the time until the window is quiet.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using TestProbeHost;
using WindowChecksTests;
using WindowChecksTests.InProc;

namespace PerfTests {
	///<summary>One database command as the program saw it.</summary>
	internal class DbCall {
		internal string Kind;
		internal string Sql;
		internal bool IsUi;
		internal double Ms;
		internal string Callers;
	}

	///<summary>The handler: text in, text out. A result is a list of lines (ProbeText.JoinList).</summary>
	public static class PerfDriverHost {
		private static readonly ProgramDriver _programDriver=new ProgramDriver();
		private static readonly object _lock=new object();
		private static readonly List<DbCall> _listDbCalls=new List<DbCall>();
		private static readonly List<string> _listApi=new List<string>();
		private static readonly List<string> _listFiles=new List<string>();
		private static long _ticksLast;
		private static bool _isRecording;
		///<summary>Open windows of a step that a later step closes.</summary>
		private static IntPtr _hwndOpened;

		public static string Handle(string command,string[] arrayArgs) {
			switch(command) {
				case "Start":
					return Start(arrayArgs[0],arrayArgs[1]=="1",ProbeText.SplitList(arrayArgs[2]),arrayArgs[3]);
				case "Step":
					return Step(arrayArgs[0]);
				case "Stop":
					return _programDriver.Stop(60);
				default:
					throw new ArgumentException("Unknown command "+command);
			}
		}

		private static Ui UiCur {
			get { return _programDriver.UiCur; }
		}

		#region Recording
		private static void Note() {
			Interlocked.Exchange(ref _ticksLast,Stopwatch.GetTimestamp());
		}

		///<summary>ProgramDriver names the window's thread, so the start-up is told apart too.</summary>
		private static bool IsUiThread() {
			return Thread.CurrentThread.Name=="winchk UI";
		}

		private static void StartRecording(bool isRecording) {
			_isRecording=isRecording;
			ActivitySource.AddActivityListener(new ActivityListener {
				ShouldListenTo=(source) => source.Name=="MySqlConnector",
				Sample=(ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllData,
				ActivityStarted=(activity) => {
					Note();
					if(_isRecording) {
						activity.SetCustomProperty("callers",GetCallers(14));
						activity.SetCustomProperty("ui",IsUiThread());
					}
				},
				ActivityStopped=(activity) => {
					Note();
					if(!_isRecording) {
						return;
					}
					DbCall dbCall=new DbCall {
						Kind=activity.OperationName,
						Sql=(activity.GetTagItem("db.query.text")??activity.GetTagItem("db.statement"))?.ToString()??"",
						IsUi=activity.GetCustomProperty("ui") is bool isUi && isUi,
						Callers=activity.GetCustomProperty("callers") as string??"",
						Ms=activity.Duration.TotalMilliseconds,
					};
					lock(_lock) {
						_listDbCalls.Add(dbCall);
					}
				},
			});
			//No area is served: the program keeps to its own code, and each question is one place a routed area would call the API.
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=(apiArea) => {
				if(_isRecording) {
					string line=apiArea+"\t"+(IsUiThread() ? "ui" : "other")+"\t"+GetCallers(4);
					lock(_lock) {
						_listApi.Add(line);
					}
				}
				return false;
			};
			if(isRecording) {
				FileMonitor.EntryCaptured+=(entry) => {
					Note();
					string line=entry.Action+"\t"+(IsUiThread() ? "ui" : "other")+"\t"+entry.Bytes+"\t"+entry.DurationMs.ToString("0.0",CultureInfo.InvariantCulture)
						+"\t"+entry.Path+"\t"+entry.Result.Replace('\t',' ')+"\t"+GetCallers(6);
					lock(_lock) {
						_listFiles.Add(line);
					}
				};
			}
		}

		private static readonly HashSet<string> _hashSetPlumbing=new HashSet<string> { "DataConnection","DataCore","Db","DbHelper","QueryMonitor","Monitor","DataAction",
			"FileMonitorScope","FileMonitor","ApiRouting","PerfDriverHost","ProgramDriver" };

		///<summary>The program's own methods on the stack, innermost first, with file and line, without the data layer's.</summary>
		private static string GetCallers(int countMax) {
			List<string> listFrames=new List<string>();
			foreach(StackFrame stackFrame in new StackTrace(2,true).GetFrames()) {
				MethodBase methodBase=stackFrame.GetMethod();
				Type type=methodBase?.DeclaringType;
				string assembly=type?.Assembly.GetName().Name??"";
				if(assembly!="OpenPmsDental" && assembly!="OpenPmsDentalBusiness" && assembly!="WpfControlsOD" && assembly!="CodeBase" && assembly!="DataConnectionBase") {
					continue;
				}
				string typeName=type.Name;
				if(typeName.StartsWith("<",StringComparison.Ordinal) && type.DeclaringType!=null) {
					typeName=type.DeclaringType.Name+"."+typeName;
				}
				if(assembly=="DataConnectionBase" || _hashSetPlumbing.Contains(typeName.Split('.')[0])) {
					continue;
				}
				string file=Path.GetFileName(stackFrame.GetFileName()??"");
				listFrames.Add(typeName+"."+methodBase.Name+(file=="" ? "" : "("+file+":"+stackFrame.GetFileLineNumber()+")"));
				if(listFrames.Count==countMax) {
					break;
				}
			}
			return string.Join(" < ",listFrames);
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct IO_COUNTERS {
			internal ulong ReadOperationCount;
			internal ulong WriteOperationCount;
			internal ulong OtherOperationCount;
			internal ulong ReadTransferCount;
			internal ulong WriteTransferCount;
			internal ulong OtherTransferCount;
		}

		[DllImport("kernel32.dll",SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetProcessIoCounters(IntPtr hProcess,out IO_COUNTERS ioCounters);

		[DllImport("user32.dll",SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RedrawWindow(IntPtr hWnd,IntPtr lprcUpdate,IntPtr hrgnUpdate,uint flags);
		private const uint RDW_ALLCHILDREN=0x80;
		private const uint RDW_UPDATENOW=0x100;

		///<summary>The process's counters at a moment.</summary>
		private class Snapshot {
			private readonly IO_COUNTERS _ioCounters;
			private readonly long _countMethods=JitInfo.GetCompiledMethodCount();
			private readonly double _msJit=JitInfo.GetCompilationTime().TotalMilliseconds;
			private readonly int _countAssemblies=AppDomain.CurrentDomain.GetAssemblies().Length;
			private readonly long _bytesAllocated=GC.GetTotalAllocatedBytes();
			private readonly double _msCpu;

			internal Snapshot() {
				using Process process=Process.GetCurrentProcess();
				_msCpu=process.TotalProcessorTime.TotalMilliseconds;
				if(!GetProcessIoCounters(process.Handle,out _ioCounters)) {
					throw new System.ComponentModel.Win32Exception();
				}
			}

			internal List<string> GetLinesSince(Snapshot snapshotBefore) {
				return new List<string> {
					"cpuMs="+F(_msCpu-snapshotBefore._msCpu),
					"jitMethods="+(_countMethods-snapshotBefore._countMethods),
					"jitMs="+F(_msJit-snapshotBefore._msJit),
					"assemblies="+(_countAssemblies-snapshotBefore._countAssemblies),
					"allocatedMB="+F((_bytesAllocated-snapshotBefore._bytesAllocated)/1048576.0),
					"fileReads="+(_ioCounters.ReadOperationCount-snapshotBefore._ioCounters.ReadOperationCount),
					"fileReadMB="+F((_ioCounters.ReadTransferCount-snapshotBefore._ioCounters.ReadTransferCount)/1048576.0),
					"fileWriteMB="+F((_ioCounters.WriteTransferCount-snapshotBefore._ioCounters.WriteTransferCount)/1048576.0),
				};
			}
		}

		private static string F(double value) {
			return value.ToString("0.0",CultureInfo.InvariantCulture);
		}

		private static void Clear() {
			lock(_lock) {
				_listDbCalls.Clear();
				_listApi.Clear();
				_listFiles.Clear();
			}
		}

		private static List<string> TakeRecords() {
			lock(_lock) {
				List<string> listLines=_listDbCalls.Select(x => "db\t"+x.Kind+"\t"+(x.IsUi ? "ui" : "other")+"\t"+F(x.Ms)+"\t"+x.Callers+"\t"
					+x.Sql.Replace("\r"," ").Replace("\n"," ").Replace("\t"," ")).ToList();
				listLines.AddRange(_listApi.Select(x => "api\t"+x));
				listLines.AddRange(_listFiles.Select(x => "file\t"+x));
				return listLines;
			}
		}

		///<summary>Waits until the window has painted and no database command or image file came for msQuiet; returns when the last thing happened,
		///in ms from ticksStart.</summary>
		private static double Settle(long ticksStart,int msQuiet=500) {
			double msUiIdle=0;
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(stopwatch.Elapsed.TotalSeconds<120) {
				long ticksLast=Interlocked.Read(ref _ticksLast);
				double msBusy=UiCur.Invoke(() => {
					long ticks=Stopwatch.GetTimestamp();
					RedrawWindow(UiCur.FormMain.Handle,IntPtr.Zero,IntPtr.Zero,RDW_UPDATENOW|RDW_ALLCHILDREN);
					Dispatcher.CurrentDispatcher.Invoke(() => { },DispatcherPriority.ContextIdle);
					return Stopwatch.GetElapsedTime(ticks).TotalMilliseconds;
				});
				if(UiCur.Invoke(() => PerfSteps.IsLoadingPictures())) {//unpacked in the background: no command and no file until it is there
					Note();
				}
				if(msUiIdle==0 || msBusy>15) {
					msUiIdle=Stopwatch.GetElapsedTime(ticksStart).TotalMilliseconds;
				}
				if(Stopwatch.GetElapsedTime(ticksLast).TotalMilliseconds>msQuiet && Stopwatch.GetElapsedTime(ticksStart).TotalMilliseconds-msUiIdle>msQuiet/2) {
					double msLast=Math.Max(0,(ticksLast-ticksStart)*1000.0/Stopwatch.Frequency);
					return Math.Max(msLast,msUiIdle);
				}
				Thread.Sleep(25);
			}
			return -1;
		}
		#endregion Recording

		private static string Start(string exePath,bool isRecording,string[] arrayProgramArgs,string argOfApi) {
			using Process process=Process.GetCurrentProcess();
			_programDriver.PatchProcessIdentity(exePath);
			StartRecording(isRecording);
			//The program with its database alone: nothing is read through the API, whatever the release reads so. PerfApiClient switches the lists on for itself.
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride=x => false;
			if(argOfApi!="") {//READS-L5: the lists come from a stand-in OpenPMS API
				PerfApiClient.Connect(argOfApi);
			}
			Snapshot snapshot=new Snapshot();
			long ticksStart=Stopwatch.GetTimestamp();
			string error=_programDriver.Start(arrayProgramArgs,180,new string[0]);
			if(error!="") {
				throw new InvalidOperationException("The program did not start: "+error+" "+string.Join("; ",_programDriver.GetExceptionsFrom(0)));
			}
			double msSettled=Settle(ticksStart,1500);
			//The program's two timers fire in the middle of any step; their work is measured in steps of its own.
			UiCur.Invoke(() => {
				InProcChecks.MainField<System.Windows.Forms.Timer>("timerSignals").Stop();
				InProcChecks.MainField<System.Windows.Forms.Timer>("timerTimeIndic").Stop();
			});
			if(isRecording) {
				FileMonitor.StartCapture(ImageStore.GetPreferredAtoZpath(),true);
			}
			List<string> listLines=new List<string> { "handlerMs="+F(msSettled),"settledMs="+F(msSettled) };
			listLines.AddRange(new Snapshot().GetLinesSince(snapshot));
			listLines.AddRange(TakeRecords());
			Clear();
			return ProbeText.JoinList(listLines);
		}

		///<summary>Runs one step (PerfSteps) and returns its counters and records.</summary>
		private static string Step(string name) {
			int countExceptions=_programDriver.CountExceptions;
			Clear();
			Snapshot snapshot=new Snapshot();
			long ticksStart=Stopwatch.GetTimestamp();
			Note();
			double msHandler=PerfSteps.Run(name,UiCur,ref _hwndOpened);
			double msSettled=Settle(ticksStart);
			List<string> listLines=new List<string> { "handlerMs="+F(msHandler),"settledMs="+F(msSettled) };
			listLines.AddRange(new Snapshot().GetLinesSince(snapshot));
			listLines.AddRange(TakeRecords());
			foreach(string exception in _programDriver.GetExceptionsFrom(countExceptions)) {
				listLines.Add("exception\t"+exception.Replace("\t"," ").Replace("\r"," ").Replace("\n"," "));
			}
			foreach(IntPtr hwnd in UiCur.GetWindows().Where(x => x!=_hwndOpened)) {
				listLines.Add("window\t"+UiCur.DescribeWindow(hwnd).Replace("\t"," ").Replace("\r"," ").Replace("\n"," "));
				UiCur.Close(hwnd);
			}
			Clear();
			return ProbeText.JoinList(listLines);
		}
	}
}
