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
	///message has opened), with anything that this program changes on whichever thread and way (ProgramWrites), and after MS_MAX at the latest. So what others change shows with the next click, as it did. Each window's thread has its own; a thread
	///without a window asks each time. Every caller gets rows of its own, made from the answer anew.</summary>
	public sealed class ApiClickMemory {
		///<summary>For work that keeps the window's thread longer than a click, such as a wait for something that another program does.</summary>
		public const int MS_MAX=2000;
		private static readonly ThreadLocal<ApiClickMemory> _threadLocal=new ThreadLocal<ApiClickMemory>(() => new ApiClickMemory());
		private readonly Dictionary<string,JsonObject> _dictAnswers=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private ApiSession? _apiSession;
		private long _writesSeen;
		private long _timestampFirst;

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

		private JsonObject SendOnce(SynchronizationContext synchronizationContext,ApiSession apiSession,ApiCall apiCall) {
			long writes=ProgramWrites.Count;
			if(_dictAnswers.Count>0 && (writes!=_writesSeen || !ReferenceEquals(apiSession,_apiSession) || Stopwatch.GetElapsedTime(_timestampFirst).TotalMilliseconds>MS_MAX)) {
				_dictAnswers.Clear();
			}
			string key=GetKey(apiCall);
			if(_dictAnswers.TryGetValue(key,out JsonObject? jsonObject)) {
				return jsonObject;
			}
			long timestamp=Stopwatch.GetTimestamp();//before the question: the answer is as old as that
			jsonObject=apiSession.Send<JsonObject>(apiCall).Value!;
			if(writes!=ProgramWrites.Count) {
				return jsonObject;//changed meanwhile
			}
			if(_dictAnswers.Count==0) {
				_apiSession=apiSession;
				_writesSeen=writes;
				_timestampFirst=timestamp;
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
