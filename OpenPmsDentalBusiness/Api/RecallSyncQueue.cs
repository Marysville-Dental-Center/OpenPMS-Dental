// PERF-FIX (docs/specs/performance-fixes.md, 2.4): the recall syncs that follow the program's own writes, queued and run in the background
// instead of on the thread that made the write.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Which recall sync a write asks for: Synch is the API's synchRecalls (the one recall rule, which also sets the scheduled dates),
	///SynchScheduled its synchRecallsScheduled (the scheduled dates only).</summary>
	public enum RecallSyncKind {
		Synch,
		SynchScheduled,
	}

	///<summary>The process's queue of recall syncs (one instance, ApiConnection.RecallSyncs). One background worker runs the jobs in order. A job
	///not yet started absorbs a later request for the same patient (a Synch also sets the scheduled dates, so it absorbs a SynchScheduled, and a
	///waiting SynchScheduled becomes a Synch when one is asked for); a job that has started absorbs nothing, so every write is followed by a sync
	///that starts after it. Each job carries the sign-in it was asked in, and EndSignIn lets the sign-in's jobs finish before its session ends.
	///Thread-safe.</summary>
	public sealed class RecallSyncQueue {
		///<summary>The longest EndSignIn waits for the sign-in's jobs: one call's time limit. With the API failing every job is refused at once
		///(ApiFailFast), so the wait is that short only when the API answers slowly.</summary>
		public static readonly TimeSpan EndSignInLimit=ApiTransport.DefaultTimeout;

		private sealed class Job {
			public long PatNum;
			public RecallSyncKind RecallSyncKind;
			public long GenerationSignIn;
			public readonly System.Threading.Tasks.TaskCompletionSource TaskCompletionSource=
				new System.Threading.Tasks.TaskCompletionSource(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
		}

		private readonly object _lock=new object();
		private readonly List<Job> _listPending=new List<Job>();
		private Job? _jobRunning;
		private bool _isWorkerRunning;
		private readonly Action<long,RecallSyncKind,long> _actionRun;
		private readonly Func<long> _funcGetGenerationSignIn;
		private readonly Action<string> _actionLog;
		private readonly Action<Action> _actionStartWorker;

		///<summary>Raised on the worker after a patient's job ran (done, or refused and logged): a window that shows the patient's recalls reads them
		///again, on its own UI thread.</summary>
		public event Action<long>? PatientSynched;

		///<summary>actionRun runs one job (patNum, kind, the sign-in it was asked in) and logs a refusal itself; funcGetGenerationSignIn says which
		///sign-in a request is asked in. actionLog and actionStartWorker are for the tests (default: the API's log, and a thread-pool thread).</summary>
		public RecallSyncQueue(Action<long,RecallSyncKind,long> actionRun,Func<long> funcGetGenerationSignIn,Action<string>? actionLog=null,
			Action<Action>? actionStartWorker=null)
		{
			_actionRun=actionRun;
			_funcGetGenerationSignIn=funcGetGenerationSignIn;
			_actionLog=actionLog??ApiLog.Write;
			_actionStartWorker=actionStartWorker??(action => System.Threading.Tasks.Task.Run(action));
		}

		///<summary>Queues the patient's sync and returns at once. The task completes when the job that covers this request has run (it never faults:
		///a refusal is logged).</summary>
		public System.Threading.Tasks.Task Enqueue(long patNum,RecallSyncKind recallSyncKind) {
			long generationSignIn=_funcGetGenerationSignIn();
			Job job;
			bool isStarting=false;
			lock(_lock) {
				Job? jobPending=_listPending.FirstOrDefault(x => x.PatNum==patNum && x.GenerationSignIn==generationSignIn);
				if(jobPending!=null) {
					if(recallSyncKind==RecallSyncKind.Synch) {
						jobPending.RecallSyncKind=RecallSyncKind.Synch;
					}
					return jobPending.TaskCompletionSource.Task;
				}
				job=new Job { PatNum=patNum,RecallSyncKind=recallSyncKind,GenerationSignIn=generationSignIn };
				_listPending.Add(job);
				if(!_isWorkerRunning) {
					_isWorkerRunning=true;
					isStarting=true;
				}
			}
			if(isStarting) {
				_actionStartWorker(RunWorker);
			}
			return job.TaskCompletionSource.Task;
		}

		///<summary>The jobs waiting and running, for the tests.</summary>
		public int CountQueued() {
			lock(_lock) {
				return _listPending.Count+(_jobRunning==null ? 0 : 1);
			}
		}

		///<summary>A task that completes when no job waits or runs and the windows were told of the last one, for the tests (never awaited by the program's UI thread).</summary>
		public System.Threading.Tasks.Task WhenIdleAsync() {
			return System.Threading.Tasks.Task.Run(() => {
				lock(_lock) {
					while(_listPending.Count>0 || _isWorkerRunning) {//it still runs while it raises PatientSynched
						Monitor.Wait(_lock);
					}
				}
			});
		}

		private void RunWorker() {
			while(true) {
				Job job;
				lock(_lock) {
					if(_listPending.Count==0) {
						_isWorkerRunning=false;
						Monitor.PulseAll(_lock);
						return;
					}
					job=_listPending[0];
					_listPending.RemoveAt(0);
					_jobRunning=job;
				}
				try {
					_actionRun(job.PatNum,job.RecallSyncKind,job.GenerationSignIn);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("SP-RECALL: the queued recall sync for patient "+job.PatNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.GetType().Name);
				}
				lock(_lock) {
					_jobRunning=null;
					Monitor.PulseAll(_lock);
				}
				job.TaskCompletionSource.TrySetResult();
				try {
					PatientSynched?.Invoke(job.PatNum);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("SP-RECALL: a window could not be told of patient "+job.PatNum.ToString(CultureInfo.InvariantCulture)+"'s recall sync: "
						+ex.GetType().Name);
				}
			}
		}

		///<summary>Log off, user switch, exit: before the sign-in's session ends. Waits while the worker runs the sign-in's jobs, at most limit; jobs
		///still waiting then are dropped and logged (patient numbers only), and their tasks complete. A job still running goes on in the background,
		///and fails once the session has ended (it never opens another, ApiConnection.GetSession(generation)). Never throws.</summary>
		public void EndSignIn(TimeSpan limit) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			List<Job> listUndone;
			lock(_lock) {
				while(_listPending.Count>0 || _jobRunning!=null) {
					TimeSpan timeSpanLeft=limit-stopwatch.Elapsed;
					if(timeSpanLeft<=TimeSpan.Zero) {
						break;
					}
					Monitor.Wait(_lock,timeSpanLeft);
				}
				listUndone=_listPending.ToList();
				_listPending.Clear();
			}
			foreach(Job job in listUndone) {
				job.TaskCompletionSource.TrySetResult();
			}
			if(listUndone.Count>0) {
				_actionLog("SP-RECALL: the recall syncs of patients "+string.Join(", ",listUndone.Select(x => x.PatNum.ToString(CultureInfo.InvariantCulture)))
					+" were not done before the sign-in ended; their recalls follow at their next change or the API's nightly Recall Sync.");
			}
		}
	}
}
