// MA-ROUTE-PAT (docs/specs/api-patients.md, section 7, "On a timer or without a click"): saves nobody clicked for (a note when the program loses the focus, an
// orthodontic chart's lock given back) on their way to the OpenPMS API, so that no window waits for the answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>Runs saves one after the other, in the order they were given, on a background thread. A save that fails is logged and its caller told; it is not tried
	///again here. Thread-safe.</summary>
	public sealed class BackgroundSaves {
		private readonly object _lock=new object();
		private readonly Queue<(Action actionSave,Action? actionNotSaved)> _queue=new Queue<(Action,Action?)>();
		private readonly Action<Action> _actionStartWorker;
		private bool _isRunning;

		///<summary>The program's one queue.</summary>
		public static BackgroundSaves Shared { get; }=new BackgroundSaves();

		///<summary>actionStartWorker is for the tests (default: a thread-pool thread).</summary>
		public BackgroundSaves(Action<Action>? actionStartWorker=null) {
			_actionStartWorker=actionStartWorker??(action => System.Threading.Tasks.Task.Run(action));
		}

		///<summary>actionNotSaved runs on the background thread: a window that uses it goes to its own.</summary>
		public void Run(Action actionSave,Action? actionNotSaved=null) {
			lock(_lock) {
				_queue.Enqueue((actionSave,actionNotSaved));
				if(_isRunning) {
					return;
				}
				_isRunning=true;
			}
			_actionStartWorker(Work);
		}

		///<summary>Whether something waits or runs: a save made now must go after it.</summary>
		public bool IsBusy() {
			lock(_lock) {
				return _isRunning;
			}
		}

		///<summary>The program closes: waits for what is under way, at most this long.</summary>
		public void WaitForClosing(TimeSpan timeSpanMax) {
			DateTime dateTimeEnd=DateTime.UtcNow+timeSpanMax;
			lock(_lock) {
				while(_isRunning) {
					TimeSpan timeSpanLeft=dateTimeEnd-DateTime.UtcNow;
					if(timeSpanLeft<=TimeSpan.Zero || !Monitor.Wait(_lock,timeSpanLeft)) {
						return;
					}
				}
			}
		}

		private void Work() {
			while(true) {
				Action actionSave;
				Action? actionNotSaved;
				lock(_lock) {
					if(_queue.Count==0) {
						_isRunning=false;
						Monitor.PulseAll(_lock);
						return;
					}
					(actionSave,actionNotSaved)=_queue.Dequeue();
				}
				try {
					actionSave();
					continue;
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-PAT: not saved in the background: "+ex.ToLogLine());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("MA-ROUTE-PAT: not saved in the background: "+ex.GetType().Name);
				}
				try {
					actionNotSaved?.Invoke();
				}
				catch(InvalidOperationException ex) {//its window was closed meanwhile
					ApiLog.Write("MA-ROUTE-PAT: nobody was told of a save that failed: "+ex.GetType().Name);
				}
			}
		}
	}
}
