// READS-SETUP (docs/port-notes/READS-SETUP.md, "Values that the lists come without"): a preference that the list in memory is without though it is no credential, for the window that shows it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.PreferencesArea {
	public static class PreferenceReads {
		///<summary>The value as it is stored: from memory, or asked of the OpenPMS API where the list in memory came without it. Throws ApiException, also when the answer is without it.</summary>
		public static string Get(PrefName prefName) {
			string name=prefName.ToString();
			if(Prefs.IsValueKnown(name)) {
				return PrefC.GetString(prefName);
			}
			Pref? pref=ApiRows.List<Pref>(new PrefFilter { PrefName=name }).FirstOrDefault(x => string.Equals(x.PrefName,name,StringComparison.Ordinal));
			return pref!=null && !ApiLeftOut.IsNotKnown(pref,nameof(Pref.ValueString)) ? pref.ValueString : throw ApiRowValues.MakeInvalidAnswer(ApiRowTables.Get<Pref>().List!.OperationId,name);
		}

		///<summary>Prefs.UpdateString for a window that showed what Get said: only what was changed there, also when the box was emptied. valueShown null: it was not told, and a blank box keeps it.</summary>
		public static bool Save(PrefName prefName,string valueNew,string? valueShown) {
			if(Prefs.IsValueKnown(prefName.ToString()) || valueShown==null) {
				return Prefs.UpdateString(prefName,valueNew);
			}
			if(PreferenceSave.IsRouted(prefName.ToString())) {
				return PreferenceSave.SetShown(prefName.ToString(),valueNew,valueShown);
			}
			if(valueNew==valueShown) {
				return false;
			}
			return valueNew=="" ? Prefs.ClearNotKnown(prefName) : Prefs.UpdateString(prefName,valueNew);
		}
	}
}
