// Reports > Standard, the box Find: which reports have the words that were typed in their name or in the name of their group.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class ReportSearch {
		///<summary>Every word, or the beginning or a part of one, in any order and whatever its capitals and accents. True when nothing was typed.</summary>
		public static bool IsMatch(string? search,string? name,string? group) {
			string text=name+" "+group;
			return (search??"").Split(new[] { ' ','\t',',' },StringSplitOptions.RemoveEmptyEntries)
				.All(x => CultureInfo.InvariantCulture.CompareInfo.IndexOf(text,x,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0);
		}
	}
}
