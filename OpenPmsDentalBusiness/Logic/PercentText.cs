// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): a percent typed in a settings window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Globalization;

namespace OpenPmsDentalBusiness {
	public static class PercentText {
		///<summary>Reads a number as the computer's culture writes it. False for anything else, "NaN" and infinity included.</summary>
		public static bool TryParse(string text,out double value) {
			Meth.NoCheckMiddleTierRole();
			if(double.TryParse(text,NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.CurrentCulture,out value) && double.IsFinite(value)) {
				return true;
			}
			value=0;
			return false;
		}

		///<summary>True for 0 to 100.</summary>
		public static bool IsInRange(double percent) {
			Meth.NoCheckMiddleTierRole();
			return percent>=0 && percent<=100;
		}
	}
}
