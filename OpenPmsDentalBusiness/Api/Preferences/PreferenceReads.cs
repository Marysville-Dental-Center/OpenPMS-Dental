// READS-SETUP (docs/port-notes/READS-SETUP.md, "Values that the lists come without"): a preference that the list in memory is without though it is no credential, for the window that shows it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PreferencesArea {
	public static class PreferenceReads {
		//FALLBACK until Pref's rows (listPreferences) are in the generated client: the operation written by hand.
		public static ApiOperation ListPreferences { get; }=new ApiOperation("listPreferences","GET","/preferences","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"",typeRequest:null,typeResponse:typeof(JsonObject));

		///<summary>The value as it is stored: from memory, or asked of the OpenPMS API where the list in memory came without it. Throws ApiException, also when the answer is without it.</summary>
		public static string Get(PrefName prefName) {
			string name=prefName.ToString();
			if(Prefs.IsValueKnown(name)) {
				return PrefC.GetString(prefName);
			}
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ListPreferences) { Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(Pref.PrefName),name) } }).Value!;
			JsonObject? jsonObjectPref=(jsonObject["Items"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => x[nameof(Pref.PrefName)] is JsonValue jsonValueName && jsonValueName.TryGetValue(out string? nameOfRow)
				&& string.Equals(nameOfRow,name,StringComparison.Ordinal));
			return jsonObjectPref?[nameof(Pref.ValueString)] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) && text!=null ? text
				: throw ApiRowValues.MakeInvalidAnswer(ListPreferences.OperationId,name);
		}

		///<summary>Prefs.UpdateString for a window that showed what Get said: only what was changed there, also when the box was emptied. valueShown null: it was not told, and a blank box keeps it.</summary>
		public static bool Save(PrefName prefName,string valueNew,string? valueShown) {
			if(Prefs.IsValueKnown(prefName.ToString()) || valueShown==null) {
				return Prefs.UpdateString(prefName,valueNew);
			}
			if(valueNew==valueShown) {
				return false;
			}
			return valueNew=="" ? Prefs.ClearNotKnown(prefName) : Prefs.UpdateString(prefName,valueNew);
		}
	}
}
