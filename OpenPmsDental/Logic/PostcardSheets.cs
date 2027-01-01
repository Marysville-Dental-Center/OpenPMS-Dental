// How many postcards go on a sheet, for whoever prints them: the Recall List with its reactivations, the Confirmation List and the Birthdays report.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class PostcardSheets {
		///<summary>As a new database has it.</summary>
		private const long PER_SHEET_USUAL=3;

		///<summary>1, 3 or 4, which the setups save. Any other stored number counts as 3: the number of pages is worked out from it, and with a 0 the pages would never end.</summary>
		///<param name="prefName">RecallPostcardsPerSheet or ReactivationPostcardsPerSheet.</param>
		public static long GetPerSheet(PrefName prefName) {
			long perSheet=PrefC.GetLong(prefName);
			return perSheet==1 || perSheet==3 || perSheet==4 ? perSheet : PER_SHEET_USUAL;
		}
	}
}
