// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): what a subscriber does with an event: read again, off the UI thread, one read at a
// time. An event while a read runs queues one more read (with the latest state), however many arrive; the result is applied through the
// subscriber's invoker (the window's UI thread) unless it was disposed (the window closed). Kept out of the windows so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api {
	using Task=System.Threading.Tasks.Task;

	///<summary>One subscriber's read again: Request(state) on any thread; funcRead(state) runs on the thread pool and returns what to apply, or null
	///(nothing: the read failed and was logged, the window keeps what it shows and Refresh says why); actionApply(state,result) runs through
	///actionInvoke.</summary>
	public sealed class ApiEventRefresh<TState,TResult>:IDisposable where TResult:class {
		private readonly object _lock=new object();
		private readonly Func<TState,TResult?> _funcRead;
		private readonly Action<TState,TResult> _actionApply;
		private readonly Action<Action> _actionInvoke;
		private readonly Action<string> _actionLog;
		private readonly string _name;
		private bool _isRunning;
		private bool _isQueued;
		private bool _isDisposed;
		private TState _statePending=default!;

		///<summary>name says whose reads these are, for the log (a window's or a retrieval's name, never data).</summary>
		public ApiEventRefresh(string name,Func<TState,TResult?> funcRead,Action<TState,TResult> actionApply,Action<Action>? actionInvoke=null,
			Action<string>? actionLog=null)
		{
			_name=name;
			_funcRead=funcRead;
			_actionApply=actionApply;
			_actionInvoke=actionInvoke??(x => x());
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>A read is running or queued.</summary>
		public bool IsBusy {
			get {
				lock(_lock) {
					return _isRunning;
				}
			}
		}

		///<summary>Asks for a read with state: started now, or queued after the one running (the latest state wins).</summary>
		public void Request(TState state) {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_statePending=state;
				if(_isRunning) {
					_isQueued=true;
					return;
				}
				_isRunning=true;
			}
			Task.Run(Run);
		}

		private void Run() {
			while(true) {
				TState state;
				lock(_lock) {
					state=_statePending;
					_isQueued=false;
				}
				TResult? result=null;
				try {
					result=_funcRead(state);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("Events: "+_name+" could not read again: "+ex.GetType().Name);
				}
				if(result!=null) {
					Apply(state,result);
				}
				lock(_lock) {
					if(_isQueued && !_isDisposed) {
						continue;
					}
					_isRunning=false;
					_isQueued=false;
					return;
				}
			}
		}

		private void Apply(TState state,TResult result) {
			try {
				_actionInvoke(() => {
					lock(_lock) {
						if(_isDisposed) {
							return;
						}
					}
					try {
						_actionApply(state,result);
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						_actionLog("Events: "+_name+" could not show what it read: "+ex.GetType().Name);
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				//The window closed meanwhile.
				_actionLog("Events: "+_name+" was closed before it showed what it read.");
			}
		}

		///<summary>Nothing more is read or applied (the window closed). A read running ends on its own.</summary>
		public void Dispose() {
			lock(_lock) {
				_isDisposed=true;
				_isQueued=false;
			}
		}
	}
}
