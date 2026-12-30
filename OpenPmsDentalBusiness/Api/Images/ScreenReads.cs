// READS-SCHOOL (docs/port-notes/READS-SCHOOL.md): school screenings through the OpenPMS API: the groups of some days, and a group's screenings and patients.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class ScreenReads {
		///<summary>ScreenGroups.Refresh: the last day counts whole.</summary>
		public static List<ScreenGroup> GetGroups(DateTime dateFrom,DateTime dateTo) {
			return ApiRows.List(new ScreenGroupFilter { DateFrom=dateFrom.Date,DateTo=dateTo.Date }).OrderBy(x => x.SGDate).ThenBy(x => x.ScreenGroupNum).ToList();
		}

		///<summary>Screens.GetScreensForGroup.</summary>
		public static List<Screen> GetScreens(long screenGroupNum) {
			return ApiRows.List(new ScreenFilter { ScreenGroupNum=screenGroupNum }).OrderBy(x => x.ScreenGroupOrder).ThenBy(x => x.ScreenNum).ToList();
		}

		///<summary>ScreenPats.GetForScreenGroup.</summary>
		public static List<ScreenPat> GetPatients(long screenGroupNum) {
			return ApiRows.List(new ScreenPatFilter { ScreenGroupNum=screenGroupNum }).OrderBy(x => x.ScreenPatNum).ToList();
		}
	}
}
