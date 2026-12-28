// API-READS, piece L5 (docs/specs/api-reads.md, sections 4.4 and 15.2): what the main window tells the event stream (Windows woke, the user is there), and the one place that knows whether
// the stream is open and says so in words. Without a window, so it can be tested.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	using Task=System.Threading.Tasks.Task;

	///<summary>Beside the stream of one sign-in. Every method may be called from any thread, and none waits.</summary>
	public sealed class ApiStreamWatch:IDisposable {
		///<summary>A cut that is over sooner is told nobody: the stream is opened again at once, then each second.</summary>
		public static readonly TimeSpan TellAfter=TimeSpan.FromSeconds(5);
		///<summary>A mouse that moves sends a hundred messages a second; one of them is enough.</summary>
		public static readonly TimeSpan InputInterval=TimeSpan.FromSeconds(1);
		private readonly object _lock=new object();
		private readonly ApiEventStream _apiEventStream;
		private readonly TimeProvider _timeProvider;
		private readonly Action _actionLineChanged;
		private readonly ITimer _timer;
		private string _line="";
		///<summary>Since when the stream is not open while somebody uses the computer; null while it is, or need not be.</summary>
		private (DateTimeOffset dateTime,long timestamp)? _lost;
		private long? _timestampInput;
		private bool _isDisposed;

		///<summary>Whether this build reads any area's screens or lists through the API (READS-G6). False: the main window makes no watch, and nothing of this file runs.</summary>
		public static bool IsUsedInThisBuild => ApiRouting.AreasReadInThisBuild.Count>0;

		///<summary>actionLineChanged: Line is another one now; called on any thread, never under a lock.</summary>
		public ApiStreamWatch(ApiEventStream apiEventStream,TimeProvider timeProvider,Action actionLineChanged) {
			_apiEventStream=apiEventStream;
			_timeProvider=timeProvider;
			_actionLineChanged=actionLineChanged;
			_timer=timeProvider.CreateTimer(x => Look(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
			_apiEventStream.StateChanged+=ApiEventStream_StateChanged;
			Look();
		}

		///<summary>What staff read while the stream is not open; "" while it is, while nobody uses the computer (it is closed on purpose) and in the first seconds of a cut.</summary>
		public string Line {
			get {
				lock(_lock) {
					return _line;
				}
			}
		}

		///<summary>The same, shorter, for the line across the main window; whether Refresh shows the changes meanwhile: it does while only the stream is lost, and not once the session has ended.</summary>
		public (string Text,bool HasRefresh) Notice {
			get {
				lock(_lock) {
					if(_line=="" || _lost==null) {
						return (_line,false);
					}
					return (GetNoticeLost(_lost.Value.dateTime),true);
				}
			}
		}

		///<summary>For each key and each move of the mouse, on the window's thread.</summary>
		public void NoteInput() {
			long timestamp=_timeProvider.GetTimestamp();
			lock(_lock) {
				if(_isDisposed || (_timestampInput!=null && _timeProvider.GetElapsedTime(_timestampInput.Value,timestamp)<InputInterval)) {
					return;
				}
				_timestampInput=timestamp;
			}
			_apiEventStream.NoteInput();
		}

		///<summary>Windows woke. In the background: Windows tells it on the window's thread, and a dead connection is closed here.</summary>
		public void ComputerWoke() {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
			}
			Task.Run(() => _apiEventStream.ComputerWoke());
		}

		public void Dispose() {
			lock(_lock) {
				_isDisposed=true;
				_line="";
			}
			_apiEventStream.StateChanged-=ApiEventStream_StateChanged;
			_timer.Dispose();
		}

		private void ApiEventStream_StateChanged(ApiEventStreamState apiEventStreamState,string why) {
			Look();
		}

		private void Look() {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				string line=GetLine();
				if(line==_line) {
					return;
				}
				_line=line;
			}
			_actionLineChanged();
		}

		///<summary>Under the lock.</summary>
		private string GetLine() {
			ApiEventStreamState apiEventStreamState=_apiEventStream.State;
			string why=_apiEventStream.Why;
			if(apiEventStreamState==ApiEventStreamState.Off) {
				_lost=null;
				return why=="" ? "" : ApiSession.MessageEnded;//not started or stopped; or the session ended early, for good
			}
			if(apiEventStreamState==ApiEventStreamState.Connected || why==ApiEventStream.WhyInactive) {
				_lost=null;
				return "";
			}
			_lost??=(_timeProvider.GetLocalNow(),_timeProvider.GetTimestamp());
			TimeSpan timeSpanLeft=TellAfter-_timeProvider.GetElapsedTime(_lost.Value.timestamp);
			if(timeSpanLeft>TimeSpan.Zero) {
				_timer.Change(timeSpanLeft,Timeout.InfiniteTimeSpan);
				return "";
			}
			return GetLineLost(_lost.Value.dateTime);
		}

		public static string GetLineLost(DateTimeOffset dateTimeSince) {
			return "Since "+dateTimeSince.ToString("t",CultureInfo.CurrentCulture)+", changes made on other computers may not show by themselves. Open PMS is reconnecting; Refresh shows them.";
		}

		public static string GetNoticeLost(DateTimeOffset dateTimeSince) {
			return "Since "+dateTimeSince.ToString("t",CultureInfo.CurrentCulture)+", changes made on other computers may not show by themselves. Open PMS is reconnecting.";
		}
	}
}
