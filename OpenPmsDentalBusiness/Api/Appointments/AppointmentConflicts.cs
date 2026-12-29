// READS-SETUP (docs/port-notes/READS-SETUP.md): the appointments that a refusal or an answer of the OpenPMS API names by their numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentConflicts {
		///<summary>By day and time. One that is gone since is passed over. Throws ApiException.</summary>
		public static List<Appointment> Get(IEnumerable<long> enumerableAptNums) {
			return ApiRows.GetMany<Appointment>(enumerableAptNums.Where(x => x>0).Distinct()).OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum).ToList();
		}

		///<summary>Whether mergeOperatories refused because appointments would overlap, and said which.</summary>
		public static bool IsIn(ApiException apiException) {
			return apiException.Code==ApiException.CodeAppointmentConflicts && apiException.AptNums.Count>0;
		}

		///<summary>What the window with the conflicts adds to its title when the refusal names fewer than there are, or "".</summary>
		public static string GetTitlePart(int countShown,int countAll) {
			if(countAll<=countShown) {
				return "";
			}
			return " ("+Lans.g("FormApptConflicts","the first")+" "+countShown.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("FormApptConflicts","of")+" "+countAll.ToString(CultureInfo.CurrentCulture)+")";
		}
	}
}
