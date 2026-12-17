// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G22): Finalize Payment (Edit Claim's Batch and This Claim Only) and Create Check
// (Unfinalized Insurance Payments) with the claims area served: createClaimPaymentBatch makes the partial payment with the program's selection and
// attaches the outstanding rows as ClaimProcs.AttachAllOutstandingToPayment does; the payment windows after it are the claim payment operations
// already routed (CLAIMS-MOVE-7), and the date finalized is finalizeClaimPaymentDates (G17).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimsPaymentRouted {
		///<summary>The program's Finalize Payment and Create Check before their windows (ClaimPayments.Insert, AttachAllOutstandingToPayment, the
		///CheckAmt update) through createClaimPaymentBatch: finalizeClaimNum the claim it is finalized from, isThisClaimOnly for This Claim Only,
		///clinicNum Create Check's row's clinic (null: the claim's). The payment read back (funcRead) with its CheckAmt; null with errorText in the
		///API's words when it refused (nothing made: no row to attach, Batch Insurance only, no received payment). source (CLAIMS-MOVE-11):
		///ApiClaims.SourceUnfinalizedInsPay from Create Check, whose nothing to attach words name its own preference.</summary>
		public static ClaimPayment? CreateFinalizePayment(long finalizeClaimNum,bool isThisClaimOnly,long? clinicNum,Func<long,ClaimPayment?> funcRead,
			out string errorText,string? source=null)
		{
			errorText="";
			Api.ClaimPayment claimPaymentApi;
			try {
				claimPaymentApi=ApiClaims.CreateClaimPaymentBatchFinalize(finalizeClaimNum,isThisClaimOnly,clinicNum,source);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: createClaimPaymentBatch (finalize claim "+finalizeClaimNum.ToString(CultureInfo.InvariantCulture)
					+(isThisClaimOnly ? ", this claim only" : "")+") refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return null;
			}
			long claimPaymentNum=claimPaymentApi.ClaimPaymentNum??0;
			ClaimPayment? claimPayment=claimPaymentNum>0 ? funcRead(claimPaymentNum) : null;
			if(claimPayment==null) {
				errorText=Lans.g("ClaimsPaymentRouted","The OpenPMS API made the insurance payment, but it could not be read.");
				return null;
			}
			if(claimPaymentApi.CheckAmt!=null) {
				claimPayment.CheckAmt=(double)claimPaymentApi.CheckAmt.Value;//The attached rows' paid total, as the program sets it.
			}
			return claimPayment;
		}
	}
}
