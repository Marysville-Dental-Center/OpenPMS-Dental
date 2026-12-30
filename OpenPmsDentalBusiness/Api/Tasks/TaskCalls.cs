// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, sections 5 and 7): what the saves of tasks, commlogs, alerts and staff messages through the OpenPMS API share: whether
// the area is routed, a save with its Idempotency-Key kept until an answer came, and what changed elsewhere.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class TaskCalls {
		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.TasksCommlog);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.TasksCommlog)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.TasksCommlog);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and tasks, commlogs and alerts are saved through the OpenPMS API.");
			}
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			IsRouted();//throws when the API cannot be used
			return SetupListCalls.GetSession();
		}

		///<summary>One save. saved: what the program saves (a window's row, or the window), with which the save's Idempotency-Key is kept while no answer came, so that Save
		///pressed again does nothing twice. pathValues: the record in the path, null for none. query: null for none. funcReadETag: the ETag of what is saved; it throws when someone else changed it
		///since; called unless the same save is sent again. isCreating: a new record: the key of a try without an answer goes with it, also when it was changed since. what: what a
		///refusal calls what someone else changed. eTagShown: the version that the window shows, when the API brought it (CLICKS): it is sent without a read, and funcReadETag is called only when it is no
		///longer the stored one.</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,object? body,IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,
			bool isCreating=false,string what="item",TimeSpan? timeout=null,bool isBackground=false,(string name,string value)? query=null,string eTagShown="") where T:class
		{
			ApiSession apiSession=GetSession();
			JsonObject? jsonObjectBody=body==null ? null : body as JsonObject??ProcedureCalls.ToBody(body);
			string signature=apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ProcedureCalls.ToText(x.Value)))+" "
				+jsonObjectBody?.ToJsonString()+(query==null ? "" : query.Value.name+"="+query.Value.value);
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved,signature);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,eTagShown!="" ? eTagShown : funcReadETag?.Invoke()??"",jsonObjectBody??new JsonObject(),isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=jsonObjectBody==null ? null : apiKeptSave.Body,IsBackground=isBackground };
			if(query!=null) {
				apiCall.Query=new[] { new KeyValuePair<string,string>(query.Value.name,query.Value.value) };
			}
			if(apiKeptSave.ETag!="") {
				apiCall.IfMatch=apiKeptSave.ETag;
			}
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			try {
				ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
				apiSession.KeptSaves.Forget(saved);
				NoteOwnSignals(apiResponse.ListSignalNums);
				return apiResponse;
			}
			catch(ApiPreconditionFailedException) when(eTagShown!="" && funcReadETag!=null && apiKeptSave.ETag==eTagShown) {//something of it was changed since the window read it; the read throws when that matters
				return Save<T>(saved,apiOperation,body,pathValues,funcReadETag,isCreating,what,timeout,isBackground,query);
			}
			catch(ApiPreconditionFailedException ex) {//changed between the read and the save
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
		}

		///<summary>The save of this object that got no answer, null when there is none: it may have been done.</summary>
		public static ApiKeptSave? GetKept(object saved) {
			return GetSession().KeptSaves.Get(saved);
		}

		///<summary>Sends the save of this object that got no answer again, word for word, so that what became of it is known; null when there is none.</summary>
		public static ApiResponse<T>? SendKeptAgain<T>(object saved,ApiOperation apiOperation,TimeSpan? timeout=null) where T:class {
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || !apiKeptSave.Signature.StartsWith(apiOperation.OperationId+" ",StringComparison.Ordinal)) {
				return null;
			}
			ApiCall apiCall=new ApiCall(apiOperation) { Body=apiKeptSave.Body };
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
			apiSession.KeptSaves.Forget(saved);
			return apiResponse;
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,TimeSpan? timeout=null,
			params (string name,string value)[] arrayQuery) where T:class
		{
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues };
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			if(arrayQuery.Length>0) {
				apiCall.Query=arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
			}
			return GetSession().Send<T>(apiCall);
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return SetupListCalls.Path(name,key);
		}
		#endregion Calls

		#region Refresh signals
		private const int _countSignalsMax=500;
		private static readonly Queue<long> _queueSignalNumsOwn=new Queue<long>();

		///<summary>The API wrote these refresh signals for a save of this program.</summary>
		public static void NoteOwnSignals(IReadOnlyCollection<long> collectionSignalNums) {
			lock(_queueSignalNumsOwn) {
				foreach(long signalNum in collectionSignalNums) {
					ReplicationDelay.NoteOwnSignal(signalNum);
					_queueSignalNumsOwn.Enqueue(signalNum);
				}
				while(_queueSignalNumsOwn.Count>_countSignalsMax) {
					_queueSignalNumsOwn.Dequeue();
				}
			}
		}

		///<summary>Whether one of this program's saves through the API wrote the signal: its lists show the save already.</summary>
		public static bool IsOwnSignal(long signalNum) {
			lock(_queueSignalNumsOwn) {
				return _queueSignalNumsOwn.Contains(signalNum);
			}
		}

		///<summary>The signals an answer names.</summary>
		internal static List<long> TakeSignals(JsonObject jsonObject) {
			List<long> listSignalNums=new List<long>();
			foreach(JsonNode? jsonNode in jsonObject["SignalNums"] as JsonArray??new JsonArray()) {
				if(jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out long signalNum)) {
					listSignalNums.Add(signalNum);
				}
			}
			NoteOwnSignals(listSignalNums);
			return listSignalNums;
		}
		#endregion Refresh signals

		#region Rows
		///<summary>A row of an answer as the program's class.</summary>
		public static T ToRow<T>(JsonObject jsonObject,ApiOperation apiOperation) where T:TableBase {
			return (T)ApiRowValues.FromJson(TaskTables.Get<T>(),jsonObject,apiOperation.OperationId);
		}

		public static List<T> ToRows<T>(JsonNode? jsonNode,ApiOperation apiOperation,string field) where T:TableBase {
			if(!(jsonNode is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject))) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
			}
			return jsonArray.Select(x => ToRow<T>(x!.AsObject(),apiOperation)).ToList();
		}

		///<summary>The columns that differ between the two rows and that a program's update writes: not the key and not a stamp.</summary>
		public static List<ApiRowField> GetChanged<T>(T rowNew,T rowOld) where T:TableBase {
			return TaskTables.Get<T>().Fields.Where(x => IsWritten<T>(x) && ApiRowValues.IsChanged(x,rowNew,rowOld)).ToList();
		}

		public static bool IsSame<T>(T row1,T row2) where T:TableBase {
			return GetChanged(row1,row2).Count==0;
		}

		private static bool IsWritten<T>(ApiRowField apiRowField) where T:TableBase {
			return apiRowField.Column.Name!=TaskTables.Get<T>().Key && !apiRowField.IsStamp && apiRowField.Column.Uses!=ApiRowUse.None;
		}

		///<summary>A request's members from these columns of the row.</summary>
		public static JsonObject ToBody<T>(T row,IEnumerable<ApiRowField> enumerableFields) where T:TableBase {
			ApiRowTable apiRowTable=TaskTables.Get<T>();
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in enumerableFields) {
				jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,row);
			}
			return jsonObject;
		}

		///<summary>Every column a new row takes.</summary>
		public static JsonObject ToCreate<T>(T row) where T:TableBase {
			return ToBody(row,TaskTables.Get<T>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)));
		}
		#endregion Rows

		#region Refusals
		///<summary>Someone else changed what the window loaded: refused as the API's own 412 is, with nothing sent.</summary>
		public static ApiPreconditionFailedException MakeChangedElsewhere(ApiOperation apiOperation,string what) {
			return SetupListCalls.MakeChangedElsewhere(apiOperation,what);
		}

		///<summary>A refusal with the program's own message, made here.</summary>
		public static ApiException MakeRefused(ApiOperation apiOperation,int status,string code,string message,Exception? inner=null) {
			ApiException apiException=new ApiException(apiOperation.OperationId,status,code,(inner as ApiException)?.RequestId??"",message,null,inner);
			ApiLog.Write("MA-ROUTE-TASKS: "+apiException.ToLogLine());
			return apiException;
		}
		#endregion Refusals
	}
}
