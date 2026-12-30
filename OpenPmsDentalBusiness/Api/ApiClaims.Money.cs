// CLAIMS-MOVE (docs/specs/unfinished-ledger-saves.md, "What every window says"): the saves of the claims area that write money, each kept with its Idempotency-Key while no answer came, as the ledger's are
// (LedgerCalls.Save): pressed again, it is the same save, which the API finishes or answers as it did the first time, and nothing is there twice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>What tells one save from another: the same operation on the same record with the same content.</summary>
		private static string GetSignature(ApiOperation apiOperation,Dictionary<string,long>? dictPath,JsonObject body,IReadOnlyList<KeyValuePair<string,string>>? listQuery=null) {
			return apiOperation.OperationId+" "+string.Join(",",(dictPath??new Dictionary<string,long>()).Select(x => Procs.ProcedureCalls.ToText(x.Value)))
				+" "+string.Join("&",(listQuery??Array.Empty<KeyValuePair<string,string>>()).Select(x => x.Key+"="+x.Value))+" "+body.ToJsonString();
		}

		///<summary>For SaveMoney's funcIsThere: throws 404 when the record is gone.</summary>
		private static bool IsThere(ApiOperation apiOperationRead,Dictionary<string,long> dictPath) {
			Send<JsonObject>(new ApiCall(apiOperationRead) { PathValues=dictPath });
			return true;
		}

		private static bool IsClaimPaymentThere(long? claimPaymentNum) {
			return claimPaymentNum==null || claimPaymentNum==0 || IsThere(ApiOperations.GetClaimPayment,PathClaimPayment(claimPaymentNum.Value));
		}

		///<summary>With the amount, the date and the check number that were sent: somebody can have corrected it since, which it throws (MoneySaves.MakeChangedSince). Throws 404 when it is gone.</summary>
		private static bool IsClaimPaymentAsSent(ApiOperation apiOperation,long? claimPaymentNum,JsonObject body) {
			if(claimPaymentNum==null || claimPaymentNum==0) {
				return true;
			}
			ClaimPayment? claimPayment=Send<ClaimPayment>(new ApiCall(ApiOperations.GetClaimPayment) { PathValues=PathClaimPayment(claimPaymentNum.Value) }).Value;
			if(claimPayment==null) {
				return true;
			}
			bool isAsSent=(claimPayment.CheckAmt==null || body["CheckAmt"]==null || claimPayment.CheckAmt==(decimal)body["CheckAmt"]!)
				&& (claimPayment.CheckDate==null || body["CheckDate"]==null || claimPayment.CheckDate.Value.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)==(string)body["CheckDate"]!)
				&& (claimPayment.CheckNum==null || body["CheckNum"]==null || claimPayment.CheckNum.Trim()==((string)body["CheckNum"]!).Trim());
			if(isAsSent) {
				return true;
			}
			System.Globalization.CultureInfo cultureInfo=System.Globalization.CultureInfo.CurrentCulture;
			throw Ledger.MoneySaves.MakeChangedSince(apiOperation,Lans.g("FormClaimPayEdit","Amount")+" "+(claimPayment.CheckAmt??0).ToString("n",cultureInfo)+", "+Lans.g("FormClaimPayEdit","Date")+" "
				+claimPayment.CheckDate?.ToString("d",cultureInfo)+", "+Lans.g("FormClaimPayEdit","Check #")+" "+claimPayment.CheckNum);
		}

		///<summary>The API looked at this very save and refused it, so nothing of it is there: with its key, one that was done would have been answered. Anything else says nothing of an earlier try with the same key:
		///it never went out, the sign-in or the right was missing, or another save had the record.</summary>
		private static bool IsSaveRefused(ApiException apiException) {
			return new[] { 400,404,409,412,422 }.Contains(apiException.Status) && !apiException.IsRecordBusy && !apiException.IsMaybeSaved && !Ledger.MoneySaves.IsAnotherUnfinished(apiException.Status,apiException.Code);
		}

		///<summary>Of the saves whose record shows what became of an earlier one, and whose unfinished ones keep the API from taking another: the claim, the insurance payment. "" for the rest: an ERA has many claims,
		///and Resend comes after a save of its claim each time.</summary>
		private static string GetRecord(ApiOperation apiOperation,Dictionary<string,long>? dictPath) {
			return dictPath!=null && new[] { ApiOperations.ReceiveClaimPayment,ApiOperations.SplitClaim,ApiOperations.UpdateClaimPayment }.Any(x => x.OperationId==apiOperation.OperationId)
				? string.Join(",",dictPath.Select(x => x.Key+"="+Procs.ProcedureCalls.ToText(x.Value))) : "";
		}

		///<summary>One save of money. The same one sent again, after a try that got no answer, goes with that try's key, from whichever window (ApiKeptSaves.GetUnsettled): createClaimPayment has no other
		///guard against a second insurance payment. saved: what the window saves, which stays the same when its button is pressed again; a bare new object() where it has none. body: without Answers. funcAsk: as for SendAnswering; null: none are asked. funcReadETag: called for a new save only: one that is sent
		///again goes with the ETag it had. isNew: something is made; changed since a try that got no answer, it goes with that one's key, so that the API refuses it and never makes a second one.
		///funcIsThere: whether what the answer names (null for an operation that answers with nothing) is still there, given ApiKeptSave.NumsBefore, which funcNumsBefore gives when the save is new, after funcReadETag; asked only of an answer to the key of an earlier try (MoneySaves.CheckStillThere). isTellingEarlier: staff are told when it went as an earlier one of another window (MoneySaves.GetTextOfEarlier). answersIn: the member of the body that has the Answers, "" for the body itself. Null when a question was cancelled. Throws ApiException.</summary>
		private static ApiResponse<T>? SaveMoney<T>(object saved,ApiOperation apiOperation,Dictionary<string,long>? dictPath,object? body,Func<ApiQuestion,string?>? funcAsk=null,Func<string>? funcReadETag=null,
			bool isNew=false,string answersIn="",IReadOnlyList<KeyValuePair<string,string>>? listQuery=null,bool isTellingEarlier=true,
			Func<T?,IReadOnlyCollection<long>?,bool>? funcIsThere=null,Func<IReadOnlyCollection<long>?>? funcNumsBefore=null) where T:class
		{
			ApiSession apiSession=GetSession();
			JsonObject jsonObjectBody=body==null ? new JsonObject() : body as JsonObject??Procs.ProcedureCalls.ToBody(body);
			string signature=GetSignature(apiOperation,dictPath,jsonObjectBody,listQuery);
			string record=GetRecord(apiOperation,dictPath);
			ApiKeptSave? apiKeptSaveOfWindow=apiSession.KeptSaves.Get(saved);
			if(apiKeptSaveOfWindow!=null && apiSession.KeptSaves.IsSettledByRecord(apiKeptSaveOfWindow)) {
				apiSession.KeptSaves.Forget(saved);
				apiKeptSaveOfWindow=null;
			}
			ApiKeptSave? apiKeptSaveUnsettled=apiSession.KeptSaves.GetUnsettled(signature);//a window's own can also be one that was only busy, of which nothing is there
			ApiKeptSave? apiKeptSaveFound=apiKeptSaveUnsettled??apiKeptSaveOfWindow;
			bool isEarlier=isTellingEarlier && apiKeptSaveFound!=null && apiKeptSaveOfWindow==null;
			ApiKeptSave? apiKeptSaveOther=null;//sent before without an answer, and what is saved was changed since
			ApiKeptSave apiKeptSave;
			if(apiKeptSaveFound!=null && apiKeptSaveFound.Signature==signature) {
				apiKeptSave=apiKeptSaveFound;
			}
			else {
				apiKeptSaveOther=isNew && apiKeptSaveFound!=null && apiKeptSaveFound.Signature.StartsWith(apiOperation.OperationId+" ",StringComparison.Ordinal) ? apiKeptSaveFound : null;
				apiKeptSave=new ApiKeptSave(signature,funcReadETag?.Invoke()??"",jsonObjectBody,apiKeptSaveOther?.IdempotencyKey);
				apiKeptSave.NumsBefore=funcNumsBefore?.Invoke();
			}
			ApiResponse<T> SendOnce(Dictionary<string,string>? dictAnswers) {
				if(dictAnswers!=null) {//Refused with a question, so nothing was done with its key: the answered request is another one, with a key of its own.
					JsonObject jsonObjectAnswered=(JsonObject)apiKeptSave.Body.DeepClone();
					JsonObject jsonObjectOf=answersIn=="" ? jsonObjectAnswered : (JsonObject)jsonObjectAnswered[answersIn]!;
					JsonObject jsonObjectAnswers=jsonObjectOf["Answers"] as JsonObject??new JsonObject();
					jsonObjectOf["Answers"]=jsonObjectAnswers;
					foreach(KeyValuePair<string,string> pair in dictAnswers) {
						jsonObjectAnswers[pair.Key]=pair.Value;
					}
					apiKeptSave=new ApiKeptSave(signature,apiKeptSave.ETag,jsonObjectAnswered) { NumsBefore=apiKeptSave.NumsBefore };
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,new ApiCall(apiOperation) { PathValues=dictPath,Body=body==null ? null : apiKeptSave.Body,
						IfMatch=apiKeptSave.ETag=="" ? null : apiKeptSave.ETag,Query=listQuery });
					if(funcIsThere!=null && apiKeptSave.IdempotencyKey==apiKeptSaveUnsettled?.IdempotencyKey) {
						Ledger.MoneySaves.CheckStillThere(apiOperation,() => funcIsThere(apiResponse.Value,apiKeptSave.NumsBefore));
					}
					apiSession.KeptSaves.Forget(saved);
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
					if(apiKeptSave.IdempotencyKey!=apiKeptSaveFound?.IdempotencyKey) {//the answer to an old key can be the stored one of that time, which says nothing of another save since
						apiSession.KeptSaves.SettleRecord(record);
					}
					if(isEarlier) {
						Ledger.MoneySaves.ActionTellEarlier?.Invoke(Ledger.MoneySaves.GetTextOfEarlier());
					}
					return apiResponse;
				}
				catch(ApiException ex) when(ex.Code==Ledger.LedgerCalls.CodeIdempotencyMismatch && apiKeptSaveOther!=null) {
					apiSession.KeptSaves.Keep(saved,apiKeptSaveOther);//it is there: a third try must not make a second one either
					throw;
				}
				catch(ApiException ex) when(isNew && Ledger.LedgerCalls.IsPartThere(ex)) {
					apiSession.KeptSaves.Keep(saved,apiKeptSave);//part of it is there: a new key would make a second one
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:ex.Code==Ledger.LedgerCalls.CodeSaveClosed,record);//a person has settled it: another window may mean a new one
					throw;
				}
				catch(ApiException ex) when(ex.Code==Ledger.MoneySaves.CodeChangedSince && apiOperation.OperationId!=ApiOperations.UpdateClaimPayment.OperationId) {
					apiSession.KeptSaves.Keep(saved,apiKeptSave);
					throw;
				}
				catch(ApiException ex) when(ex.Code==Ledger.MoneySaves.CodeDeletedSince || ex.Code==Ledger.MoneySaves.CodeChangedSince) {//an update makes no second one: the next is compared with what the window read
					apiSession.KeptSaves.Forget(saved);
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
					throw;
				}
				catch(ApiException ex) {
					if(apiKeptSave.IdempotencyKey==apiKeptSaveUnsettled?.IdempotencyKey && (ex is ApiUnavailableException || ex.IsRecordBusy)) {
						ex.IsEarlierTryLost=true;//also from a new window: this try did nothing, and the first one may be done
					}
					bool isMaybeUnfinished=Ledger.MoneySaves.IsMaybeUnfinishedSave(ex);
					if(isMaybeUnfinished || IsSaveRefused(ex)) {
						apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:!isMaybeUnfinished,record);
					}
					throw;
				}
			}
			return funcAsk==null ? SendOnce(null) : SendAnswering<ApiResponse<T>>(SendOnce,funcAsk);
		}
	}
}
