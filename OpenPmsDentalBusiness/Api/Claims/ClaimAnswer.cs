// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): how the answers of the claim windows are read: a member that is missing or of another kind refuses the answer, and the reason names the member, never a value.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Each method throws ApiException for what cannot be used.</summary>
	public abstract class ClaimAnswer {
		private readonly string _operationId;

		private protected ClaimAnswer(ApiOperation apiOperation) {
			_operationId=apiOperation.OperationId;
		}

		private protected ApiException MakeInvalid(string what) {
			return ApiRowValues.MakeInvalidAnswer(_operationId,what);
		}

		private protected JsonNode Need(JsonObject jsonObject,string name) {
			return jsonObject[name]??throw MakeInvalid(name);
		}

		///<summary>Null when the answer says so; it has to say it.</summary>
		private protected JsonValue? NeedValueOrNull(JsonObject jsonObject,string name) {
			if(!jsonObject.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
				throw MakeInvalid(name);
			}
			return jsonNode==null ? null : (jsonNode as JsonValue)??throw MakeInvalid(name);
		}

		///<summary>Null when the answer says so; it has to say it.</summary>
		private protected JsonObject? NeedOrNull(JsonObject jsonObject,string name) {
			if(!jsonObject.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
				throw MakeInvalid(name);
			}
			return jsonNode==null ? null : (jsonNode as JsonObject)??throw MakeInvalid(name);
		}

		private protected T ReadFacts<T>(JsonNode jsonNode,string name) {
			try {
				return jsonNode.Deserialize<T>(ApiJson.Options)??throw MakeInvalid(name);
			}
			catch(JsonException) {
				throw MakeInvalid(name);//the reason could quote a value
			}
		}

		private protected T ReadRow<T>(JsonObject jsonObject) where T:TableBase {
			return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),jsonObject,_operationId);
		}

		private protected List<JsonObject> ReadList(JsonObject jsonObject,string name) {
			return ((Need(jsonObject,name) as JsonArray)??throw MakeInvalid(name)).Select(x => (x as JsonObject)??throw MakeInvalid(name)).ToList();
		}

		private protected List<T> ReadRows<T>(JsonObject jsonObject,string name) where T:TableBase {
			return ReadList(jsonObject,name).Select(ReadRow<T>).ToList();
		}

		///<summary>They have a number and a name, nothing else.</summary>
		private protected List<DbPatient> ReadPeople(JsonObject jsonObject) {
			return ReadFacts<List<ClaimWindowPerson>>(Need(jsonObject,"People"),"People")
				.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }).ToList();
		}

		///<summary>DateTime.MinValue for null, which has to be said.</summary>
		private protected DateTime ReadDate(JsonObject jsonObject,string name) {
			JsonValue? jsonValue=NeedValueOrNull(jsonObject,name);
			return jsonValue==null ? DateTime.MinValue : ToDateTime(ReadFacts<DateOnly>(jsonValue,name));
		}

		///<summary>0 for null, which has to be said.</summary>
		private protected long ReadKey(JsonObject jsonObject,string name) {
			JsonValue? jsonValue=NeedValueOrNull(jsonObject,name);
			return jsonValue==null ? 0 : ReadFacts<long>(jsonValue,name);
		}

		private protected static DateTime ToDateTime(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}
	}
}
