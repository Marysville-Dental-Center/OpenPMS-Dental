// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, part 7): what the lists of accounts and patients have in common when they are read through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.PatientLists {
	internal static class ListAnswers {
		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used, never an empty list.</summary>
		internal static T Read<T>(ApiOperation apiOperation,JsonObject jsonObject) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");//the reason could quote a value
			}
		}

		internal static List<(string name,string? value)> Without(params (string name,string? value)[] arrayParameters) => arrayParameters.Where(x => !string.IsNullOrEmpty(x.value)).ToList();

		internal static DateTime ToDate(DateOnly? date) => date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;

		internal static string ToText(DateTime dateTime) => dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		internal static string ToText(IEnumerable<long> keys) => string.Join(",",keys.Distinct().Select(x => x.ToString(CultureInfo.InvariantCulture)));
	}
}
