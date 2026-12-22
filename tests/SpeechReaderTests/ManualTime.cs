// A clock that stands still until a test moves it, with the timers that TimeProvider's users set on it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SpeechReaderTests {
	public class ManualTime:TimeProvider {
		private readonly object _lock=new object();
		private readonly List<ManualTimer> _listTimers=new List<ManualTimer>();
		private long _ticks;

		public override long TimestampFrequency {
			get {
				return TimeSpan.TicksPerSecond;
			}
		}

		public override long GetTimestamp() {
			return Interlocked.Read(ref _ticks);
		}

		public override DateTimeOffset GetUtcNow() {
			return new DateTimeOffset(2026,1,5,8,0,0,TimeSpan.Zero).AddTicks(GetTimestamp());
		}

		public void Advance(TimeSpan timeSpan) {
			List<ManualTimer> listTimersDue;
			lock(_lock) {
				_ticks+=timeSpan.Ticks;
				listTimersDue=_listTimers.FindAll(x => x.Due<=_ticks);
				_listTimers.RemoveAll(x => listTimersDue.Contains(x));
			}
			listTimersDue.ForEach(x => x.Fire());
		}

		public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
			ManualTimer manualTimer=new ManualTimer(this,callback,state);
			manualTimer.Change(dueTime,period);
			return manualTimer;
		}

		private class ManualTimer:ITimer {
			private readonly ManualTime _manualTime;
			private readonly TimerCallback _callback;
			private readonly object? _state;
			public long Due;

			public ManualTimer(ManualTime manualTime,TimerCallback callback,object? state) {
				_manualTime=manualTime;
				_callback=callback;
				_state=state;
			}

			public void Fire() {
				_callback(_state);
			}

			public bool Change(TimeSpan dueTime,TimeSpan period) {
				lock(_manualTime._lock) {
					_manualTime._listTimers.Remove(this);
					if(dueTime!=Timeout.InfiniteTimeSpan) {
						Due=_manualTime._ticks+dueTime.Ticks;
						_manualTime._listTimers.Add(this);
					}
				}
				return true;
			}

			public void Dispose() {
				Change(Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
			}

			public ValueTask DisposeAsync() {
				Dispose();
				return default;
			}
		}
	}
}
