// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, sections 5 and 7): what the saves of the chart and clinical area through the OpenPMS API share: whether the area
// is routed, a save with its Idempotency-Key kept until an answer came, and what changed elsewhere. Plain rows go through Rows.ApiRows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class ClinicalCalls {
		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.Clinical);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Clinical)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.Clinical);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and the chart's clinical records are saved through the OpenPMS API.");
			}
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			IsRouted();//throws when the API cannot be used
			return SetupListCalls.GetSession();
		}

		///<summary>One save. saved: what the program saves (a window's row or list), with which the save's Idempotency-Key is kept while no answer came, so that Save
		///pressed again does nothing twice. pathValues: the record in the path, null for none. funcReadETag: reads the ETag of what is saved, and throws when someone
		///else changed it since; called unless the same save is sent again. isCreating: a new record: the key of a try without an answer goes with it, also when it was
		///changed since. what: what a refusal calls what someone else changed. listSigners: who signs instead of the
		///signed-in user, null or empty for them alone.</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,object? body,IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,
			bool isCreating=false,string what="item",TimeSpan? timeout=null,bool isBackground=false,IReadOnlyList<ApiSigner>? listSigners=null) where T:class
		{
			ApiSession apiSession=GetSession();
			JsonObject? jsonObjectBody=body==null ? null : body as JsonObject??ProcedureCalls.ToBody(body);
			string signature=apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ProcedureCalls.ToText(x.Value)))+" "
				+jsonObjectBody?.ToJsonString()+string.Concat((listSigners??new ApiSigner[0]).Select(x => " "+ProcedureCalls.ToText(x.UserNum)));
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,funcReadETag?.Invoke()??"",jsonObjectBody??new JsonObject(),isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=jsonObjectBody==null ? null : apiKeptSave.Body,IsBackground=isBackground };
			ApiSigner.PutSeveral(apiCall,listSigners??new ApiSigner[0]);
			if(apiKeptSave.ETag!="") {
				apiCall.IfMatch=apiKeptSave.ETag;
			}
			else if(apiOperation.RequiresIfMatch) {
				apiCall.IsCreatingWithoutIfMatch=true;//a new record
			}
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			try {
				ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
				apiSession.KeptSaves.Forget(saved);
				return apiResponse;
			}
			catch(ApiPreconditionFailedException ex) {//changed between the read and the save
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
		}

		///<summary>Sends a save of this operation that got no answer again, word for word, so that the API's answer to it is known; null when there is none. isSame: it saved
		///what body has now.</summary>
		public static ApiResponse<T>? FinishKept<T>(object saved,ApiOperation apiOperation,IReadOnlyDictionary<string,long> pathValues,object body,out bool isSame,
			TimeSpan? timeout=null) where T:class
		{
			isSame=false;
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || !apiKeptSave.Signature.StartsWith(apiOperation.OperationId+" ",StringComparison.Ordinal)) {
				return null;
			}
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=apiKeptSave.Body,IfMatch=apiKeptSave.ETag };
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
			apiSession.KeptSaves.Forget(saved);
			isSame=apiKeptSave.Body.ToJsonString()==ProcedureCalls.ToBody(body).ToJsonString();
			return apiResponse;
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,params (string name,string value)[] arrayQuery) where T:class {
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues };
			if(arrayQuery.Length>0) {
				apiCall.Query=arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
			}
			return GetSession().Send<T>(apiCall);
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return SetupListCalls.Path(name,key);
		}

		///<summary>The ETag of the row as it is stored now. Throws ApiPreconditionFailedException when a column a save writes is no longer as the program loaded it in
		///rowOld (null: not compared).</summary>
		public static string ReadETag<T>(T row,T? rowOld,string what) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			long key=(long)apiRowTable.FieldKey.GetValue(row)!;
			ApiResponse<JsonObject> apiResponse=Read<JsonObject>(apiRowTable.Get!,Path(apiRowTable.Key,key));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiRowTable.Get!.OperationId,"its ETag");
			}
			if(rowOld!=null && !IsAsLoaded(apiRowTable,rowOld,apiResponse.Value!)) {
				throw SetupListCalls.MakeChangedElsewhere(apiRowTable.Update??apiRowTable.Get!,what);
			}
			return apiResponse.ETag;
		}

		private static bool IsAsLoaded(ApiRowTable apiRowTable,TableBase rowOld,JsonObject jsonObjectStored) {
			return apiRowTable.Fields.Where(x => x.Column.Name!=apiRowTable.Key && !x.IsStamp && !x.IsExcludedFromUpdate && x.Column.Uses!=ApiRowUse.None)
				.All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,rowOld),ApiRowValues.FromAnswer(x,jsonObjectStored,apiRowTable.Get!.OperationId)));
		}

		///<summary>A row of an answer as the program's class.</summary>
		public static T ToRow<T>(JsonObject jsonObject,ApiOperation apiOperation) where T:TableBase {
			return (T)ApiRowValues.FromJson(ApiRowTables.Get<T>(),jsonObject,apiOperation.OperationId);
		}

		public static List<T> ToRows<T>(JsonNode? jsonNode,ApiOperation apiOperation,string field="Items") where T:TableBase {
			if(!(jsonNode is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject))) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
			}
			return jsonArray.Select(x => ToRow<T>(x!.AsObject(),apiOperation)).ToList();
		}
		#endregion Calls

		#region Values
		///<summary>A date as the API takes it: none is null.</summary>
		public static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		public static long? ToKey(long key) {
			return SetupListCalls.ToKey(key);
		}
		#endregion Values
	}
}
