// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C4): what the messages to Canada's claim networks, and the forms of their answers, need of the transactions, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbCarrier=OpenPmsDentalBusiness.Carrier;
using DbEtrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class CanadaRows {
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Claims);
		}

		///<summary>In the order of their numbers.</summary>
		public static List<DbEtrans> GetEtranssOfClaim(long claimNum) {
			return claimNum<=0 ? new List<DbEtrans>() : ApiRows.List(new EtransFilter { ClaimNum=claimNum }).OrderBy(x => x.EtransNum).ToList();
		}

		///<summary>The messages with this sequence number (field A02), in the order of their numbers: a claim's, and its reversal's, which goes under the same one.</summary>
		public static List<DbEtrans> GetEtranssOfNumber(int officeSequenceNumber) {
			return officeSequenceNumber<=0 ? new List<DbEtrans>() : ApiRows.List(new SequenceNumberFilter { OfficeSequenceNumber=officeSequenceNumber }).OrderBy(x => x.EtransNum).ToList();
		}

		///<summary>The CDAnet carriers that a request went to before.</summary>
		public static List<DbCarrier> GetCarriersAskedBefore() {
			return ApiRows.List(new CanadianRequestsFilter());
		}

		private sealed class SequenceNumberFilter:ApiRowFilter<DbEtrans> {
			public long? OfficeSequenceNumber { get; set; }

			public override void Fill(ApiRowQuery apiRowQuery) {
				apiRowQuery.Add(nameof(OfficeSequenceNumber),OfficeSequenceNumber);
			}
		}

		private sealed class CanadianRequestsFilter:ApiRowFilter<DbCarrier> {
			public override void Fill(ApiRowQuery apiRowQuery) {
				apiRowQuery.Add("WithCanadianRequests",true);
			}
		}
	}
}
