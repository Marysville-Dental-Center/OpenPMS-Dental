// PREDET-2 (docs/specs/predetermination-decision.md): the program's way to the OpenPMS API's predeterminations: a client for this sign-in's
// session when the computer has an API address (null when it has none: the Predet column is hidden and Open Dental's [PreAuth] behaviour stays),
// and a read off the UI thread. The decisions and states themselves are the API's (PredetClient); what they mean is PredetLogic's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Threading.Tasks;
using Task=System.Threading.Tasks.Task;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public static class PredetL {
		///<summary>A client for this sign-in's session, or null when this computer has no OpenPMS API address.</summary>
		public static PredetClient? CreateClient() {
			if(ApiConnection.GetAddress()==null) {
				return null;
			}
			return new PredetClient(ApiConnection.GetSession,ApiConnection.GetCapabilities,ApiConnection.GetAddressText());
		}

		///<summary>Whether the signed-in user may decide (the API checks it again on every decision).</summary>
		public static bool CanDecide() {
			return Security.IsAuthorized(EnumPermType.PredeterminationDecide,suppressMessage:true);
		}

		///<summary>The patient's states read on a worker thread; null when there is no API address. Never throws for the API's failures (the read
		///says why it is not shown). Design section 8 (F7): with the states, the procedures only declined treatment options hold, from the database
		///(PredetRead.DeclinedOnly), so the column, the marker, the reminder and the tag read them as the API's DeclinedOption.</summary>
		public static Task<PredetRead?> ReadAsync(long patNum) {
			PredetClient? predetClient=CreateClient();
			if(predetClient==null || patNum<=0) {
				return Task.FromResult<PredetRead?>(null);
			}
			return Task.Run<PredetRead?>(() => {
				PredetRead predetRead=predetClient.Read(patNum);
				if(predetRead.IsShown) {
					predetRead.DeclinedOnly=TreatPlanDeclines.GetDeclinedOnlyForPat(patNum);
				}
				return predetRead;
			});
		}
	}
}
