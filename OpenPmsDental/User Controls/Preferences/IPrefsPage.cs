// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): a page of Setup > Preferences.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public interface IPrefsPage {
		///<summary>What the user changed since the window opened. FormPreferences gives all its pages the same one; a page used by itself has its own,
		///which writes every setting that differs from the stored one.</summary>
		PrefEdits EditedPrefs { get; set; }

		///<summary>Gives EditedPrefs each setting of the page with the value its box shows. Checks and asks nothing: the page's Save has done it.</summary>
		void WritePrefs();
	}
}
