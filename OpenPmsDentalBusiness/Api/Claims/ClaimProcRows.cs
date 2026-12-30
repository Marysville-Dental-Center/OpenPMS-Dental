// PLAIN-READS (docs/port-notes/PLAIN-READS.md): claim procedures as the plain readers of ClaimProcs read them from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class ClaimProcRows {
		///<summary>Whether the plain readers of claim procedures ask the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Claims);
		}

		///<summary>Of these patients, in the order of their numbers.</summary>
		public static List<DbClaimProc> GetOfPatients(IEnumerable<long> enumerablePatNums) {
			return List(new ClaimProcFilter { PatNums=ToKeys(enumerablePatNums) });
		}

		///<summary>Of these procedures. listClaimProcStatuses: null or empty for every status.</summary>
		public static List<DbClaimProc> GetOfProcedures(IEnumerable<long> enumerableProcNums,List<ClaimProcStatus>? listClaimProcStatuses=null) {
			return List(new ClaimProcFilter { ProcNums=ToKeys(enumerableProcNums),Statuses=listClaimProcStatuses==null || listClaimProcStatuses.Count==0 ? null : listClaimProcStatuses.Distinct().ToList() });
		}

		public static List<DbClaimProc> GetOfClaims(IEnumerable<long> enumerableClaimNums) {
			return List(new ClaimProcFilter { ClaimNums=ToKeys(enumerableClaimNums) });
		}

		private static List<long> ToKeys(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().ToList();
		}

		private static List<DbClaimProc> List(ClaimProcFilter claimProcFilter) {
			return ApiRows.List(claimProcFilter).OrderBy(x => x.ClaimProcNum).ToList();
		}
	}
}
