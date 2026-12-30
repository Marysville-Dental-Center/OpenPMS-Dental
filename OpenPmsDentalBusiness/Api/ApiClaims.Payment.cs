// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G23): Edit Claim's payment entry through the OpenPMS API: By Total, By Procedure
// (with a preauthorization's estimates), Supplemental and the payments typed into the grid (InPlace), through receiveClaimPayment with the claim's
// ETag; its questions (the insurance payment plan, the overpaid procedures, the allowed fees, the next insurance's claims) are asked back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>receiveClaimPayment with the claim's ETag, read now (getClaim) unless eTagRead has the one of what the window shows: the entry's rows written as the payment windows write them, with
		///ClaimPayEntry.SaveSideEffects; questions asked through funcAsk before anything is written. Null when a question was cancelled. Throws
		///ApiException (422 with the program's words, 409 row_changed for a typed row another user changed). actionVersionRead runs when the ETag is read: what
		///it reads of the claim is what the payment goes on, since a later change refuses the payment. saved: SaveMoney. eTagRead: for By Total, whose payment is a new row that nothing in the request tells from
		///one that is there already: a claim changed since the window read it refuses it.</summary>
		public static Claim? ReceiveClaimPayment(long claimNum,ClaimPaymentEntry claimPaymentEntry,Func<ApiQuestion,string?> funcAsk,Action? actionVersionRead=null,object? saved=null,string eTagRead="") {
			ApiResponse<Claim>? apiResponse;
			try {
				apiResponse=SaveMoney<Claim>(saved??new object(),ApiOperations.ReceiveClaimPayment,PathClaim(claimNum),claimPaymentEntry,funcAsk,() => {
					string eTag=eTagRead!="" ? eTagRead : GetClaimETag(claimNum);
					actionVersionRead?.Invoke();
					return eTag;
				},isNew:true);
			}
			catch(ApiPreconditionFailedException ex) when(eTagRead!="" && ex.UserDetail=="") {
				throw Ledger.MoneySaves.MakeClaimChanged(ex.RequestId);
			}
			return apiResponse==null ? null : apiResponse.Value??new Claim();
		}
	}
}
