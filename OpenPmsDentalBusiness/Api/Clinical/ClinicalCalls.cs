// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, sections 5 and 7): what the saves of the chart and clinical area through the OpenPMS API share: whether the area
// is routed, a save with its Idempotency-Key kept until an answer came, and what changed elsewhere. Plain rows go through Rows.ApiRows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class ClinicalCalls {
		private static readonly AreaCalls _areaCalls=new AreaCalls(ApiArea.Clinical,"the chart's clinical records are");

		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return _areaCalls.IsRouted();
		}

		///<summary>Whether the plain readers of the clinical records ask the API (docs/port-notes/PLAIN-READS.md).</summary>
		public static bool IsPlainReadOn() {
			return ApiRouting.IsReadRouted(ApiArea.Clinical);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return _areaCalls.IsOn();
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			_areaCalls.CheckDirect(method);
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			return _areaCalls.GetSession();
		}

		///<summary>One save (AreaCalls.Save).</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,object? body,IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,
			bool isCreating=false,string what="item",TimeSpan? timeout=null,bool isBackground=false,IReadOnlyList<ApiSigner>? listSigners=null) where T:class
		{
			return _areaCalls.Save<T>(saved,apiOperation,body,pathValues,funcReadETag,isCreating,what,timeout,isBackground,listSigners);
		}

		///<summary>Sends a save that got no answer again (AreaCalls.FinishKept).</summary>
		public static ApiResponse<T>? FinishKept<T>(object saved,ApiOperation apiOperation,IReadOnlyDictionary<string,long> pathValues,object body,out bool isSame,
			TimeSpan? timeout=null) where T:class
		{
			return _areaCalls.FinishKept<T>(saved,apiOperation,pathValues,body,out isSame,timeout);
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,params (string name,string value)[] arrayQuery) where T:class {
			return _areaCalls.Read<T>(apiOperation,pathValues,arrayQuery);
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return SetupListCalls.Path(name,key);
		}

		///<summary>The ETag of the row as it is stored now (AreaCalls.ReadETag).</summary>
		public static string ReadETag<T>(T row,T? rowOld,string what) where T:TableBase {
			return _areaCalls.ReadETag(row,rowOld,what);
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
