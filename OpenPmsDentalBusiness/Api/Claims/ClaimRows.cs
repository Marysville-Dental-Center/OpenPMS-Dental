// PLAIN-READS (docs/port-notes/PLAIN-READS.md): claims and the records of what was sent and received, as the plain readers of Claims and Etranss read them from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbEtrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Without a claim's attachments, as those readers. Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class ClaimRows {
		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbClaim> GetMany(IEnumerable<long> enumerableClaimNums) {
			return ApiRows.GetMany<DbClaim>(enumerableClaimNums.Where(x => x>0).Distinct().ToList());
		}

		///<summary>By the dates of their services.</summary>
		public static List<DbClaim> GetOfPatient(long patNum) {
			return ApiRows.List(new ClaimFilter { PatNum=patNum }).OrderBy(x => x.DateService).ThenBy(x => x.ClaimNum).ToList();
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbEtrans> GetEtranss(IEnumerable<long> enumerableEtransNums) {
			return ApiRows.GetMany<DbEtrans>(enumerableEtransNums.Where(x => x>0).Distinct().ToList());
		}
	}
}
