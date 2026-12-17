// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA windows' writers with the claims area served by the OpenPMS API that are
// not routed inside the program's data classes: a transaction's note (Edit Transaction, the ERA window's close) and the ERAs' missing summaries.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class ClaimsEraRouted {
		///<summary>With the claims area served, the transaction's note saved through updateEtransNote (with isEraWindowClosed, also what the ERA
		///window's close writes: the acknowledgement code, the ERA's summary, the security log); true then. False when not served: the program's own
		///writes run. Throws ApiException when the API refuses.</summary>
		public static bool SaveNote(Etrans etrans,bool isEraWindowClosed) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			ApiClaims.UpdateEtransNote(etrans.EtransNum,etrans.Note,isEraWindowClosed);
			return true;
		}

		///<summary>EtransL.AddMissingEtrans835s with the claims area served: addMissingEraSummaries makes them; true then (a refusal is logged: the
		///list shows the ERAs without the summaries the API could not make). False when not served.</summary>
		public static bool AddMissingSummaries(DateTime dateFrom,DateTime dateTo) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				int countMade=ApiClaims.AddMissingEraSummaries(dateFrom,dateTo);
				if(countMade>0) {
					ApiLog.Write("CLAIMS-MOVE: addMissingEraSummaries made "+countMade.ToString(CultureInfo.InvariantCulture)+" ERA summaries.");
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: addMissingEraSummaries refused: "+ex.ToLogLine());
			}
			return true;
		}
	}
}
