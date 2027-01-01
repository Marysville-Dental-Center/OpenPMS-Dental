// The lines of what was printed on their way to the OpenPMS API (docs/port-notes/PRINT-LOG.md, logPrinting): sent in the background, in order, and again with the same
// Idempotency-Key while the API cannot store them. Logs carry the kind and the numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>The process's queue (one instance, ApiConnection.PrintLogs, and one for the other lines of the audit trail, AuditTrailLines). Each line carries the sign-in it was printed in, and EndSignIn lets the sign-in's lines go before its
	///session ends. Thread-safe.</summary>
	public sealed class PrintLogQueue {
		///<summary>How long the API is asked again for one line: also from an evening without the server to the next morning. Not a setting: the API keeps an Idempotency-Key 24 hours, and staff have
		///nothing to decide here.</summary>
		private static readonly TimeSpan _timeToTry=TimeSpan.FromHours(23);
		private static readonly TimeSpan[] _arrayWaits=new[] { TimeSpan.FromSeconds(5),TimeSpan.FromSeconds(30),TimeSpan.FromMinutes(1) };

		private sealed class Line {
			public JsonObject Body=new JsonObject();
			public string IdempotencyKey="";
			public long GenerationSignIn;
			///<summary>Who was signed in. The API enters a line as the session's user, and the number of the sign-in alone does not tell the next user from one who logs off: it changes with the end of
			///the session, a moment before nobody is signed in.</summary>
			public long UserNum;
			public long TimestampPrinted;
			public int CountTries;
		}

		///<summary>The longest that the end of a sign-in waits for its lines.</summary>
		public static readonly TimeSpan EndSignInLimit=TimeSpan.FromSeconds(10);

		private readonly object _lock=new object();
		private readonly List<Line> _listLines=new List<Line>();
		private bool _isWorkerRunning;
		///<summary>The sign-in ends: no waiting between two tries, and no third.</summary>
		private bool _isEnding;
		private readonly Action<JsonObject,string,long> _actionSend;
		private readonly Func<long> _funcGetGenerationSignIn;
		private readonly Func<long> _funcGetUserNum;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly string _name;

		///<summary>actionSend sends one line (body, Idempotency-Key, the sign-in it was printed in) and throws ApiException when it is not stored. funcGetUserNum: who is signed in, 0 for nobody; null
		///for the program's own (Security.CurUserOfProgram: a line is made on one thread and sent on another).</summary>
		public PrintLogQueue(Action<JsonObject,string,long> actionSend,Func<long> funcGetGenerationSignIn,TimeProvider timeProvider,Action<string>? actionLog=null,string name="PRINT-LOG",
			Func<long>? funcGetUserNum=null)
		{
			_actionSend=actionSend;
			_funcGetGenerationSignIn=funcGetGenerationSignIn;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_name=name;
			_funcGetUserNum=funcGetUserNum??(() => Security.CurUserOfProgram?.UserNum??0);
		}

		///<summary>actionSend of the program's own queue.</summary>
		public static void Send(JsonObject body,string idempotencyKey,long generationSignIn) {
			SecurityCalls.SendApart(() => ApiConnection.GetSession(generationSignIn),new ApiCall(ApiOperations.LogPrinting) { Body=body,IdempotencyKey=idempotencyKey });
		}

		///<summary>Returns at once.</summary>
		public void Enqueue(JsonObject body) {
			Line line=new Line { Body=body,IdempotencyKey=Guid.NewGuid().ToString("N"),GenerationSignIn=_funcGetGenerationSignIn(),UserNum=_funcGetUserNum(),
				TimestampPrinted=_timeProvider.GetTimestamp() };
			lock(_lock) {
				_listLines.Add(line);
				if(_isWorkerRunning) {
					return;
				}
				_isWorkerRunning=true;
			}
			if(System.Threading.ExecutionContext.IsFlowSuppressed()) {
				System.Threading.Tasks.Task.Run(RunWorkerAsync);
				return;
			}
			using(System.Threading.ExecutionContext.SuppressFlow()) {//a line of the log-off itself does not take over its limit (ApiWaitLimit): EndSignIn waits for the lines, and no longer than it may
				System.Threading.Tasks.Task.Run(RunWorkerAsync);
			}
		}

		public int CountQueued() {
			lock(_lock) {
				return _listLines.Count;
			}
		}

		private async System.Threading.Tasks.Task RunWorkerAsync() {
			while(true) {
				Line line;
				lock(_lock) {
					if(_listLines.Count==0) {
						_isWorkerRunning=false;
						Monitor.PulseAll(_lock);
						return;
					}
					line=_listLines[0];
				}
				bool isDone=TrySend(line);
				TimeSpan timeSpanWait=_arrayWaits[Math.Min(Math.Max(line.CountTries,1),_arrayWaits.Length)-1];
				lock(_lock) {
					if(isDone || _isEnding) {
						if(!isDone) {
							LogLost(line,"the sign-in ended");
						}
						_listLines.Remove(line);
						Monitor.PulseAll(_lock);
						continue;
					}
				}
				await WaitAsync(timeSpanWait).ConfigureAwait(false);
			}
		}

		///<summary>In short steps, so that the end of a sign-in is not kept waiting.</summary>
		private async System.Threading.Tasks.Task WaitAsync(TimeSpan timeSpan) {
			for(int i=0;i<timeSpan.TotalSeconds;i++) {
				await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(1),_timeProvider).ConfigureAwait(false);
				lock(_lock) {
					if(_isEnding) {
						return;
					}
				}
			}
		}

		///<summary>True when nothing is left to do: stored, or refused for good.</summary>
		private bool TrySend(Line line) {
			line.CountTries++;
			if(line.GenerationSignIn!=_funcGetGenerationSignIn() || line.UserNum!=_funcGetUserNum()) {
				LogLost(line,"the sign-in ended");
				return true;
			}
			try {
				_actionSend(line.Body,line.IdempotencyKey,line.GenerationSignIn);
				return true;
			}
			catch(ApiException ex) when(!SecurityCalls.IsRefusedForGood(ex)) {
				if(_timeProvider.GetElapsedTime(line.TimestampPrinted)<_timeToTry) {
					return false;
				}
				LogLost(line,ex.ToLogLine());
			}
			catch(ApiException ex) {
				LogLost(line,ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				LogLost(line,ex.GetType().Name);
			}
			return true;
		}

		private void LogLost(Line line,string reason) {
			_actionLog(_name+": "+string.Join(" ",line.Body.Where(x => x.Key!="Name").Select(x => x.Key+"="+x.Value))+" is not in the audit trail: "+reason);
		}

		///<summary>Log off, user switch, exit: before the sign-in's session ends. Each line that waits is tried once more, for limit at most. Never throws.</summary>
		public void EndSignIn(TimeSpan limit) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			lock(_lock) {
				_isEnding=true;
				while(_listLines.Count>0) {
					TimeSpan timeSpanLeft=limit-stopwatch.Elapsed;
					if(timeSpanLeft<=TimeSpan.Zero) {
						break;
					}
					Monitor.Wait(_lock,timeSpanLeft);
				}
				foreach(Line line in _listLines) {
					LogLost(line,"the sign-in ended");
				}
				_listLines.Clear();
				_isEnding=false;
			}
		}
	}
}
