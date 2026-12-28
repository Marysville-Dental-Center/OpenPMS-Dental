// The culture of both sides: en-US with the short date that the program makes of it at its start (ODInitialize, DateTimeOD.NormalizeApplicationShortDateFormat). Without it every date in a line of the Audit Trail
// would read 1/1/0001 where the program writes 01/01/0001, and the service would be asked for that form too (ApiLogFormats).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Globalization;
using CodeBase;

namespace ApiTrialTests {
	public static class TrialCulture {
		///<summary>For this thread and for each one that starts later, as the program's start.</summary>
		public static void Set() {
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			DateTimeOD.NormalizeApplicationShortDateFormat();
		}
	}
}
