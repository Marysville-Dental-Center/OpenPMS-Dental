// API-READS (docs/specs/api-reads.md, section 4.3): what an answer says of itself, by which a screen knows whether an event concerns it: the patients it covers, the task lists and the users it shows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The member Covers of a screen's answer. The specification has it in two shapes: {"PatNums":[...]}, and a bare list of numbers in getFamilyModule. Both are read here and nowhere else.</summary>
	public static class ApiCovers {
		private const string NAME="Covers";
		private const string NAME_PATNUMS="PatNums";
		private const string NAME_PARTS="Parts";

		///<summary>For ApiScreenAnswer.PatNums, only for an operation whose answer has Covers. An empty list covers nobody. Throws ApiException (invalid_answer) when Covers is missing or has another
		///shape: read as none, the screen would no longer hear of the patients it shows. That is why it takes the JSON: a generated class would have an empty list for a missing one.</summary>
		public static IReadOnlyCollection<long> Read(ApiOperation apiOperation,JsonObject jsonObjectAnswer) {
			JsonNode? jsonNode=jsonObjectAnswer[NAME];
			if(jsonNode is JsonObject jsonObjectCovers) {
				jsonNode=jsonObjectCovers[NAME_PATNUMS];
			}
			if(!(jsonNode is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,NAME);
			}
			return ReadNumbers(apiOperation,NAME,jsonArray);
		}

		///<summary>The specification gives the answer no Covers because it is about nobody but the patient whom the path names (getOrthoChartWindow, getPerioChart).</summary>
		public static bool IsOfPatientInPath(ApiOperation apiOperation) {
			return apiOperation.PathTemplate.Contains("{PatNum}",StringComparison.Ordinal) && apiOperation.TypeResponse!=null && apiOperation.TypeResponse.GetProperty(NAME)==null;
		}

		///<summary>For ApiScreenAnswer.TaskListNums and UserNums: the member of that name. Null when the answer has it as null, which stands for any. Throws ApiException (invalid_answer) when it is
		///missing or is no list of numbers.</summary>
		public static IReadOnlyCollection<long>? ReadList(ApiOperation apiOperation,JsonObject jsonObjectAnswer,string name) {
			if(!jsonObjectAnswer.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
			}
			return jsonNode==null ? null : ReadNumbers(apiOperation,name,jsonNode as JsonArray??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name));
		}

		///<summary>For ApiScreenAnswer.Parts: the parts that the answer has, where the request does not say them. Null for an operation whose answer names none. Throws ApiException (invalid_answer) when they
		///are missing or no list of names: the screen would not hear of what changes them.</summary>
		public static IReadOnlyCollection<string>? ReadParts(ApiOperation apiOperation,JsonObject jsonObjectAnswer) {
			if(!jsonObjectAnswer.TryGetPropertyValue(NAME_PARTS,out JsonNode? jsonNode) && apiOperation.TypeResponse?.GetProperty(NAME_PARTS)==null) {
				return null;
			}
			HashSet<string> hashSetParts=new HashSet<string>(StringComparer.Ordinal);
			foreach(JsonNode? jsonNodePart in jsonNode as JsonArray??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,NAME_PARTS)) {
				if(!(jsonNodePart is JsonValue jsonValue) || !jsonValue.TryGetValue(out string? part)) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,NAME_PARTS);
				}
				hashSetParts.Add(part);
			}
			return hashSetParts;
		}

		private static HashSet<long> ReadNumbers(ApiOperation apiOperation,string name,JsonArray jsonArray) {
			HashSet<long> hashSetNumbers=new HashSet<long>();
			foreach(JsonNode? jsonNode in jsonArray) {
				if(!(jsonNode is JsonValue jsonValue) || !jsonValue.TryGetValue(out long number)) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
				}
				hashSetNumbers.Add(number);
			}
			return hashSetNumbers;
		}
	}
}
