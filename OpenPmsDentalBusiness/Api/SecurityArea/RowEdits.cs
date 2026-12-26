// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.7 and 4.8): what the saves of a provider and a clinic share: the columns that the window changed as members of the request, and
// whether somebody else changed one of them since the window opened.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	internal static class RowEdits {
		///<summary>The members for the row: of a new one every column that the save takes, of a stored one those that differ. arrayNot: columns this save never takes.</summary>
		public static JsonObject MakeBody<T>(T row,T rowOld,bool isNew,params string[] arrayNot) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				if(!apiRowField.Column.Uses.HasFlag(ApiRowUse.Update) || apiRowField.IsStamp || arrayNot.Contains(apiRowField.Column.Name)) {
					continue;
				}
				if(isNew ? !ApiLeftOut.IsNotKnown(apiRowField,row) : ApiRowValues.IsChanged(apiRowField,row,rowOld)) {
					jsonObject[apiRowField.Column.Name]=ApiRowValues.ToNode(apiRowField,ApiRowValues.FromField(apiRowField,row));
				}
			}
			return jsonObject;
		}

		///<summary>A record with everything of its window, and the row in it as the API answered it. Throws ApiException.</summary>
		public static T ReadWhole<T>(ApiOperation apiOperation,string nameKey,long key,string nameRow,out string eTag,out JsonObject jsonObjectRow) where T:class {
			ApiResponse<JsonObject> apiResponse=SecurityCalls.Read<JsonObject>(apiOperation,SetupListCalls.Path(nameKey,key));
			eTag=apiResponse.ETag;
			if(eTag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			jsonObjectRow=apiResponse.Value![nameRow] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameRow);
			try {
				return JsonSerializer.Deserialize<T>(apiResponse.Value!.ToJsonString(),ApiJson.Options)!;
			}
			catch(JsonException) {//its text can quote the answer
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,typeof(T).Name);
			}
		}

		///<summary>The first of the members sent whose column somebody else changed since rowOld was loaded; null for none. One that is already as it is to be is no such change: the same save, sent
		///before.</summary>
		public static string? FindChangedElsewhere<T>(T row,T rowOld,JsonObject jsonObjectSent,JsonObject jsonObjectStored,string operationIdRead) where T:TableBase {
			foreach(ApiRowField apiRowField in ApiRowTables.Get<T>().Fields.Where(x => jsonObjectSent.ContainsKey(x.Column.Name))) {
				if(!ApiRowValues.IsAsStored(apiRowField,rowOld,jsonObjectStored,operationIdRead) && !ApiRowValues.IsAsStored(apiRowField,row,jsonObjectStored,operationIdRead)) {
					return apiRowField.Column.Name;
				}
			}
			return null;
		}

		public static bool IsSameSet(IEnumerable<long> enumerableNums1,IEnumerable<long> enumerableNums2) {
			return new HashSet<long>(enumerableNums1).SetEquals(enumerableNums2);
		}

		public static JsonArray ToArray(IEnumerable<long> enumerableNums) {
			return new JsonArray(enumerableNums.Distinct().Select(x => (JsonNode?)x).ToArray());
		}
	}
}
