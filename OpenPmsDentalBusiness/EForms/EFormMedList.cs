// The medication list of an eForm as it is stored (EFormField.ValueString, docs/specs/api-chart-clinical.md, section 9, bug 124): JSON, or in old copies of forms that were filled outside the
// program the plain text that the patient typed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OpenPmsDentalBusiness {
	public static class EFormMedList {
		///<summary>The entries of the list. Text that is no list is one entry, as if it were typed in the first column; its lines stand behind each other. Never throws, and never null.</summary>
		public static List<EFormMed> Read(string? valueString) {
			if(string.IsNullOrWhiteSpace(valueString)) {
				return new List<EFormMed>();
			}
			try {
				List<EFormMed?>? listEFormMeds=JsonConvert.DeserializeObject<List<EFormMed?>>(valueString);
				return listEFormMeds?.OfType<EFormMed>().ToList()??new List<EFormMed>();
			}
			catch(JsonException) {
				string text=string.Join(", ",valueString.Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!=""));
				return new List<EFormMed> { new EFormMed { MedName=text } };
			}
		}

		///<summary>Whether this is a list, also an empty one (None). Only then does a medication's absence from it mean anything: not when nobody filled it in, or when it is text.</summary>
		public static bool IsList(string? valueString) {
			try {
				return JsonConvert.DeserializeObject<List<EFormMed?>>(valueString??"")!=null;
			}
			catch(JsonException) {
				return false;
			}
		}
	}
}
