// API-READS (docs/specs/api-reads.md, section 4.3): the patients that an answer covers, by which a screen knows whether an event about a patient concerns it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The member Covers of a screen's answer. The specification has it in two shapes: {"PatNums":[...]}, and a bare list of numbers in getFamilyModule. Both are read here and nowhere else.</summary>
	public static class ApiCovers {
		private const string NAME="Covers";
		private const string NAME_PATNUMS="PatNums";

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
			HashSet<long> hashSetPatNums=new HashSet<long>();
			foreach(JsonNode? jsonNodePatNum in jsonArray) {
				if(!(jsonNodePatNum is JsonValue jsonValue) || !jsonValue.TryGetValue(out long patNum)) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,NAME);
				}
				hashSetPatNums.Add(patNum);
			}
			return hashSetPatNums;
		}
	}
}
