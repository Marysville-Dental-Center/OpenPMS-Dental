// TYPED-TEXT (docs/port-notes/TYPED-TEXT.md): how long a whole log-off waits for an OpenPMS API that takes requests and never answers. Each save waited its own 30 seconds, one after the other, and the
// user stayed signed in for as long.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One limit for all calls of a log-off together. Only waiting that ends without an answer counts: calls that are answered cost nothing of it, however many windows there are to save. Once
	///it is used up nothing more is sent, and each save fails at once as with the API away: what was typed is kept for its user as ever. For the calls of the windows' thread and of what these start; a claim
	///that another thread is sending meanwhile keeps its time.</summary>
	public sealed class ApiWaitLimit:IDisposable {
		///<summary>With 3 seconds for the audit trail's lines (OfLines) and the 3 of the sign-out (ApiSession.SignOutTimeout) about 15. Not a setting: it only counts while the server answers nobody, and staff have nothing to decide there.</summary>
		public static readonly TimeSpan LogOff=TimeSpan.FromSeconds(9);
		///<summary>With less than this left nothing is sent any more: a save that is cut off so soon may have been done, and one that never went out was not saved, which its user can be told.</summary>
		public static readonly TimeSpan LeastToSend=TimeSpan.FromSeconds(3);
		///<summary>For the audit trail's lines that still wait, beside the limit: nobody can enter them again.</summary>
		public static readonly TimeSpan OfLines=TimeSpan.FromSeconds(3);
		private static readonly AsyncLocal<ApiWaitLimit?> _asyncLocal=new AsyncLocal<ApiWaitLimit?>();
		///<summary>For what goes on in the windows' thread by itself: the code after a window that the log-off closed.</summary>
		private static volatile ApiWaitLimit? _apiWaitLimitOfWindows;
		private readonly TimeProvider _timeProvider;
		private readonly int _managedThreadIdWindows;
		private readonly ApiWaitLimit? _apiWaitLimitBefore;
		private readonly object _lock=new object();
		private TimeSpan _timeSpanLeft;
		private volatile bool _isOver;

		private ApiWaitLimit(TimeSpan timeSpanMax,int managedThreadIdWindows,TimeProvider timeProvider) {
			_timeSpanLeft=timeSpanMax;
			_managedThreadIdWindows=managedThreadIdWindows;
			_timeProvider=timeProvider;
			_apiWaitLimitBefore=_asyncLocal.Value;
		}

		///<summary>From here on until it is disposed or ended (EndCurrent). managedThreadIdWindows: the thread of the program's windows.</summary>
		public static ApiWaitLimit Begin(TimeSpan timeSpanMax,int managedThreadIdWindows,TimeProvider? timeProvider=null) {
			ApiWaitLimit apiWaitLimit=new ApiWaitLimit(timeSpanMax,managedThreadIdWindows,timeProvider??TimeProvider.System);
			_asyncLocal.Value=apiWaitLimit;
			_apiWaitLimitOfWindows=apiWaitLimit;
			return apiWaitLimit;
		}

		private static ApiWaitLimit? Current {
			get {
				ApiWaitLimit? apiWaitLimit=_asyncLocal.Value;
				if(apiWaitLimit!=null && !apiWaitLimit._isOver) {
					return apiWaitLimit;
				}
				apiWaitLimit=_apiWaitLimitOfWindows;
				return apiWaitLimit!=null && !apiWaitLimit._isOver && apiWaitLimit._managedThreadIdWindows==Environment.CurrentManagedThreadId ? apiWaitLimit : null;
			}
		}

		///<summary>Before the log-on window, which the log-off itself shows: the next user's calls have their own time.</summary>
		public static void EndCurrent() {
			Current?.End();
		}

		private void End() {
			_isOver=true;
			if(_apiWaitLimitOfWindows==this) {
				_apiWaitLimitOfWindows=null;
			}
		}

		public void Dispose() {
			End();
			_asyncLocal.Value=_apiWaitLimitBefore;
		}

		private TimeSpan GetLeft() {
			lock(_lock) {
				return _timeSpanLeft;
			}
		}

		private void Take(TimeSpan timeSpanWaited) {
			lock(_lock) {
				if(_timeSpanLeft==TimeSpan.Zero) {
					return;
				}
				_timeSpanLeft-=timeSpanWaited;
				if(_timeSpanLeft>TimeSpan.Zero) {
					return;
				}
				_timeSpanLeft=TimeSpan.Zero;
			}
			ApiLog.Write("The log-off has waited long enough for the OpenPMS API: it asks nothing more.");
		}

		///<summary>Whether a log-off's limit holds here.</summary>
		public static bool IsHeld => Current!=null;

		///<summary>timeSpan, or what is left of the log-off's time when that is less.</summary>
		public static TimeSpan Cap(TimeSpan timeSpan) {
			TimeSpan? timeSpanLeft=Current?.GetLeft();
			return timeSpanLeft<timeSpan ? timeSpanLeft.Value : timeSpan;
		}

		///<summary>For a wait for what other threads are sending. func gets how long it may wait; when it takes all of that, it counts.</summary>
		public static T Wait<T>(TimeSpan timeSpanMax,Func<TimeSpan,T> func) {
			ApiWaitLimit? apiWaitLimit=Current;
			if(apiWaitLimit==null) {
				return func(timeSpanMax);
			}
			TimeSpan timeSpan=Cap(timeSpanMax);
			long timestamp=apiWaitLimit._timeProvider.GetTimestamp();
			try {
				return func(timeSpan);
			}
			finally {
				TimeSpan timeSpanWaited=apiWaitLimit._timeProvider.GetElapsedTime(timestamp);
				if(timeSpanWaited>=timeSpan-TimeSpan.FromMilliseconds(50)) {//a wait can end a moment early
					apiWaitLimit.Take(timeSpanWaited);
				}
			}
		}

		public static void Wait(TimeSpan timeSpanMax,Action<TimeSpan> action) {
			Wait(timeSpanMax,x => {
				action(x);
				return true;
			});
		}

		///<summary>A call of the session (ApiSession.SendInSession). Throws ApiUnavailableException without sending when the time is used up.</summary>
		internal static async ValueTask<T> Send<T>(ApiCall apiCall,Func<ValueTask<T>> funcSend) {
			ApiWaitLimit? apiWaitLimit=Current;
			if(apiWaitLimit==null) {
				return await funcSend().ConfigureAwait(false);
			}
			if(apiWaitLimit.GetLeft()<LeastToSend) {
				throw new ApiUnavailableException(apiCall.Operation.OperationId,ApiException.GetNotAvailableText());//it never went out
			}
			TimeSpan? timeSpanOfCall=apiCall.Timeout;
			apiCall.Timeout=Cap(timeSpanOfCall??ApiTransport.DefaultTimeout);
			long timestamp=apiWaitLimit._timeProvider.GetTimestamp();
			try {
				return await funcSend().ConfigureAwait(false);
			}
			catch(ApiUnavailableException) {
				apiWaitLimit.Take(apiWaitLimit._timeProvider.GetElapsedTime(timestamp));
				throw;
			}
			finally {
				apiCall.Timeout=timeSpanOfCall;//the same call can be sent again after the log-off was stopped
			}
		}
	}
}
