// READS-RD9 (docs/port-notes/READS-RD9.md, section 1): the server's time without a question for each look. Every answer of the OpenPMS API and every "up to N" of its event stream say it; between them it goes
// on by this computer's running time. Without the API the day of the date limits comes from the database in the same way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	public sealed class ApiServerClock {
		///<summary>A later answer that says an earlier time was longer on its way, and is passed over, unless what is known is older than this: then the server's clock may have been set.</summary>
		public static readonly TimeSpan AgeMax=TimeSpan.FromMinutes(10);
		private static readonly ConcurrentDictionary<Type,PropertyInfo?> _dictProperties=new ConcurrentDictionary<Type,PropertyInfo?>();
		private readonly object _lock=new object();
		private readonly TimeProvider _timeProvider;
		private (DateTimeOffset dateTime,long timestamp)? _known;
		///<summary>How far the server's clock was ahead of this computer's when it last said its time; kept by Forget. Null while it never did.</summary>
		private TimeSpan? _timeSpanAhead;

		public ApiServerClock(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>The server said this time in what has just arrived.</summary>
		public void Note(DateTimeOffset dateTimeServer) {
			lock(_lock) {
				long timestamp=_timeProvider.GetTimestamp();
				if(_known!=null) {
					TimeSpan timeSpanAge=_timeProvider.GetElapsedTime(_known.Value.timestamp,timestamp);
					if(timeSpanAge<AgeMax && dateTimeServer<_known.Value.dateTime+timeSpanAge) {
						return;
					}
				}
				_known=(dateTimeServer,timestamp);
				_timeSpanAhead=dateTimeServer-_timeProvider.GetUtcNow();
			}
		}

		///<summary>An answer: its Date header, to the second, and its ServerDateTime when it has one. A replayed answer says when it was first made, so only its header counts.</summary>
		public void NoteAnswer(DateTimeOffset? dateHeader,object? value,bool isReplayed) {
			if(dateHeader!=null) {
				Note(dateHeader.Value);
			}
			if(value==null || isReplayed) {
				return;
			}
			const string NAME="ServerDateTime";
			if(value is JsonObject jsonObject) {
				if(jsonObject[NAME] is JsonValue jsonValue && jsonValue.GetValueKind()==JsonValueKind.String && jsonValue.TryGetValue(out DateTimeOffset dateTimeOffset)) {
					Note(dateTimeOffset);
				}
				return;
			}
			PropertyInfo? propertyInfo=_dictProperties.GetOrAdd(value.GetType(),x => x.GetProperty(NAME) is PropertyInfo property && property.PropertyType==typeof(DateTimeOffset) ? property : null);
			if(propertyInfo!=null) {
				Note((DateTimeOffset)propertyInfo.GetValue(value)!);
			}
		}

		///<summary>The computer slept, and the running time may not have counted that: what comes next is taken as it is.</summary>
		public void Forget() {
			lock(_lock) {
				_known=null;
			}
		}

		///<summary>Null when the server has not said it, or not for longer than timeSpanAgeMax.</summary>
		public DateTimeOffset? GetNow(TimeSpan timeSpanAgeMax) {
			lock(_lock) {
				return _known==null || _timeProvider.GetElapsedTime(_known.Value.timestamp)>timeSpanAgeMax ? null : GetNow();
			}
		}

		///<summary>Null while the server has not said it.</summary>
		public DateTimeOffset? GetNow() {
			lock(_lock) {
				return _known==null ? (DateTimeOffset?)null : _known.Value.dateTime+_timeProvider.GetElapsedTime(_known.Value.timestamp);
			}
		}

		///<summary>As GetNow; after Forget, until the server says its time again, by this computer's clock and the last known difference between the two. Null while the server never said it.</summary>
		public DateTimeOffset? GetNowOrLikely() {
			lock(_lock) {
				return GetNow()??(_timeSpanAhead==null ? (DateTimeOffset?)null : _timeProvider.GetUtcNow()+_timeSpanAhead.Value);
			}
		}
	}

	///<summary>What MiscData.GetNowDateTime answers once the program reads through the OpenPMS API: the server's time, on the practice's clock. And the server's day, for the date limits, which are looked at many
	///times by one window.</summary>
	public static class ServerNow {
		///<summary>Without the API: the database's time, kept as if it were in UTC, for GetToday alone.</summary>
		private static readonly ApiServerClock _apiServerClockDatabase=new ApiServerClock(TimeProvider.System);
		///<summary>Tests only: this clock and this question for the database's time, also in a Debug build.</summary>
		public static (ApiServerClock apiServerClock,Func<DateTime> funcAsk)? OverrideDatabase { get; set; }
		///<summary>Tests only: this clock, and the service's status asked through this function; a Debug build has this computer's time else, as before.</summary>
		public static (ApiServerClock apiServerClock,Func<DateTimeOffset> funcAsk)? Override { get; set; }

		public static bool IsOn() {
			return Override!=null || (!ODBuild.IsDebug() && ApiRouting.IsReadOn());
		}

		///<summary>To the second, as the database says it. Asks the service (getProgramStatus, which needs nobody signed in) only while nothing was heard of it yet; throws ApiException when it does not answer
		///then.</summary>
		public static DateTime GetNow() {
			return ToSecond(GetClock().GetNow()??Ask());
		}

		///<summary>For what may not wait for an answer, or fail without one (a punch at the time clock, a date limit): after the computer slept the server's time by this computer's clock and their last known
		///difference. Asks as GetNow does only when the server never said its time to this program.</summary>
		public static DateTime GetNowWithoutAsking() {
			return ToSecond(GetClock().GetNowOrLikely()??Ask());
		}

		private static DateTime ToSecond(DateTimeOffset dateTimeOffset) {
			DateTime dateTime=PracticeClock.FromApi(dateTimeOffset);
			return dateTime.AddTicks(-(dateTime.Ticks%TimeSpan.TicksPerSecond));
		}

		///<summary>The server's date. Without the API the database is asked once and then again after ten minutes or when the computer slept (ApiServerClock.AgeMax, ComputerWoke), not for each look.</summary>
		public static DateTime GetToday() {
			if(IsOn()) {
				return GetNowWithoutAsking().Date;//looked at on the window's thread, also right after the computer slept. The API checks every date limit itself, by its own clock
			}
			if(OverrideDatabase==null && ODBuild.IsDebug()) {
				return MiscData.GetNowDateTime().Date;//this computer's time, which the tests move
			}
			ApiServerClock apiServerClock=OverrideDatabase?.apiServerClock??_apiServerClockDatabase;
			DateTimeOffset? dateTimeOffset=apiServerClock.GetNow(ApiServerClock.AgeMax);
			if(dateTimeOffset==null) {
				DateTime dateTime=OverrideDatabase==null ? MiscData.GetNowDateTime() : OverrideDatabase.Value.funcAsk();
				dateTimeOffset=new DateTimeOffset(DateTime.SpecifyKind(dateTime,DateTimeKind.Unspecified),TimeSpan.Zero);
				apiServerClock.Forget();
				apiServerClock.Note(dateTimeOffset.Value);
			}
			return dateTimeOffset.Value.Date;
		}

		///<summary>From the main window, when the computer slept.</summary>
		public static void ComputerWoke() {
			GetClock().Forget();
			(OverrideDatabase?.apiServerClock??_apiServerClockDatabase).Forget();
		}

		///<summary>For comparing clocks (EHR): asked now, with half of the time that the answer took. A service that says whole seconds is asked until the second changes.</summary>
		public static DateTime GetNowWithMilli() {
			DateTimeOffset? dateTimeFirst=null;
			while(true) {
				long timestamp=TimeProvider.System.GetTimestamp();
				DateTimeOffset dateTimeOffset=Ask();
				TimeSpan timeSpanHalf=TimeProvider.System.GetElapsedTime(timestamp)/2;
				if(dateTimeOffset.Millisecond!=0 || (dateTimeFirst!=null && dateTimeOffset!=dateTimeFirst.Value)) {
					return PracticeClock.FromApi(dateTimeOffset+timeSpanHalf);
				}
				dateTimeFirst=dateTimeOffset;
				Thread.Sleep(10);
			}
		}

		private static ApiServerClock GetClock() {
			return Override?.apiServerClock??ApiConnection.ServerClock;
		}

		private static DateTimeOffset Ask() {
			DateTimeOffset dateTimeOffset=Override!=null ? Override.Value.funcAsk()
				: ApiConnection.GetTransport().Send<SystemProgramStatus>(new ApiCall(ApiOperations.GetProgramStatus)).Value!.ServerDateTime;
			GetClock().Note(dateTimeOffset);
			return dateTimeOffset;
		}
	}
}
