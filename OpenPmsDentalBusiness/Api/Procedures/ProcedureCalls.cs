// MA-ROUTE-PROC (docs/specs/api-procedures.md, 5.1): how the area's saves are sent: with their Idempotency-Key kept until an answer came, with the questions the
// API asks back put to the user and answered in the same request, and with a refusal in the program's words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class ProcedureCalls {
		public const string Yes="Yes";
		public const string No="No";
		public const string CodeAutoCode="auto_code";
		public const string CodeProviderFee="provider_fee";
		public const string CodeNoteMerge="note_merge";
		public const string CodeSignatureCleared="signature_cleared";
		///<summary>More than any save asks: an API that keeps asking is stopped.</summary>
		private const int QUESTIONS_MAX=250;

		public static ApiSession GetSession() {
			return (ApiRows.FuncGetSessionOverride??ApiConnection.GetSession)();
		}

		///<summary>Sends what is not one of the area's saves with questions (a read, a delete by its key).</summary>
		public static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return new Dictionary<string,long> { [name]=key };
		}

		///<summary>A generated request as JSON, without its members left null: a save of this area sends only what changes.</summary>
		public static JsonObject ToBody(object request) {
			return JsonSerializer.SerializeToNode(request,request.GetType(),ApiJson.Options)!.AsObject();
		}

		public static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>One of the area's saves. saved: what the program saves (a window's row, the click's own list), with which its Idempotency-Key is kept while no
		///answer came. funcReadETag: reads the ETag of what is saved, called unless the same save is sent again after a lost answer. isCreating: a new record,
		///which must not be added twice: the key of a try without an answer goes with it, also when it was changed since. funcAsk: puts a question of the API
		///to the user and returns the choice's value, null to stop. apiSigner, apiSigner2: who signs, when it is not the signed-in user; listSigners in their place: several,
		///whom the body names. Throws ApiConfirmDeclinedException when the user stopped it: nothing was saved.
		///<para>eTagShown: the version that the window was filled with, when the API brought it (CLICKS). It is sent without a read, and funcReadETag is called only when it is no longer the stored one.</para></summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,JsonObject? body,Func<ApiQuestion,string?>? funcAsk=null,
			IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,bool isCreating=false,
			ApiSigner? apiSigner=null,ApiSigner? apiSigner2=null,IReadOnlyList<ApiSigner>? listSigners=null,string eTagShown="") where T:class
		{
			ApiSession apiSession=GetSession();
			string signature=apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ToText(x.Value)))+" "+body?.ToJsonString()
				+(apiSigner==null && apiSigner2==null ? "" : " "+ToText(apiSigner?.UserNum??0)+" "+ToText(apiSigner2?.UserNum??0))
				+string.Concat((listSigners??Array.Empty<ApiSigner>()).Select(x => " "+ToText(x.UserNum)));
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved,signature);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,eTagShown!="" ? eTagShown : funcReadETag?.Invoke()??"",body??new JsonObject(),isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			HashSet<string> hashSetAnswered=new HashSet<string>(StringComparer.Ordinal);
			while(true) {
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=body==null ? null : apiKeptSave.Body };
				if(apiKeptSave.ETag!="") {
					apiCall.IfMatch=apiKeptSave.ETag;
				}
				else if(apiOperation.RequiresIfMatch) {
					apiCall.IsCreatingWithoutIfMatch=true;//a new record (saveOrthoCase)
				}
				if(listSigners!=null) {
					ApiSigner.PutSeveral(apiCall,listSigners);
				}
				else {
					ApiSigner.Put(apiCall,apiSigner,apiSigner2);
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
					apiSession.KeptSaves.Forget(saved);
					return apiResponse;
				}
				catch(ApiPreconditionFailedException) when(eTagShown!="" && funcReadETag!=null && apiKeptSave.ETag==eTagShown) {//something of it was changed since the window read it
					eTagShown="";
					apiKeptSave=new ApiKeptSave(signature,funcReadETag(),apiKeptSave.Body);//another request, with a key of its own; throws when what this save is about was changed
				}
				catch(ApiPreconditionFailedException ex) {
					throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,GetWhat(apiOperation)) { ProcNums=ex.ProcNums };
				}
				catch(ApiException ex) when(ex.Question!=null && funcAsk!=null && body!=null && hashSetAnswered.Count<QUESTIONS_MAX
					&& hashSetAnswered.Add(ex.Question.Code+" "+ex.Question.Entry+" "+ToText(ex.Question.ProcNoteNum)))
				{
					string? value=funcAsk(ex.Question);
					if(!IsGoingOn(ex.Question,value)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					//Refused, so nothing was done with its key: the answered request is another request, with a key of its own.
					JsonObject bodyAnswered=(JsonObject)apiKeptSave.Body.DeepClone();
					Answer(bodyAnswered,ex.Question,value!);
					apiKeptSave=new ApiKeptSave(signature,apiKeptSave.ETag,bodyAnswered);
				}
			}
		}

		///<summary>Whether the save goes on with the answer.</summary>
		internal static bool IsGoingOn(ApiQuestion apiQuestion,string? value) {
			return value!=null && (value!=No || IsNoAnAnswer(apiQuestion.Code));
		}

		///<summary>A No to any other question saves nothing (saveProcedure's description).</summary>
		private static bool IsNoAnAnswer(string code) {
			return code==CodeAutoCode || code==CodeProviderFee;
		}

		///<summary>Puts the answer where the request takes it.</summary>
		private static void Answer(JsonObject body,ApiQuestion apiQuestion,string value) {
			switch(apiQuestion.Code) {
				case CodeNoteMerge:
					body["MergeChoice"]=value;
					body["ProcNoteNumMerged"]=apiQuestion.ProcNoteNum;
					return;
				case CodeSignatureCleared:
					body["ConfirmSignaturesCleared"]=true;
					return;
			}
			if(body["EditedEntries"] is JsonArray jsonArrayEdited && apiQuestion.Entry>=0 && apiQuestion.Entry<jsonArrayEdited.Count) {
				GetAnswers((JsonObject)jsonArrayEdited[apiQuestion.Entry]!)[apiQuestion.Code]=value;
				return;
			}
			if(body["Edited"] is JsonObject jsonObjectEdited) {
				GetAnswers(jsonObjectEdited)[apiQuestion.Code]=value;
				return;
			}
			if(apiQuestion.Code==CodeAutoCode && body["Entries"] is JsonArray jsonArray && apiQuestion.Entry>=0 && apiQuestion.Entry<jsonArray.Count) {
				jsonArray[apiQuestion.Entry]!["AutoCode"]=value;
				return;
			}
			GetAnswers(body)[apiQuestion.Code]=value;
		}

		private static JsonObject GetAnswers(JsonObject body) {
			if(!(body["Answers"] is JsonObject jsonObject)) {
				jsonObject=new JsonObject();
				body["Answers"]=jsonObject;
			}
			return jsonObject;
		}

		///<summary>What changed elsewhere, in the message of a refusal ("This procedure was changed on another computer. ...").</summary>
		private static string GetWhat(ApiOperation apiOperation) {
			if(apiOperation==ApiOperations.SaveOrthoCase || apiOperation==ApiOperations.DeleteOrthoCase) {
				return "ortho case";
			}
			return apiOperation==ApiOperations.DeleteProcedureGroupNote || apiOperation==ApiOperations.UpdateProcedureGroupNote ? "group note" : "procedure";
		}

		///<summary>A refusal in words for the user: the program's own words, which the API gives as the problem's detail or as its fields' messages, else the
		///problem's title. "" when the user stopped the save, who needs no message.</summary>
		public static string GetUserText(ApiException apiException) {
			if(apiException is ApiConfirmDeclinedException) {
				return "";
			}
			if(apiException.UserDetail!="") {
				return apiException.UserDetail;
			}
			List<string> listMessages=apiException.FieldErrors.Where(x => x.Message!="").Take(5)
				.Select(x => char.IsUpper(x.Message[0]) ? x.Message : ClaimsAreaRouted.GetFieldWords(x.Field)+": "+x.Message).Distinct().ToList();
			return listMessages.Count==0 ? apiException.Message : string.Join("\r\n",listMessages);
		}

		///<summary>For the message of an exception made of a refusal, which a crash report and the logs write (ClaimsAreaRouted.GetPlainText); "" for a save the user
		///stopped. What the user sees is GetTextShown of that exception.</summary>
		public static string GetPlainText(ApiException apiException) {
			return apiException is ApiConfirmDeclinedException ? "" : ClaimsAreaRouted.GetPlainText(apiException);
		}

		///<summary>What the user is shown of an exception: the refusal it was made of, in the API's words, else its message. "" for a save the user stopped.</summary>
		public static string GetTextShown(Exception ex) {
			return ex.InnerException is ApiException apiException ? GetUserText(apiException) : ex.Message;
		}
	}
}
