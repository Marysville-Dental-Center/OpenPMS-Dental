// CLAIMS-MOVE-7 follow-up (docs/specs/claims-move-program.md, G22): Finalize Payment (Edit Claim's Batch and This Claim Only) and Create Check
// (Unfinalized Insurance Payments) with the claims area served: createClaimPaymentBatch makes the partial payment with the program's selection and
// attaches the outstanding rows as ClaimProcs.AttachAllOutstandingToPayment does; the payment windows after it are the claim payment operations
// already routed (CLAIMS-MOVE-7), and the date finalized is finalizeClaimPaymentDates (G17).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimsPaymentRouted {
		///<summary>The addition of createClaimPaymentBatch that takes ClaimProcs. An API without it refuses the field.</summary>
		private const string FEATURE_BATCH_CLAIM_PROCS="BatchClaimProcs";

		///<summary>Whether createClaimPaymentBatch takes the claim's rows as the window shows them. False while the capabilities have not been read.</summary>
		public static bool IsBatchClaimProcsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,"/claimpayments",FEATURE_BATCH_CLAIM_PROCS);
		}

		///<summary>Tests only: what the API offers, in place of the sign-in's session.</summary>
		public static Func<SystemCapabilities?>? FuncGetCapabilitiesOverride { get; set; }

		///<summary>createClaimPaymentBatch's ClaimProcs: every row with the time the window knows it by. Null when there is none, or when the window does not know one of them (ClaimProcsSeen): a list
		///that lacks a row would look as if somebody else had added it.</summary>
		private static JsonArray? MakeBatchClaimProcs(IReadOnlyList<ClaimProc>? listClaimProcsShown) {
			if(listClaimProcsShown==null || listClaimProcsShown.Count==0 || listClaimProcsShown.Any(x => x.ClaimProcNum<=0 || x.SecDateTEdit.Year<1880)) {
				return null;
			}
			return new JsonArray(listClaimProcsShown.Select(x => (JsonNode)new JsonObject { ["ClaimProcNum"]=x.ClaimProcNum,
				["SecDateTEdit"]=JsonSerializer.SerializeToNode(PracticeClock.ToApiOrByThisComputer(x.SecDateTEdit),ApiJson.Options) }).ToArray());
		}

		///<summary>The program's Finalize Payment and Create Check before their windows (ClaimPayments.Insert, AttachAllOutstandingToPayment, the
		///CheckAmt update) through createClaimPaymentBatch: finalizeClaimNum the claim it is finalized from, isThisClaimOnly for This Claim Only,
		///clinicNum Create Check's row's clinic (null: the claim's). The payment read back (funcRead) with its CheckAmt; null with errorText in the
		///API's words when it refused (nothing made: no row to attach, Batch Insurance only, no received payment). source (CLAIMS-MOVE-11):
		///ApiClaims.SourceUnfinalizedInsPay from Create Check, whose nothing to attach words name its own preference. listClaimProcsShown: the claim's
		///rows as Edit Claim shows them, for an API that takes them (funcGetCapabilities, ApiConnection's when null), which says when somebody else
		///changed one; Create Check reads them only at the click, so it sends none.
		///funcAskAgain: MoneySaves.TryAgain: the button would find the claim changed and nothing to attach any more, so the same is sent again from its question; after No, errorText says where to look.</summary>
		public static ClaimPayment? CreateFinalizePayment(long finalizeClaimNum,bool isThisClaimOnly,long? clinicNum,Func<long,ClaimPayment?> funcRead,
			out string errorText,string? source=null,IReadOnlyList<ClaimProc>? listClaimProcsShown=null,Func<SystemCapabilities?>? funcGetCapabilities=null,
			Func<string,bool>? funcAskAgain=null)
		{
			errorText="";
			Api.ClaimPayment claimPaymentApi;
			try {
				JsonArray? jsonArrayClaimProcs=MakeBatchClaimProcs(listClaimProcsShown);
				if(jsonArrayClaimProcs!=null && !IsBatchClaimProcsServed((funcGetCapabilities??FuncGetCapabilitiesOverride??ApiConnection.GetCapabilities)())) {
					jsonArrayClaimProcs=null;
				}
				object saved=new object();
				claimPaymentApi=Api.Ledger.MoneySaves.TryAgain(() => ApiClaims.CreateClaimPaymentBatchFinalize(finalizeClaimNum,isThisClaimOnly,clinicNum,source,jsonArrayClaimProcs,saved),funcAskAgain);
			}
			catch(ApiException ex) when(funcAskAgain!=null && Api.Ledger.MoneySaves.IsMaybeUnfinished(ex)) {
				ApiLog.Write("CLAIMS-MOVE: createClaimPaymentBatch (finalize claim "+finalizeClaimNum.ToString(CultureInfo.InvariantCulture)+") may be done: "+ex.ToLogLine());
				errorText=Lans.g("ClaimsPaymentRouted","The insurance payment may be there already, marked as partial, with the claims attached to it. Look in a minute, before you make another one: in the claim's list of insurance "
					+"payments, or in Insurance Payments. Open it there to finish it.");
				return null;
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
