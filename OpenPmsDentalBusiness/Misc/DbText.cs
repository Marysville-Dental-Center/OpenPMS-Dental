// READS-INS (docs/port-notes/READS-INS.md): texts compared in memory as the database compares them, for a list that was asked with WHERE before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Globalization;

namespace OpenPmsDentalBusiness {
	///<summary>The database's = on a text column: case, accents and trailing spaces make no difference.</summary>
	public static class DbText {
		public static bool IsSame(string? textA,string? textB) {
			return IsLike((textA??"").TrimEnd(' '),(textB??"").TrimEnd(' '));
		}

		///<summary>The database's LIKE with a text without wildcards: a trailing space does make a difference.</summary>
		public static bool IsLike(string? textA,string? textB) {
			return string.Compare(textA??"",textB??"",CultureInfo.InvariantCulture,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)==0;
		}
	}
}
