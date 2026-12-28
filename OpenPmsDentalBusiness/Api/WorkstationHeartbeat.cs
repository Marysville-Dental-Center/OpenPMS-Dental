// READS-L5 (docs/specs/api-reads.md, section 15.2; docs/port-notes/READS-G.md): the heartbeat of a program that reads through the OpenPMS API. It begins with the program, before anybody signs in,
// and its answer says whether the programs of this workstation were told to close: a program whose event stream is closed, as nobody is signed in or whoever is signed in is away, hears it nowhere else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One for the program's whole run. Sends on a background thread, one at a time.</summary>
	public sealed class WorkstationHeartbeat:IDisposable {
		public static readonly TimeSpan Interval=TimeSpan.FromMinutes(3);
		///<summary>During an update, when a program waits to start again or may be told to close; and after a heartbeat that failed.</summary>
		public static readonly TimeSpan IntervalShort=TimeSpan.FromSeconds(60);
		private readonly object _lock=new object();
		private readonly Func<ApiResponse<ComputerHeartbeat>> _funcSend;
		private readonly Func<long,bool> _funcIsOwnSession;
		private readonly Action<bool> _actionToldToClose;
		private readonly Action _actionSent;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly long _timestampStart;
		private readonly ITimer _timer;
		private bool _isSending;
		private bool _isTold;
		private bool _isDisposed;
		private bool _isUpdating;
		private long? _timestampSent;
		private TimeSpan _timeSpanBetween=TimeSpan.Zero;

		///<summary>funcSend: recordComputerHeartbeat. funcIsOwnSession: whether this program opened that session: on a remote desktop several programs have the same computer name. actionToldToClose(isAll):
		///once, on a background thread; isAll: every program of the workstation, else this one alone. actionSent: after each that was answered.</summary>
		public WorkstationHeartbeat(Func<ApiResponse<ComputerHeartbeat>> funcSend,Func<long,bool> funcIsOwnSession,Action<bool> actionToldToClose,Action actionSent,TimeProvider timeProvider,
			Action<string> actionLog)
		{
			_funcSend=funcSend;
			_funcIsOwnSession=funcIsOwnSession;
			_actionToldToClose=actionToldToClose;
			_actionSent=actionSent;
			_timeProvider=timeProvider;
			_actionLog=actionLog;
			_timestampStart=timeProvider.GetTimestamp();
			_timer=timeProvider.CreateTimer(x => Send(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
		}

		///<summary>The first one at once, in the background.</summary>
		public void Start() {
			lock(_lock) {
				if(!_isDisposed && _timestampSent==null) {
					_timer.Change(TimeSpan.Zero,Timeout.InfiniteTimeSpan);
				}
			}
		}

		///<summary>An update of the practice's database is under way (getProgramStatus): every minute until it is not.</summary>
		public bool IsUpdating {
			get {
				lock(_lock) {
					return _isUpdating;
				}
			}
			set {
				lock(_lock) {
					if(_isDisposed || _isUpdating==value) {
						return;
					}
					_isUpdating=value;
					if(_timestampSent!=null && !_isSending) {
						SetTimer(value ? IntervalShort : Interval);
					}
				}
			}
		}

		public void Dispose() {
			lock(_lock) {
				_isDisposed=true;
			}
			_timer.Dispose();
		}

		///<summary>Under the lock: the next one, interval after the last and never sooner than the API asks.</summary>
		private void SetTimer(TimeSpan interval) {
			TimeSpan timeSpan=(interval<_timeSpanBetween ? _timeSpanBetween : interval)-_timeProvider.GetElapsedTime(_timestampSent!.Value);
			_timer.Change(timeSpan>TimeSpan.Zero ? timeSpan : TimeSpan.Zero,Timeout.InfiniteTimeSpan);
		}

		private void Send() {
			lock(_lock) {
				if(_isDisposed || _isSending) {
					return;
				}
				_isSending=true;
				_timestampSent=_timeProvider.GetTimestamp();
			}
			bool isDone=false;
			bool? isToCloseAll=null;
			try {
				ApiResponse<ComputerHeartbeat> apiResponse=_funcSend();
				isDone=true;
				lock(_lock) {
					_timeSpanBetween=TimeSpan.FromSeconds(Math.Min(Math.Max(apiResponse.Value!.SecondsBetween??0,0),(int)Interval.TotalSeconds));
					if(!_isTold && !_isDisposed) {
						isToCloseAll=GetToldToClose(apiResponse.Value!,GetStart(apiResponse),_funcIsOwnSession);
						_isTold=isToCloseAll!=null;
					}
				}
			}
			catch(ApiException ex) {
				_actionLog("This workstation's heartbeat was not sent: "+ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//on a timer's thread, where it would end the program
				_actionLog("This workstation's heartbeat was not sent: "+ex.GetType().Name);
			}
			finally {
				lock(_lock) {
					_isSending=false;
					if(!_isDisposed) {
						SetTimer(isDone && !_isUpdating ? Interval : IntervalShort);
					}
				}
			}
			if(isToCloseAll!=null) {
				_actionLog("This program was told to close (heartbeat).");
				_actionToldToClose(isToCloseAll.Value);
			}
			else if(isDone) {
				_actionSent();
			}
		}

		///<summary>When this program started, by the API's clock.</summary>
		private DateTimeOffset GetStart(ApiResponse<ComputerHeartbeat> apiResponse) {
			return (apiResponse.Date??apiResponse.ReceivedAt)-_timeProvider.GetElapsedTime(_timestampStart);
		}

		///<summary>Told since dateTimeStart: true: all programs of this workstation; false: this one, by a session of its own; null: neither. One that was started again afterwards stays open.</summary>
		public static bool? GetToldToClose(ComputerHeartbeat computerHeartbeat,DateTimeOffset dateTimeStart,Func<long,bool> funcIsOwnSession) {
			if(computerHeartbeat.DateTimeShutdown!=null && computerHeartbeat.DateTimeShutdown.Value>=dateTimeStart) {
				return true;
			}
			return computerHeartbeat.SessionsToldToClose?.Any(x => x.DateTimeTold>=dateTimeStart && funcIsOwnSession(x.SessionNum))==true ? false : (bool?)null;
		}
	}
}
