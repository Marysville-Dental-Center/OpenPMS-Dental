// CLICKS (docs/port-notes/CLICKS.md): one click asks the OpenPMS API for the same plain row once, however many methods on its way read it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>The plain answers that a window's thread got while it works on one click, and no longer: all are forgotten as soon as the thread takes its next message (the click has ended, or a window or a
	///message has opened), with anything that this program changes on whichever thread and way (ProgramWrites), with any event that the API tells (NoteEvent), and when the thread has done something else than wait for the API's answers for MS_MAX.
	///So what others change shows with the next click, as it did. Each window's thread has its own; a thread without a window asks each time. Every caller gets rows of its own, made from the answer anew.</summary>
	public sealed class ApiClickMemory {
		///<summary>For work that keeps the window's thread longer than a click, such as a wait for something that another program does. The wait for the API's own answers does not count (NoteAnswered): a click that asks much
		///would else forget in the middle and ask the same again, and the slower the answers, the more often.</summary>
		public const int MS_MAX=2000;
		private static readonly ThreadLocal<ApiClickMemory> _threadLocal=new ThreadLocal<ApiClickMemory>(() => new ApiClickMemory());
		private readonly Dictionary<string,JsonObject> _dictAnswers=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private ApiSession? _apiSession;
		private long _writesSeen;
		private long _eventsSeen;
		private long _timestampFirst;
		///<summary>How long the thread has waited for answers since _timestampFirst, in ticks of Stopwatch.</summary>
		private long _ticksWaited;
		private static long _countEvents;

		private ApiClickMemory() {
		}

		///<summary>The answer to a plain read, which the caller only reads. Throws ApiException as ApiSession.Send; a failure is not remembered.</summary>
		public static JsonObject Send(ApiSession apiSession,ApiCall apiCall) {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			bool isWindow=synchronizationContext is WindowsFormsSynchronizationContext || synchronizationContext is DispatcherSynchronizationContext;
			if(!isWindow || apiCall.Operation.Method!="GET" || apiCall.IsBackground || apiCall.IsReread || apiCall.IsAnswerSecret || apiCall.Operation.IsAnswerSecret) {
				return apiSession.Send<JsonObject>(apiCall).Value!;
			}
			return _threadLocal.Value!.SendOnce(synchronizationContext!,apiSession,apiCall);
		}

		///<summary>The API told that something changed, or that events were lost: what was read before may be old. On the stream's thread.</summary>
		public static void NoteEvent() {
			Interlocked.Increment(ref _countEvents);
		}

		///<summary>This thread asked the API at that moment (Stopwatch.GetTimestamp) and has its answer now.</summary>
		internal static void NoteAnswered(long timestampAsked) {
			if(_threadLocal.IsValueCreated) {
				_threadLocal.Value!._ticksWaited+=Stopwatch.GetTimestamp()-timestampAsked;
			}
		}

		private bool IsOld(ApiSession apiSession,long writes,long events) {
			return writes!=_writesSeen || events!=_eventsSeen || !ReferenceEquals(apiSession,_apiSession)
				|| (Stopwatch.GetTimestamp()-_timestampFirst-_ticksWaited)*1000.0/Stopwatch.Frequency>MS_MAX;
		}

		private JsonObject SendOnce(SynchronizationContext synchronizationContext,ApiSession apiSession,ApiCall apiCall) {
			long writes=ProgramWrites.Count;
			long events=Interlocked.Read(ref _countEvents);
			if(_dictAnswers.Count>0 && IsOld(apiSession,writes,events)) {
				_dictAnswers.Clear();
			}
			string key=GetKey(apiCall);
			if(_dictAnswers.TryGetValue(key,out JsonObject? jsonObject)) {
				return jsonObject;
			}
			if(_dictAnswers.Count==0) {
				_timestampFirst=Stopwatch.GetTimestamp();//before the question: the answer is as old as that
				_ticksWaited=0;
			}
			jsonObject=apiSession.Send<JsonObject>(apiCall).Value!;
			if(writes!=ProgramWrites.Count || events!=Interlocked.Read(ref _countEvents)) {
				return jsonObject;//changed meanwhile
			}
			if(_dictAnswers.Count==0) {
				_apiSession=apiSession;
				_writesSeen=writes;
				_eventsSeen=events;
				synchronizationContext.Post(_ => _dictAnswers.Clear(),null);
			}
			_dictAnswers[key]=jsonObject;
			return jsonObject;
		}

		private static string GetKey(ApiCall apiCall) {
			StringBuilder stringBuilder=new StringBuilder(apiCall.Operation.OperationId);
			foreach(KeyValuePair<string,long> pair in (apiCall.PathValues??new Dictionary<string,long>()).OrderBy(x => x.Key,StringComparer.Ordinal)) {
				stringBuilder.Append('\n').Append(pair.Key).Append('/').Append(pair.Value.ToString(CultureInfo.InvariantCulture));
			}
			foreach(KeyValuePair<string,string> pair in (apiCall.PathTexts??new Dictionary<string,string>()).OrderBy(x => x.Key,StringComparer.Ordinal)) {
				stringBuilder.Append('\n').Append(pair.Key).Append('/').Append(pair.Value);
			}
			foreach(KeyValuePair<string,string> pair in apiCall.Query??Array.Empty<KeyValuePair<string,string>>()) {
				stringBuilder.Append('\n').Append(pair.Key).Append('=').Append(pair.Value);
			}
			return stringBuilder.ToString();
		}
	}
}
