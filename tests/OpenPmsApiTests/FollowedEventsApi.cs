// API-READS, piece G4 (docs/port-notes/READS-G4.md): a small API in memory for the events followed by number, and two clocks. It numbers changes, sends their events (also held back, twice, out of
// order, or not at all), says "up to N", goes on from a number, and can be cut. FakeEventsApi is the same through the real transport. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	///<summary>A clock that stands still until the test moves it; its timers go off on the way, one after the other, on the test's thread.</summary>
	internal sealed class TimersClock:TimeProvider {
		private readonly object _lock=new object();
		private readonly List<ManualTimer> _listTimers=new List<ManualTimer>();
		private DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,10,9,0,0,TimeSpan.Zero);

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp() {
			return GetUtcNow().UtcTicks;
		}

		public override DateTimeOffset GetUtcNow() {
			lock(_lock) {
				return _dateTimeNow;
			}
		}

		public void Advance(TimeSpan timeSpan) {
			DateTimeOffset dateTimeEnd=GetUtcNow()+timeSpan;
			while(true) {
				ManualTimer? manualTimer;
				lock(_lock) {
					manualTimer=_listTimers.Where(x => x.Due!=null && x.Due<=dateTimeEnd).OrderBy(x => x.Due).FirstOrDefault();
					_dateTimeNow=manualTimer==null ? dateTimeEnd : manualTimer.Due>_dateTimeNow ? manualTimer.Due!.Value : _dateTimeNow;
					if(manualTimer!=null) {
						manualTimer.Due=manualTimer.Period>TimeSpan.Zero ? _dateTimeNow+manualTimer.Period : (DateTimeOffset?)null;
					}
				}
				if(manualTimer==null) {
					return;
				}
				manualTimer.Callback(manualTimer.State);
			}
		}

		public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
			ManualTimer manualTimer=new ManualTimer(this,callback,state);
			lock(_lock) {
				_listTimers.Add(manualTimer);
			}
			manualTimer.Change(dueTime,period);
			return manualTimer;
		}

		private sealed class ManualTimer:ITimer {
			private readonly TimersClock _timersClock;
			public readonly TimerCallback Callback;
			public readonly object? State;
			public DateTimeOffset? Due;
			public TimeSpan Period;

			public ManualTimer(TimersClock timersClock,TimerCallback callback,object? state) {
				_timersClock=timersClock;
				Callback=callback;
				State=state;
			}

			public bool Change(TimeSpan dueTime,TimeSpan period) {
				lock(_timersClock._lock) {
					Due=dueTime==Timeout.InfiniteTimeSpan ? (DateTimeOffset?)null : _timersClock._dateTimeNow+dueTime;
					Period=period;
				}
				return true;
			}

			public void Dispose() {
				lock(_timersClock._lock) {
					_timersClock._listTimers.Remove(this);
				}
			}

			public System.Threading.Tasks.ValueTask DisposeAsync() {
				Dispose();
				return default;
			}
		}
	}

	///<summary>A clock that runs some times as fast as the real one, its timers too.</summary>
	internal sealed class QuickClock:TimeProvider {
		private readonly int _factor;
		private readonly DateTimeOffset _dateTimeStart=DateTimeOffset.UtcNow;
		private readonly long _timestampStart=TimeProvider.System.GetTimestamp();

		public QuickClock(int factor) {
			_factor=factor;
		}

		public override long GetTimestamp() {
			return (TimeProvider.System.GetTimestamp()-_timestampStart)*_factor;
		}

		public override DateTimeOffset GetUtcNow() {
			return _dateTimeStart+GetElapsedTime(0);
		}

		public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
			return new QuickTimer(TimeProvider.System.CreateTimer(callback,state,Scale(dueTime),Scale(period)),this);
		}

		private TimeSpan Scale(TimeSpan timeSpan) {
			return timeSpan<=TimeSpan.Zero ? timeSpan : TimeSpan.FromMilliseconds(Math.Ceiling(timeSpan.TotalMilliseconds/_factor));
		}

		private sealed class QuickTimer:ITimer {
			private readonly ITimer _timer;
			private readonly QuickClock _quickClock;

			public QuickTimer(ITimer timer,QuickClock quickClock) {
				_timer=timer;
				_quickClock=quickClock;
			}

			public bool Change(TimeSpan dueTime,TimeSpan period) {
				return _timer.Change(_quickClock.Scale(dueTime),_quickClock.Scale(period));
			}

			public void Dispose() {
				_timer.Dispose();
			}

			public System.Threading.Tasks.ValueTask DisposeAsync() {
				return _timer.DisposeAsync();
			}
		}
	}

	internal sealed class FollowedEventsApi {
		public sealed class Opened {
			public ApiEventStreamRequest Request=new ApiEventStreamRequest();
			public Pipe Pipe=new Pipe();
			public long Timestamp;
		}

		private readonly object _lock=new object();
		private readonly TimeProvider _timeProvider;
		private readonly List<Opened> _listOpened=new List<Opened>();
		private readonly List<(long num,string text)> _listEvents=new List<(long num,string text)>();
		private bool _isMute;
		public string Series="s1";
		///<summary>The number of the last change.</summary>
		public long Num;
		///<summary>While true an attempt to open fails, as when the API can't be reached.</summary>
		public bool IsAway;
		///<summary>While true a stream that opens says nothing of "up to N".</summary>
		public bool IsWithoutPosition;

		public FollowedEventsApi(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		public List<Opened> GetOpened() {
			lock(_lock) {
				return _listOpened.ToList();
			}
		}

		///<summary>As the API: "up to N" first, then the events above the number to go on from.</summary>
		public System.Threading.Tasks.Task<ApiEventConnection> OpenAsync(ApiEventStreamRequest apiEventStreamRequest,CancellationToken cancellationToken) {
			lock(_lock) {
				if(IsAway) {
					throw new HttpRequestException("Away.");
				}
				_isMute=false;
				Opened opened=new Opened { Request=apiEventStreamRequest,Timestamp=_timeProvider.GetTimestamp() };
				_listOpened.Add(opened);
				if(apiEventStreamRequest.IsPosition && !IsWithoutPosition) {
					bool isKnown=apiEventStreamRequest.LastEventId!="" && apiEventStreamRequest.Series==Series;
					if(apiEventStreamRequest.LastEventId!="" && !isKnown) {
						Send("event: reset\ndata: {}\n\n");
					}
					if(isKnown) {
						long numLast=long.Parse(apiEventStreamRequest.LastEventId);
						_listEvents.Where(x => x.num>numLast).ToList().ForEach(x => Send(x.text));
					}
					SendPosition();
				}
				return Task.FromResult(new ApiEventConnection(new HttpResponseMessage(),opened.Pipe.Reader.AsStream(),apiEventStreamRequest.ReadTimeout,_timeProvider));
			}
		}

		///<summary>A change with its event. isSent false: the event is lost on the way, or late (SendAgain).</summary>
		public long Change(string type,long? patNum=null,DateTime[]? days=null,string[]? types=null,long? clinicNum=null,bool isSent=true) {
			lock(_lock) {
				long num=++Num;
				Dictionary<string,object?> dict=new Dictionary<string,object?> { ["EventNum"]=num,["Type"]=type,["PatNum"]=patNum,["ClinicNum"]=clinicNum,["ServerDateTime"]=_timeProvider.GetUtcNow() };
				if(days!=null) {
					dict["Days"]=days.Select(x => x.ToString("yyyy-MM-dd")).ToArray();
				}
				if(types!=null) {
					dict["Types"]=types;
				}
				_listEvents.Add((num,"id: "+num+"\nevent: "+type+"\ndata: "+JsonSerializer.Serialize(dict)+"\n\n"));
				if(isSent) {
					SendAgain(num);
				}
				return num;
			}
		}

		public void SendAgain(long num) {
			lock(_lock) {
				Send(_listEvents.First(x => x.num==num).text);
			}
		}

		public void SendPosition(long? num=null) {
			lock(_lock) {
				Send("id: "+(num??Num)+"\nevent: position\ndata: "+JsonSerializer.Serialize(new Dictionary<string,object> { ["Series"]=Series,["EventNum"]=num??Num,["ServerDateTime"]=_timeProvider.GetUtcNow() })
					+"\n\n");
			}
		}

		public void SendReset() {
			Send("event: reset\ndata: {}\n\n");
		}

		///<summary>To the connection opened last, unless it was cut.</summary>
		public void Send(string text) {
			lock(_lock) {
				if(_isMute || _listOpened.Count==0) {
					return;
				}
				byte[] arrayBytes=Encoding.UTF8.GetBytes(text);
				PipeWriter pipeWriter=_listOpened.Last().Pipe.Writer;
				arrayBytes.CopyTo(pipeWriter.GetMemory(arrayBytes.Length));
				pipeWriter.Advance(arrayBytes.Length);
				_=pipeWriter.FlushAsync();
			}
		}

		///<summary>The cable is out: nothing arrives, and nobody is told.</summary>
		public void Cut() {
			lock(_lock) {
				_isMute=true;
				IsAway=true;
			}
		}

		///<summary>The connection ends, with an error or as the API ends it.</summary>
		public void End(bool isError) {
			lock(_lock) {
				_listOpened.Last().Pipe.Writer.Complete(isError ? new IOException("Dropped.") : null);
				_isMute=true;
			}
		}

		///<summary>The database was restored: the numbers begin again below the last, under another name.</summary>
		public void Restore(string series,long num) {
			lock(_lock) {
				Series=series;
				Num=num;
				_listEvents.Clear();
			}
		}
	}
}
