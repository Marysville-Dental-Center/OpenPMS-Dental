// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G23): Edit Claim's payment entry through the OpenPMS API: By Total, By Procedure
// (with a preauthorization's estimates), Supplemental and the payments typed into the grid (InPlace), through receiveClaimPayment with the claim's
// ETag; its questions (the insurance payment plan, the overpaid procedures, the allowed fees, the next insurance's claims) are asked back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>receiveClaimPayment with the claim's ETag, read now (getClaim, or funcReadVersion of a window that reads the claim through the API): the entry's rows written as the payment windows write them, with
		///ClaimPayEntry.SaveSideEffects; questions asked through funcAsk before anything is written. Null when a question was cancelled. Throws
		///ApiException (422 with the program's words, 409 row_changed for a typed row another user changed). actionVersionRead runs when the ETag is read: what
		///it reads of the claim is what the payment goes on, since a later change refuses the payment. saved: SaveMoney. It throws MoneySaves.MakeClaimChanged when the claim's rows
		///are not as the window read them; a claim that is changed after that refuses the payment, which is said in the same words.
		///funcIsThere, funcNumsBefore: SaveMoney.</summary>
		public static Claim? ReceiveClaimPayment(long claimNum,ClaimPaymentEntry claimPaymentEntry,Func<ApiQuestion,string?> funcAsk,Action? actionVersionRead=null,object? saved=null,Func<string>? funcReadVersion=null,
			Func<IReadOnlyCollection<long>?,bool>? funcIsThere=null,Func<IReadOnlyCollection<long>?>? funcNumsBefore=null)
		{
			ApiResponse<Claim>? apiResponse;
			try {
				apiResponse=SaveMoney<Claim>(saved??new object(),ApiOperations.ReceiveClaimPayment,PathClaim(claimNum),claimPaymentEntry,funcAsk,() => {
					string eTag=funcReadVersion!=null ? funcReadVersion() : GetClaimETag(claimNum);
					actionVersionRead?.Invoke();
					return eTag;
				},isNew:true,funcIsThere:(_,x) => funcIsThere==null || funcIsThere(x),funcNumsBefore:funcNumsBefore);
			}
			catch(ApiPreconditionFailedException ex) when(actionVersionRead!=null && ex.UserDetail=="" && ex.Code!=Ledger.MoneySaves.CodeClaimChanged) {
				throw Ledger.MoneySaves.MakeClaimChanged(ex.RequestId);
			}
			return apiResponse==null ? null : apiResponse.Value??new Claim();
		}
	}
}
