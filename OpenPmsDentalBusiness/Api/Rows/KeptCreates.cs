// API-ROWS (docs/specs/api-rows.md, section 3, "Retries"): a new record that a window sends through an area's own client, with its Idempotency-Key kept while no answer came, as ApiRows and the areas' calls keep
// theirs: pressed again, it is there once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>What a record is called when staff are asked whether it is the same one as an earlier one without an answer (EnteredAgain), and who asks. Immutable.</summary>
	public sealed class KeptCreateAsked {
		///<summary>For staff, "A recall for this patient"; never logged.</summary>
		public string Text { get; }
		///<summary>Where to look when they aren't sure.</summary>
		public string TextUnsure { get; }
		public Func<ApiQuestion,string?> FuncAsk { get; }

		public KeptCreateAsked(string text,string textUnsure,Func<ApiQuestion,string?> funcAsk) {
			Text=text;
			TextUnsure=textUnsure;
			FuncAsk=funcAsk;
		}
	}

	public static class KeptCreates {
		///<summary>Sends a call that makes something new. saved: the window's row, with which the key is kept while no answer came; a bare new object() for a click that has none: then the same content, sent as
		///the next save within a few minutes after no answer came, goes with the same key (ApiKeptSaves.Get). An answered one is over: the same again is another one.
		///<para>actionChanged: the row was changed in its window after no answer came. What was sent first is then sent once more, word for word, so that its answer is known, and the caller saves the change with
		///that answer. Null: the API refuses it, and the window has to be closed.</para>
		///<para>keptCreateAsked: another window (or click) sent the same content before and got no answer. Only a person knows whether it is the same one, so they are asked. Null: never.</para>
		///<para>funcIsThere: whether what the answer names is stored still; asked only when an earlier try had the same key (MoneySaves.CheckStillThere). When it is gone, a click without a row of its own makes it
		///anew; of a window's row, and of one that staff said is the same, they are told, and the next press makes it.</para>
		///<para>isOfClick: saved can be a row that the click made, so that the next click has another one: the same content is then taken as for a bare new object().</para></summary>
		public static ApiResponse<T> Send<T>(ApiSession apiSession,object saved,ApiCall apiCall,Action<T>? actionChanged=null,KeptCreateAsked? keptCreateAsked=null,Func<T,bool>? funcIsThere=null,
			bool isOfClick=false) where T:class {
			ApiOperation apiOperation=apiCall.Operation;
			if(!apiOperation.TakesIdempotencyKey) {
				return apiSession.Send<T>(apiCall);
			}
			JsonObject body=apiCall.Body==null ? new JsonObject() : apiCall.Body as JsonObject??ProcedureCalls.ToBody(apiCall.Body);
			string start=apiOperation.OperationId+" ";
			string signature=start+string.Join(",",(apiCall.PathValues??new Dictionary<string,long>()).Select(x => x.Value.ToString(CultureInfo.InvariantCulture)))+" "
				+string.Join(",",apiCall.NullFields??Array.Empty<string>())+" "+body.ToJsonString();
			ApiKeptEntry? apiKeptEntry=keptCreateAsked==null ? null : new ApiKeptEntry(signature,new[] { 0m },keptCreateAsked.Text,apiOperation,textUnsure:keptCreateAsked.TextUnsure);
			ApiKeptSave? apiKeptSaveBefore=apiSession.KeptSaves.Get(saved,signature);
			bool isOfLast=apiKeptSaveBefore!=null && saved.GetType()==typeof(object);//of the press before, by its content
			if(apiKeptSaveBefore==null && isOfClick) {
				apiKeptSaveBefore=apiSession.KeptSaves.Get(new object(),signature);
				isOfLast=apiKeptSaveBefore!=null;
			}
			if(apiKeptSaveBefore?.Signature.StartsWith(start,StringComparison.Ordinal)==false) {
				apiKeptSaveBefore=null;//of something else that was done with the row
			}
			if(apiKeptSaveBefore==null && keptCreateAsked!=null) {
				apiKeptSaveBefore=EnteredAgain.Ask(apiSession,saved,apiKeptEntry!,keptCreateAsked.FuncAsk);
			}
			bool isChanged=apiKeptSaveBefore!=null && apiKeptSaveBefore.Signature!=signature;
			bool isToChange=actionChanged!=null && (isChanged || apiKeptSaveBefore?.IsChangeOnItsWay==true);
			ApiKeptSave apiKeptSave;
			if(isToChange) {
				apiKeptSave=apiKeptSaveBefore!;
			}
			else {
				apiKeptSave=apiKeptSaveBefore!=null && !isChanged ? apiKeptSaveBefore : new ApiKeptSave(signature,"",body,apiKeptSaveBefore?.IdempotencyKey,entry:apiKeptEntry,
					isAsTyped:true);//e-mails and notes among them keep an emoji
			}
			if(apiCall.Body!=null) {
				apiCall.Body=apiKeptSave.Body;//each try has the same words
			}
			ApiResponse<T> apiResponse;
			try {
				apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
			}
			catch(ApiException ex) {
				if(ex.Code=="idempotency_mismatch" && apiKeptSaveBefore!=null) {
					apiSession.KeptSaves.Keep(saved,apiKeptSaveBefore);//the first one is there: no further press may make a second one
				}
				NoteEntered(apiSession,apiKeptSave,ex);
				if(isToChange && isChanged && ex.Code!="idempotency_mismatch" && MoneySaves.IsRefused(ex)) {//the first content was never stored, and staff have corrected it: what the window has now goes at once
					apiCall.Body=body;
					return Send<T>(apiSession,saved,apiCall,actionChanged,keptCreateAsked,funcIsThere,isOfClick);
				}
				throw;
			}
			if(apiKeptSaveBefore!=null && funcIsThere!=null) {
				try {
					MoneySaves.CheckStillThere(apiOperation,() => funcIsThere(apiResponse.Value!));
				}
				catch(ApiException ex) when(ex.Code==MoneySaves.CodeDeletedSince) {//its key ends: the same button makes a new one
					apiSession.KeptSaves.Forget(saved);
					NoteEntered(apiSession,apiKeptSave,null);
					if(isOfLast) {
						return Send<T>(apiSession,saved,apiCall,actionChanged,keptCreateAsked,funcIsThere,isOfClick);
					}
					throw;
				}
				catch(ApiException) when(isOfLast) {//not looked up
					apiSession.KeptSaves.KeepAsLast(apiKeptSave);
					throw;
				}
			}
			apiSession.KeptSaves.Forget(saved);
			NoteEntered(apiSession,apiKeptSave,null);
			if(isToChange) {
				try {
					actionChanged!(apiResponse.Value!);
				}
				catch(ApiException) {
					apiKeptSave.IsChangeOnItsWay=true;
					apiSession.KeptSaves.Keep(saved,apiKeptSave);//the record is there, and the change is not: the next press goes on from here
					throw;
				}
			}
			return apiResponse;
		}

		///<summary>For something new that staff are asked about: whether its end is known. ex: null for an answer. A refusal of this very save is an end too: with the key of one that was done, that one's answer
		///would have come.</summary>
		internal static void NoteEntered(ApiSession apiSession,ApiKeptSave apiKeptSave,ApiException? ex) {
			if(apiKeptSave.Entry==null) {
				return;
			}
			if(ex==null || MoneySaves.IsRefused(ex)) {
				apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
			}
			else if(ex.IsMaybeDone) {
				apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:false);
			}
		}
	}
}
