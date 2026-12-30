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
		///<summary>One save of money. The same one sent again, after a try that got no answer, goes with that try's key, from whichever window (ApiKeptSaves.GetUnsettled): createClaimPayment has no other
		///guard against a second insurance payment. saved: what the window saves, which stays the same when its button is pressed again; a bare new object() where it has none. body: without Answers. funcAsk: as for SendAnswering; null: none are asked. funcReadETag: called for a new save only: one that is sent
		///again goes with the ETag it had. isNew: something is made; changed since a try that got no answer, it goes with that one's key, so that the API refuses it and never makes a second one.
		///answersIn: the member of the body that has the Answers, "" for the body itself. Null when a question was cancelled. Throws ApiException.</summary>
		private static ApiResponse<T>? SaveMoney<T>(object saved,ApiOperation apiOperation,Dictionary<string,long>? dictPath,object? body,Func<ApiQuestion,string?>? funcAsk=null,Func<string>? funcReadETag=null,
			bool isNew=false,string answersIn="",IReadOnlyList<KeyValuePair<string,string>>? listQuery=null) where T:class
		{
			ApiSession apiSession=GetSession();
			JsonObject jsonObjectBody=body==null ? new JsonObject() : body as JsonObject??Procs.ProcedureCalls.ToBody(body);
			string signature=apiOperation.OperationId+" "+string.Join(",",(dictPath??new Dictionary<string,long>()).Select(x => Procs.ProcedureCalls.ToText(x.Value)))
				+" "+string.Join("&",(listQuery??Array.Empty<KeyValuePair<string,string>>()).Select(x => x.Key+"="+x.Value))+" "+jsonObjectBody.ToJsonString();
			ApiKeptSave? apiKeptSaveFound=apiSession.KeptSaves.GetUnsettled(signature)??apiSession.KeptSaves.Get(saved);
			ApiKeptSave? apiKeptSaveOther=null;//sent before without an answer, and what is saved was changed since
			ApiKeptSave apiKeptSave;
			if(apiKeptSaveFound!=null && apiKeptSaveFound.Signature==signature) {
				apiKeptSave=apiKeptSaveFound;
			}
			else {
				apiKeptSaveOther=isNew && apiKeptSaveFound!=null && apiKeptSaveFound.Signature.StartsWith(apiOperation.OperationId+" ",StringComparison.Ordinal) ? apiKeptSaveFound : null;
				apiKeptSave=new ApiKeptSave(signature,funcReadETag?.Invoke()??"",jsonObjectBody,apiKeptSaveOther?.IdempotencyKey);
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
					apiKeptSave=new ApiKeptSave(signature,apiKeptSave.ETag,jsonObjectAnswered);
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,new ApiCall(apiOperation) { PathValues=dictPath,Body=body==null ? null : apiKeptSave.Body,
						IfMatch=apiKeptSave.ETag=="" ? null : apiKeptSave.ETag,Query=listQuery });
					apiSession.KeptSaves.Forget(saved);
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
					return apiResponse;
				}
				catch(ApiException ex) when(ex.Code==Ledger.LedgerCalls.CodeIdempotencyMismatch && apiKeptSaveOther!=null) {
					apiSession.KeptSaves.Keep(saved,apiKeptSaveOther);//it is there: a third try must not make a second one either
					throw;
				}
				catch(ApiException ex) when(isNew && Ledger.LedgerCalls.IsPartThere(ex)) {
					apiSession.KeptSaves.Keep(saved,apiKeptSave);//part of it is there: a new key would make a second one
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:ex.Code==Ledger.LedgerCalls.CodeSaveClosed);//a person has settled it: another window may mean a new one
					throw;
				}
				catch(ApiException ex) {
					apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:!Ledger.MoneySaves.IsMaybeUnfinished(ex) && !ex.IsRecordBusy && ex.Status!=401 && ex.Status!=429);
					throw;
				}
			}
			return funcAsk==null ? SendOnce(null) : SendAnswering<ApiResponse<T>>(SendOnce,funcAsk);
		}
	}
}
