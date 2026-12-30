// READS-EHR, part 2 (docs/port-notes/READS-EHR.md): the list of a patient's lab orders from listEhrLabs, which says of each how many results it has: one question in place of one for the list and one for each row. Off in this
// build (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbEhrLab=OpenPmsDentalBusiness.EhrLab;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One row of Lab Orders, whichever way it was read.</summary>
	public sealed class EhrLabShown {
		///<summary>Without its results and other rows: who opens it reads it whole (LabSaves.GetWhole).</summary>
		public DbEhrLab EhrLab { get; }
		public int CountResults { get; }

		public EhrLabShown(DbEhrLab ehrLab,int countResults) {
			EhrLab=ehrLab;
			CountResults=countResults;
		}
	}

	///<summary>The answers throw ApiException (invalid_answer) when they cannot be used.</summary>
	public static class EhrLabReads {
		///<summary>Whether this build reads the lab orders through the API, answered without the API. They belong to the chart's clinical records, as their saves do.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Clinical);
		}

		public static ApiListQuestion AskOrders(long patNum) {
			return new ApiListQuestion(ApiOperations.ListEhrLabs,new[] { ("PatNum",(string?)patNum.ToString(CultureInfo.InvariantCulture)) });
		}

		public static List<EhrLabShown> ReadOrders(JsonObject jsonObject) {
			JsonArray jsonArray=jsonObject["Items"] as JsonArray??throw MakeInvalid("Items");
			return jsonArray.Select(x => {
				JsonObject jsonObjectRow=x as JsonObject??throw MakeInvalid("Items");
				int count=jsonObjectRow[nameof(ApiEhrLab.ResultCount)] is JsonValue jsonValue && jsonValue.TryGetValue(out int number) && number>=0 ? number : throw MakeInvalid(nameof(ApiEhrLab.ResultCount));
				return new EhrLabShown(ClinicalCalls.ToRow<DbEhrLab>(jsonObjectRow,ApiOperations.ListEhrLabs),count);
			}).DistinctBy(x => x.EhrLab.EhrLabNum).OrderBy(x => x.EhrLab.EhrLabNum).ToList();
		}

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.ListEhrLabs.OperationId,what);
	}
}
