// CLAIMS-MOVE-7 (docs/specs/claims-move-program.md, sections 4.3, 4.5 and 6): Edit Claim, the Claim Procedure window and the insurance payment
// windows through the OpenPMS API: the claim saved (saveClaimEdit) or split (splitClaim), a claim procedure saved (saveClaimProc) or deleted
// (deleteClaimProc), an insurance payment made, changed or deleted (createClaimPayment, updateClaimPayment, deleteClaimPayment), claims attached to
// or detached from it and their order (attachClaimsToClaimPayment, detachClaimsFromClaimPayment, setClaimPaymentRowOrder), and a claim tracking
// entry changed (updateClaimTracking). Each write on a row sends the row's ETag, read with its get operation just before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region Edit Claim
		///<summary>The claim's ETag, read now (getClaim).</summary>
		internal static string GetClaimETag(long claimNum) {
			return Send<Claim>(new ApiCall(ApiOperations.GetClaim) { PathValues=PathClaim(claimNum) }).ETag;
		}

		///<summary>saveClaimEdit with the claim's ETag read now: jsonObjectSave is a ClaimEditSave (as JSON, so a blank date is sent as null, which
		///clears it); the API's questions are asked through funcAsk and the request sent again with the answers. Null when staff cancelled a question.
		///Throws ApiException.</summary>
		///context (CLAIMS-MOVE-13, S12): ContextNextInsuranceRecalc for Edit Claim's OK recalculating the next insurance's claims; null for the
		///save as published.
		public static Claim? SaveClaimEdit(long claimNum,JsonObject jsonObjectSave,Func<ApiQuestion,string?> funcAsk,string? context=null) {
			ApiResponse<Claim>? apiResponse=SaveClaimEditAnswered(claimNum,jsonObjectSave,funcAsk,context);
			return apiResponse==null ? null : (apiResponse.Value ?? new Claim());
		}

		///<summary>SaveClaimEdit with the whole answer, its ETag among it (SEAT-DATE-2: Edit Claim's seat buttons make their call with the ETag the
		///save answered, section 9). Null when staff cancelled a question. Throws ApiException.
		///eTagRead: the ETag of the row the caller compared its own with (CLAIM-SEEN); null reads it now. apiNamedScreen: what the save shall answer with (ApiResponse.Screen); null: as the
		///open window says.</summary>
		public static ApiResponse<Claim>? SaveClaimEditAnswered(long claimNum,JsonObject jsonObjectSave,Func<ApiQuestion,string?> funcAsk,string? context=null,
			string? eTagRead=null,ApiNamedScreen? apiNamedScreen=null)
		{
			string eTag=eTagRead??GetClaimETag(claimNum);
			return SendAnswering(dictAnswers => {
				JsonObject jsonObjectBody=(JsonObject)jsonObjectSave.DeepClone();
				if(dictAnswers!=null) {
					JsonObject jsonObjectAnswers=new JsonObject();
					foreach(KeyValuePair<string,string> pair in dictAnswers) {
						jsonObjectAnswers[pair.Key]=pair.Value;
					}
					jsonObjectBody["Answers"]=jsonObjectAnswers;
				}
				return Send<Claim>(new ApiCall(ApiOperations.SaveClaimEdit) { PathValues=PathClaim(claimNum),IfMatch=eTag,Body=jsonObjectBody,
					Query=QueryContext(context),Screen=apiNamedScreen });
			},funcAsk);
		}

		///<summary>splitClaim: the procedures leave the claim for a new claim, as the program's InsertSplitClaim makes it. Throws ApiException (409 when
		///a procedure is not on the claim, has a payment, or would leave the claim empty).</summary>
		public static ClaimSplitResult SplitClaim(long claimNum,List<long> listProcNums) {
			return SaveMoney<ClaimSplitResult>(new object(),ApiOperations.SplitClaim,PathClaim(claimNum),new SplitClaimRequest { ProcNums=Distinct(listProcNums) },
				funcIsThere:(x,_) => (x?.NewClaim?.ClaimNum??0)==0 || IsThere(ApiOperations.GetClaim,PathClaim(x!.NewClaim.ClaimNum!.Value)))!.Value ?? new ClaimSplitResult();
		}

		///<summary>postCanadianEob: staff post the EOB that the form of a Canadian carrier's answer shows. etransNum: the transaction whose form is open. Throws ApiException, for a refusal in the form's own
		///words.</summary>
		public static CanadianOutcome PostCanadianEob(long etransNum,CanadianMessage canadianMessage) {
			return SaveMoney<CanadianOutcome>(new object(),ApiOperations.PostCanadianEob,new Dictionary<string,long> { { "EtransNum",etransNum } },new PostCanadianEobRequest { Message=canadianMessage })!.Value
				??new CanadianOutcome();
		}
		#endregion Edit Claim

		#region Claim procedures
		private static Dictionary<string,long> PathClaimProc(long claimProcNum) {
			return new Dictionary<string,long> { { "ClaimProcNum",claimProcNum } };
		}

		///<summary>saveClaimProc with the row's ETag read now (getClaimProc): jsonObjectUpdate is a ClaimProcUpdate (as JSON: a blank date is null).
		///CLAIMS-MOVE-13 (e404dcf): the API's questions (the overpaid Warn, overpaid_procedures) asked through funcAsk and the request sent again with
		///the Answers (null when staff cancelled a question); context ContextProcEdit for the window opened from Edit Procedure's insurance grid.
		///Throws ApiException (422 for the overpaid Block, 403 for ProcEdit's NoPermissionProc). actionRead gets the row as it is stored, read with its ETag, and throws when it is not to be written over.</summary>
		public static ClaimProc? SaveClaimProc(long claimProcNum,JsonObject jsonObjectUpdate,Func<ApiQuestion,string?>? funcAsk=null,string? context=null,Action<ClaimProc>? actionRead=null) {
			Dictionary<string,long> dictPath=PathClaimProc(claimProcNum);
			ApiResponse<ClaimProc> apiResponseRead=Send<ClaimProc>(new ApiCall(ApiOperations.GetClaimProc) { PathValues=dictPath });
			actionRead?.Invoke(apiResponseRead.Value??new ClaimProc());
			string eTag=apiResponseRead.ETag;
			Func<Dictionary<string,string>?,ClaimProc> funcSend=dictAnswers => {
				JsonObject jsonObjectBody=(JsonObject)jsonObjectUpdate.DeepClone();
				if(dictAnswers!=null) {
					JsonObject jsonObjectAnswers=new JsonObject();
					foreach(KeyValuePair<string,string> pair in dictAnswers) {
						jsonObjectAnswers[pair.Key]=pair.Value;
					}
					jsonObjectBody["Answers"]=jsonObjectAnswers;
				}
				return Send<ClaimProc>(new ApiCall(ApiOperations.SaveClaimProc) { PathValues=dictPath,IfMatch=eTag,Body=jsonObjectBody,
					Query=QueryContext(context) }).Value ?? new ClaimProc();
			};
			if(funcAsk==null) {
				return funcSend(null);//No asker: a question is a refusal, thrown as it comes.
			}
			return SendAnswering(funcSend,funcAsk);
		}

		///<summary>deleteClaimProc with the row's ETag read now. context (CLAIMS-MOVE-11): the caller's case when the program checks other permissions
		///in it (ContextAddEstimateCancel, ContextOverpaidUnderpaid, ContextNewClaimIncompleteProcedures, ContextInsuranceAdjustment); null for the
		///delete as published. opener (CLAIMS-MOVE-13): with ContextClaimProcWindow, ContextProcEdit for the window opened from Edit Procedure's
		///insurance grid, OpenerEraClaimPay for the one opened from an ERA's payment. isInsEditLog (MA-ROUTE-INS): with ContextInsuranceAdjustment, the API writes the coverage's edit log too. Throws ApiException (409 with the
		///program's words when refused).</summary>
		public static void DeleteClaimProc(long claimProcNum,string? context=null,string? opener=null,bool isInsEditLog=false,Action<ClaimProc>? actionRead=null) {
			Dictionary<string,long> dictPath=PathClaimProc(claimProcNum);
			ApiResponse<ClaimProc> apiResponseRead=Send<ClaimProc>(new ApiCall(ApiOperations.GetClaimProc) { PathValues=dictPath });
			actionRead?.Invoke(apiResponseRead.Value??new ClaimProc());//SaveClaimProc
			string eTag=apiResponseRead.ETag;
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteClaimProc) { PathValues=dictPath,IfMatch=eTag,Query=QueryContext(context,opener,isInsEditLog) });
		}
		#endregion Claim procedures

		#region Insurance payments
		private static Dictionary<string,long> PathClaimPayment(long claimPaymentNum) {
			return new Dictionary<string,long> { { "ClaimPaymentNum",claimPaymentNum } };
		}

		///<summary>actionRead: SaveClaimProc.</summary>
		internal static string GetClaimPaymentETag(long claimPaymentNum,Action<ClaimPayment>? actionRead=null) {
			ApiResponse<ClaimPayment> apiResponseRead=Send<ClaimPayment>(new ApiCall(ApiOperations.GetClaimPayment) { PathValues=PathClaimPayment(claimPaymentNum) });
			actionRead?.Invoke(apiResponseRead.Value??new ClaimPayment());
			return apiResponseRead.ETag;
		}

		///<summary>createClaimPayment: a payment with nothing attached (partial), as the program's insert. jsonObjectCreate is a ClaimPaymentToCreate.
		///Throws ApiException.</summary>
		public static ClaimPayment CreateClaimPayment(JsonObject jsonObjectCreate,object? saved=null) {
			return SaveMoney<ClaimPayment>(saved??new object(),ApiOperations.CreateClaimPayment,null,jsonObjectCreate,isNew:true,funcIsThere:(x,_) => IsClaimPaymentAsSent(ApiOperations.CreateClaimPayment,x?.ClaimPaymentNum,jsonObjectCreate))!.Value ?? new ClaimPayment();
		}

		///<summary>updateClaimPayment with the payment's ETag read now: jsonObjectUpdate is a ClaimPaymentToUpdate. context (CLAIMS-MOVE-13, S8):
		///ContextDepositEdit for Edit Deposit's save, delete and detach (DepositNum alone, DepositSlips only); null for the update as published. With AutoDeposit it may make a deposit (SaveMoney, isNew).
		///Throws ApiException. actionRead: SaveClaimProc.</summary>
		public static ClaimPayment? UpdateClaimPayment(long claimPaymentNum,JsonObject jsonObjectUpdate,string? context=null,object? saved=null,Action<ClaimPayment>? actionRead=null) {
			return SaveMoney<ClaimPayment>(saved??new object(),ApiOperations.UpdateClaimPayment,PathClaimPayment(claimPaymentNum),jsonObjectUpdate,funcReadETag:() => GetClaimPaymentETag(claimPaymentNum,actionRead),
				isNew:jsonObjectUpdate.ContainsKey("AutoDeposit"),listQuery:QueryContext(context),funcIsThere:(_,__) => IsClaimPaymentAsSent(ApiOperations.UpdateClaimPayment,claimPaymentNum,jsonObjectUpdate))!.Value;
		}

		///<summary>deleteClaimPayment with the payment's ETag read now: the program's delete (its claim procedures detached, an automatic deposit
		///removed, the security log). Throws ApiException (409 while an EOB is attached or the payment is on a deposit). isWithEobs: the EOBs of a
		///payment that this user has just made go with it. actionRead: SaveClaimProc.</summary>
		public static void DeleteClaimPayment(long claimPaymentNum,bool isWithEobs=false,Action<ClaimPayment>? actionRead=null) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteClaimPayment) { PathValues=PathClaimPayment(claimPaymentNum),
				IfMatch=GetClaimPaymentETag(claimPaymentNum,actionRead),Query=isWithEobs ? new[] { new KeyValuePair<string,string>("DeleteEobs","true") } : null });
		}

		///<summary>deleteClaimPayment's refusal in the program's words (the detail has them).</summary>
		public const string CodeClaimPaymentDeleteRefused="claimpayment_delete_refused";
		///<summary>The setting for how long after it was entered a new payment may be deleted together with its EOBs, in hours; the user who entered it may do so until they sign out, also after that.</summary>
		public const string KeyClaimPaymentCancelHours="Workflow.ClaimPayments.CancelHours";

		///<summary>KeyClaimPaymentCancelHours as it is set now; null when this user or this server does not give it. Never throws ApiException: it is read for a text alone.</summary>
		public static int? ReadClaimPaymentCancelHours() {
			try {
				JsonElement jsonElementValues=Send<SystemSettingValues>(new ApiCall(ApiOperations.GetSettingValues) {
					Query=new[] { new KeyValuePair<string,string>("Part",ApiSettingsParts.Workflow) } }).Value!.Values;
				return jsonElementValues.ValueKind==JsonValueKind.Object && jsonElementValues.TryGetProperty(KeyClaimPaymentCancelHours,out JsonElement jsonElement)
					&& jsonElement.ValueKind==JsonValueKind.Number && jsonElement.TryGetInt32(out int hours) && hours>=0 ? hours : (int?)null;
			}
			catch(ApiException ex) {
				ApiLog.Write("The hours for the delete of a new insurance payment could not be read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>attachClaimsToClaimPayment with the payment's ETag read now: the claims' received, unattached rows attached as the batch window
		///attaches them. Throws ApiException.</summary>
		public static ClaimPayment? AttachClaimsToClaimPayment(long claimPaymentNum,List<long> listClaimNums) {
			return Send<ClaimPayment>(new ApiCall(ApiOperations.AttachClaimsToClaimPayment) { PathValues=PathClaimPayment(claimPaymentNum),
				IfMatch=GetClaimPaymentETag(claimPaymentNum),Body=new AttachClaimsToClaimPaymentRequest { ClaimNums=Distinct(listClaimNums) } }).Value;
		}

		///<summary>detachClaimsFromClaimPayment with the payment's ETag read now: the claims' rows leave the payment as the program detaches them.
		///Throws ApiException (409 while the payment is on a deposit).</summary>
		public static ClaimPayment? DetachClaimsFromClaimPayment(long claimPaymentNum,List<long> listClaimNums) {
			return Send<ClaimPayment>(new ApiCall(ApiOperations.DetachClaimsFromClaimPayment) { PathValues=PathClaimPayment(claimPaymentNum),
				IfMatch=GetClaimPaymentETag(claimPaymentNum),Body=new DetachClaimsFromClaimPaymentRequest { ClaimNums=Distinct(listClaimNums) } }).Value;
		}

		///<summary>createClaimPaymentBatch with the program's selection (G22): the partial payment Finalize Payment (Edit Claim's Batch and This Claim
		///Only) and Create Check (Unfinalized Insurance Payments) make, its rows attached as ClaimProcs.AttachAllOutstandingToPayment attaches them and
		///CheckAmt their paid total. clinicNum null: the claim's clinic. source (CLAIMS-MOVE-11): SourceUnfinalizedInsPay for Create Check, for its own
		///nothing to attach words; null for Edit Claim's. jsonArrayClaimProcs: the claim's rows as the window shows them, only for an API that takes them.
		///Throws ApiException (409 nothing_to_attach and the program's refusals in its words; 412 when one of those rows was changed since).</summary>
		public static ClaimPayment CreateClaimPaymentBatchFinalize(long finalizeClaimNum,bool isThisClaimOnly,long? clinicNum,string? source=null,JsonArray? jsonArrayClaimProcs=null,
			object? saved=null)
		{
			JsonObject body=(JsonObject)JsonSerializer.SerializeToNode(new CreateClaimPaymentBatchRequest {
				FinalizeClaimNum=finalizeClaimNum,ThisClaimOnly=isThisClaimOnly ? true : (bool?)null,ClinicNum=clinicNum,
				Source=string.IsNullOrEmpty(source) ? null : source },ApiJson.Options)!;
			if(jsonArrayClaimProcs!=null) {
				body["ClaimProcs"]=jsonArrayClaimProcs.DeepClone();//sent again after a lost answer, it is put into a body once more
			}
			return SaveMoney<ClaimPayment>(saved??new object(),ApiOperations.CreateClaimPaymentBatch,null,body,funcIsThere:(x,_) => IsClaimPaymentThere(x?.ClaimPaymentNum))!.Value ?? new ClaimPayment();
		}

		///<summary>setClaimPaymentRowOrder: each listed claim's rows on the payment get its row (ClaimProcs.SetPaymentRow); claims not listed keep
		///theirs. Nothing is sent for an empty list.</summary>
		public static void SetClaimPaymentRowOrder(long claimPaymentNum,List<(long claimNum,int paymentRow)> listRows) {
			List<SetClaimPaymentRowOrderRequestRowsItem> listItems=listRows.Where(x => x.claimNum>0)
				.Select(x => new SetClaimPaymentRowOrderRequestRowsItem { ClaimNum=x.claimNum,PaymentRow=x.paymentRow }).ToList();
			if(listItems.Count==0) {
				return;
			}
			Send<ApiEmpty>(new ApiCall(ApiOperations.SetClaimPaymentRowOrder) { PathValues=PathClaimPayment(claimPaymentNum),
				Body=new SetClaimPaymentRowOrderRequest { Rows=listItems } });
		}
		#endregion Insurance payments

		#region Claim tracking
		///<summary>updateClaimTracking with the entry's ETag read now (getClaimTracking). Throws ApiException. actionRead: SaveClaimProc.</summary>
		public static ClaimTracking? UpdateClaimTracking(long claimTrackingNum,ClaimTrackingUpdate claimTrackingUpdate,Action<ClaimTracking>? actionRead=null) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "ClaimTrackingNum",claimTrackingNum } };
			ApiResponse<ClaimTracking> apiResponseRead=Send<ClaimTracking>(new ApiCall(ApiOperations.GetClaimTracking) { PathValues=dictPath });
			actionRead?.Invoke(apiResponseRead.Value??new ClaimTracking());
			return Send<ClaimTracking>(new ApiCall(ApiOperations.UpdateClaimTracking) { PathValues=dictPath,IfMatch=apiResponseRead.ETag,Body=claimTrackingUpdate }).Value;
		}
		#endregion Claim tracking
	}
}
