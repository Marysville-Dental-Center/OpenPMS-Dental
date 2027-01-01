// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, sections 4, 5 and 7): what the saves of the ledger through the OpenPMS API share: whether the area is routed, a save with its
// Idempotency-Key kept until its answer came, the API's questions, a delete that is known by its ETag, rows of an answer, and a refusal in words for the user.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class LedgerCalls {
		private const string LAN="Ledger";
		public const string Yes="Yes";
		public const string CodeSaveStopped="save_stopped";
		///<summary>The save stopped before its payment, adjustment or saved card was there, and the same user then entered one for the same patient: a person says whether it is the same one.</summary>
		public const string CodeEnteredSince="entered_since";
		///<summary>Only the request has what is still to be written: it is sent again.</summary>
		public const string CodeNeedsRequest="needs_request";
		public const string SettleFinish="Finish";
		public const string SettleClose="Close";
		public const string StateClosed="Closed";
		public const string StateFinished="Finished";
		internal const string CodeIdempotencyMismatch="idempotency_mismatch";
		///<summary>A save that had stopped part-way cannot be finished: what it wrote was changed since, or a person closed it.</summary>
		public const string CodeRecordChanged="record_changed";
		internal const string CodeSaveClosed="save_closed";
		private const int QUESTIONS_MAX=20;

		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.Ledger);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Ledger) : ApiRouting.AreasInThisBuild.Contains(ApiArea.Ledger);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and the ledger is saved through the OpenPMS API.");
			}
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			IsRouted();//throws when the API cannot be used
			return SetupListCalls.GetSession();
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,params (string name,string value)[] arrayQuery) where T:class {
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues };
			if(arrayQuery.Length>0) {
				apiCall.Query=arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
			}
			return GetSession().Send<T>(apiCall);
		}

		///<summary>What a window asks in the background, for one that needs it at once. Waits for it.</summary>
		internal static JsonObject ReadNow(ApiCall apiCall) {
			return Read<JsonObject>(apiCall.Operation,apiCall.PathValues,(apiCall.Query??Enumerable.Empty<KeyValuePair<string,string>>()).Select(x => (x.Key,x.Value)).ToArray()).Value!;
		}

		///<summary>One save of the ledger. saved: what the program saves (a window's row, or the window), with which the save's Idempotency-Key is kept while no answer came or the save stopped
		///part-way: the same Save pressed again is then the same request, which the API finishes, and nothing is there twice. A new record's key goes with it also when it was changed since
		///(isCreating): the API then refuses it instead of making a second one. funcAsk: puts a question of the API to the user and returns the choice's value, null to stop.
		///pathValues: the record in the path, null for none. funcReadETag: the ETag of what is saved; it throws when someone else changed it since; called unless the same save is sent again.
		///what: what a refusal calls what someone else changed. Throws ApiConfirmDeclinedException when the user stopped it: nothing was saved; ApiSameEnteredException
		///when the user said that the one entered since is the same: nothing more is saved, and the window shows that one.
		///<para>eTagShown: the version that the window shows, when the API brought it. It is sent without a read, and funcReadETag is called only when it is no longer the stored one: a change that does not
		///matter to this save does not stop it.</para>
		///<para>entry: something new that staff entered. When the same may have been entered before without an answer, in a window that was closed, funcAsk is asked first (EnteredAgain); null: never. isByContent: the
		///same content goes with the key of an earlier try without an answer, whatever saved is, and any other content is another save.</para>
		///<para>funcIsThere: whether what the answer names is stored. Asked only when an earlier try had the same key: the API then answers as it did the first time, also when somebody has deleted it since
		///(MoneySaves.CheckStillThere).</para></summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,object? body,Func<ApiQuestion,string?>? funcAsk=null,IReadOnlyDictionary<string,long>? pathValues=null,
			Func<string>? funcReadETag=null,bool isCreating=false,string what="item",TimeSpan? timeout=null,string eTagShown="",(string name,string value)? query=null,
			ApiKeptEntry? entry=null,bool isByContent=false,Func<T,bool>? funcIsThere=null) where T:class
		{
			ApiSession apiSession=GetSession();
			JsonObject? jsonObjectBody=body==null ? null : body as JsonObject??ProcedureCalls.ToBody(body);
			string signature=GetSignature(apiOperation,pathValues)+(query==null ? "" : " "+query.Value.name+"="+query.Value.value)+" "+jsonObjectBody?.ToJsonString();
			ApiKeptSave? apiKeptSaveOfWindow=apiSession.KeptSaves.Get(saved);
			ApiKeptSave? apiKeptSave=apiKeptSaveOfWindow;
			if(isByContent) {
				apiKeptSave=apiKeptSaveOfWindow?.Signature==signature ? apiKeptSaveOfWindow : apiSession.KeptSaves.GetUnsettled(signature);
			}
			else if(apiKeptSave==null && entry?.IsAsked==true && funcAsk!=null) {
				apiKeptSave=EnteredAgain.Ask(apiSession,saved,entry,funcAsk);
				if(apiKeptSave!=null && apiKeptSave.Entry!.Operation!=entry.Operation) {
					EnteredAgain.KeepFirst(apiSession,saved,apiKeptSave,entry);//throws
				}
			}
			bool isOfEarlier=apiKeptSave!=null && apiKeptSave!=apiKeptSaveOfWindow;//of another window
			if(isOfEarlier) {
				apiSession.KeptSaves.Keep(saved,apiKeptSave!);//from now on this window's own: a try that finds the record busy, or nobody there, says nothing of the first one
			}
			string keySentBefore=apiKeptSave?.IdempotencyKey??"";
			//An answer to its key can be the one of that time. Not after tries that only found the record busy, nor when the last one said that nothing is there yet.
			bool isMaybeOld=apiKeptSave!=null && (isOfEarlier || apiSession.KeptSaves.IsUnanswered(saved)) && !apiSession.KeptSaves.TakeNotThere(apiKeptSave);
			//This window's change before this one got no answer: when what is stored is not as the window read it, that change is the likely reason, and not another computer.
			bool isAfterUnanswered=!isCreating && apiKeptSaveOfWindow!=null && apiKeptSaveOfWindow.Signature!=signature && apiSession.KeptSaves.IsUnanswered(saved);
			ApiPreconditionFailedException MakeChanged(ApiPreconditionFailedException ex) {
				if(!isAfterUnanswered) {
					return ex;
				}
				apiSession.KeptSaves.Keep(saved,apiKeptSaveOfWindow!);
				apiSession.KeptSaves.NoteTold(apiKeptSaveOfWindow!);
				return ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,Lans.g(LAN,"What is stored is not as this window read it any more: the save before this one got no answer, and it was "
					+"probably done. Nothing was saved now. Close the window and open it again to see what is stored."));
			}
			string ReadETag() {
				try {
					return funcReadETag?.Invoke()??"";
				}
				catch(ApiPreconditionFailedException ex) when(isAfterUnanswered) {
					throw MakeChanged(ex);
				}
			}
			//Money entered, or sales tax: known by more than the window, which may be closed by the time that the same is entered again.
			void Note(ApiException? ex) {
				if(ex is ApiUnavailableException && !ex.IsMaybeDone && apiKeptSave!.IdempotencyKey!=keySentBefore) {
					if(apiKeptSaveOfWindow==null) {
						apiSession.KeptSaves.Forget(saved);//nothing went out
					}
					else {
						apiSession.KeptSaves.Keep(saved,apiKeptSaveOfWindow);//of this one, but an earlier one of this window did
					}
					return;
				}
				if(entry==null && !isByContent) {
					return;
				}
				if(ex==null || ex.Code==CodeSaveClosed || (ex.Code!=CodeRecordChanged && ex.Code!=CodeEnteredSince && MoneySaves.IsRefused(ex))) {
					apiSession.KeptSaves.NoteMoney(apiKeptSave!,isSettled:true);
				}
				else if(MoneySaves.IsMaybeUnfinishedSave(ex) || ex.IsMaybeSaved || ex.Code==CodeRecordChanged || ex.Code==CodeEnteredSince) {
					apiSession.KeptSaves.NoteMoney(apiKeptSave!,isSettled:false);
				}
			}
			ApiKeptSave? apiKeptSaveOther=null;//sent before without an answer, and what is saved was changed since
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSaveOther=isCreating ? apiKeptSave : null;
				apiKeptSave=new ApiKeptSave(signature,eTagShown!="" ? eTagShown : ReadETag(),jsonObjectBody??new JsonObject(),isCreating ? apiKeptSave?.IdempotencyKey : null,entry:entry);
			}
			HashSet<string> hashSetAsked=new HashSet<string>(StringComparer.Ordinal);
			int countEnteredSince=0;
			while(true) {
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=jsonObjectBody==null ? null : apiKeptSave.Body };
				if(apiKeptSave.ETag!="") {
					apiCall.IfMatch=apiKeptSave.ETag;
				}
				else {
					apiCall.IsCreatingWithoutIfMatch=isCreating;//a save that takes the ETag of a stored record only
				}
				if(timeout!=null) {
					apiCall.Timeout=timeout;
				}
				if(query!=null) {
					apiCall.Query=new[] { new KeyValuePair<string,string>(query.Value.name,query.Value.value) };
				}
				try {
					ApiResponse<T> apiResponse;
					try {
						apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
					}
					catch(ApiException ex) when(isCreating && funcIsThere!=null && isMaybeOld && apiKeptSave.IdempotencyKey==keySentBefore && ex.Status==404 && !ex.IsMaybeSaved) {
						//The API looked for what this key has made, and it is gone. As for the answer below that names a deleted one: the key ends, and the same button is a new save.
						apiSession.KeptSaves.Forget(saved);
						Note(null);
						throw MoneySaves.MakeDeletedSince(apiOperation);
					}
					catch(ApiException ex) {
						Note(ex);
						throw;
					}
					if(funcIsThere!=null && isMaybeOld && apiKeptSave.IdempotencyKey==keySentBefore) {
						try {
							MoneySaves.CheckStillThere(apiOperation,() => funcIsThere(apiResponse.Value!));
						}
						catch(ApiException ex) when(ex.Code==MoneySaves.CodeDeletedSince) {//its key ends: the same button is a new save
							apiSession.KeptSaves.Forget(saved);
							Note(null);
							throw;
						}
						catch(ApiException ex) when(ex.Code==MoneySaves.CodeChangedSince) {//its key stays: each further press says the same, and never makes a second one
							Note(null);
							apiSession.KeptSaves.NoteTold(apiKeptSave);
							throw;
						}
					}
					apiSession.KeptSaves.Forget(saved);
					Note(null);
					if(isByContent && isOfEarlier) {
						MoneySaves.ActionTellEarlier?.Invoke(MoneySaves.GetTextOfEarlier());
					}
					return apiResponse;
				}
				catch(ApiException ex) when(ex.Code==CodeIdempotencyMismatch && isCreating && apiKeptSave.IdempotencyKey==keySentBefore) {
					ApiKeptSave apiKeptSaveThere=apiKeptSaveOther??apiKeptSave;//the same content was sent before, too, and the one that is there is from a try before that
					apiSession.KeptSaves.Keep(saved,apiKeptSaveThere);//it is there: no further Save must make a second one either
					apiSession.KeptSaves.NoteTold(apiKeptSaveThere);
					if(isOfEarlier) {
						throw EnteredAgain.MakeDifferent(ex);
					}
					throw;
				}
				catch(ApiException ex) when(isCreating && IsPartThere(ex)) {
					apiSession.KeptSaves.Keep(saved,apiKeptSave);//part of it is there: a new key would make a second one
					throw;
				}
				catch(ApiPreconditionFailedException) when(eTagShown!="" && funcReadETag!=null && apiKeptSave.ETag==eTagShown) {//something of it was changed since the window read it
					eTagShown="";
					apiKeptSave=new ApiKeptSave(signature,ReadETag(),apiKeptSave.Body,entry:entry);//another request, with a key of its own; throws when what this save is about was changed
				}
				catch(ApiPreconditionFailedException ex) {//changed between the read and the save
					throw MakeChanged(new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what));
				}
				catch(ApiException ex) when(ex.Code==CodeEnteredSince) {
					apiSession.KeptSaves.Keep(saved,apiKeptSave);//the answer is about this very request, which is sent again after it: with a new key there would be two
					isMaybeOld=false;
					if(ex.EnteredSince==null || funcAsk==null || countEnteredSince++>=QUESTIONS_MAX) {
						apiSession.KeptSaves.NoteNotThere(apiKeptSave);
						throw;
					}
					string? value=funcAsk(new ApiQuestion(CodeEnteredSince,GetUserText(ex),Array.Empty<(string,string)>()) { EnteredSince=ex.EnteredSince,Saved=saved });
					if(value==null) {
						apiSession.KeptSaves.NoteNotThere(apiKeptSave);
						throw new ApiConfirmDeclinedException(ex);
					}
					if(SettleEnteredSince(ex.EnteredSince,value)==StateClosed && value==SettleClose) {//closed though both are meant: another person did, which the API says next
						apiSession.KeptSaves.Forget(saved);
						if(entry!=null) {
							apiSession.KeptSaves.NoteMoney(apiKeptSave,isSettled:true);
						}
						throw new ApiSameEnteredException(ex,ex.EnteredSince);
					}
				}
				catch(ApiException ex) when(ex.Question!=null && funcAsk!=null && jsonObjectBody!=null && hashSetAsked.Count<QUESTIONS_MAX && hashSetAsked.Add(ex.Question.Code)) {
					string? value=funcAsk(ex.Question);
					if(value==null) {
						throw new ApiConfirmDeclinedException(ex);
					}
					//Refused, so nothing was done with its key: the answered request is another request, with a key of its own.
					JsonObject jsonObjectAnswered=(JsonObject)apiKeptSave.Body.DeepClone();
					SetAnswer(jsonObjectAnswered,ex.Question.Code,value);
					apiKeptSave=new ApiKeptSave(signature,apiKeptSave.ETag,jsonObjectAnswered,entry:entry);
				}
			}
		}

		///<summary>Tells the API what a person said about a save and the one entered since. action: SettleClose, it is the same one; SettleFinish, both are meant. Returns the save's state, "" while it is
		///still to be finished by the same request sent again, which the caller does.</summary>
		private static string SettleEnteredSince(EnteredSince enteredSince,string action) {
			for(int i=0;;i++) {
				try {
					return Save<LedgerSave>(new object(),ApiOperations.SettleLedgerSave,new JsonObject { ["Action"]=action },null,Path("LedgerSaveNum",enteredSince.LedgerSaveNum)).Value!.State;
				}
				catch(ApiException ex) when(ex.Code==CodeNeedsRequest) {
					return "";//the answer is kept, and only the request has the note
				}
				catch(ApiException ex) when(ex.Code==CodeEnteredSince) {//not asked about yet, or another one was entered since
					if(i>0 || ex.EnteredSince?.Kind!=enteredSince.Kind || ex.EnteredSince.Num!=enteredSince.Num) {
						return "";//the request sent again names it, and the user is asked about that one
					}
				}
			}
		}

		private static string GetSignature(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues) {
			return apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ProcedureCalls.ToText(x.Value)));
		}

		///<summary>Puts an answer into a request that has Answers.</summary>
		public static void SetAnswer(JsonObject body,string code,string value) {
			if(code==PaymentSaves.CodePlanOverpaid) {//a member of the payment: of the draft in startCardTransaction and openCareCreditPage, else the request is the payment
				(body["Payment"] as JsonObject??body)["PlanOverpayment"]=value;
				return;
			}
			if(!(body["Answers"] is JsonObject jsonObjectAnswers)) {
				jsonObjectAnswers=new JsonObject();
				body["Answers"]=jsonObjectAnswers;
			}
			jsonObjectAnswers[code]=value;
		}

		///<summary>A delete, which the API knows by the record and its ETag instead of a key. saved: the window's row. A try that got no answer, or stopped part-way, is sent again with the same
		///ETag, and the API finishes it. One that is gone already is no failure. query: null for none. eTagShown: as for Save.</summary>
		public static void Delete(object saved,ApiOperation apiOperation,IReadOnlyDictionary<string,long> pathValues,Func<string> funcReadETag,string what,(string name,string value)? query=null,
			string eTagShown="",TimeSpan? timeout=null)
		{
			ApiSession apiSession=GetSession();
			string signature=GetSignature(apiOperation,pathValues);
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			bool isAgain=apiKeptSave?.Signature==signature;
			try {
				if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
					apiKeptSave=new ApiKeptSave(signature,eTagShown!="" ? eTagShown : funcReadETag(),new JsonObject());
				}
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,IfMatch=apiKeptSave.ETag,Timeout=timeout };
				if(query!=null) {
					apiCall.Query=new[] { new KeyValuePair<string,string>(query.Value.name,query.Value.value) };
				}
				apiSession.KeptSaves.Keep(saved,apiKeptSave);
				apiSession.Send<ApiEmpty>(apiCall);
				apiSession.KeptSaves.Forget(saved);
			}
			catch(ApiPreconditionFailedException) when(eTagShown!="" && apiKeptSave!.ETag==eTagShown) {//something of it was changed since the window read it
				apiSession.KeptSaves.Forget(saved);
				Delete(saved,apiOperation,pathValues,funcReadETag,what,query,timeout:timeout);
			}
			catch(ApiPreconditionFailedException ex) {
				apiSession.KeptSaves.Forget(saved);
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
			catch(ApiException ex) when(ex.Status==404) {
				apiSession.KeptSaves.Forget(saved);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && !(ex.IsRecordBusy && (isAgain || ex.IsEarlierTryLost))) {//busy: an earlier try may still have stopped part-way
				apiSession.KeptSaves.Forget(saved);
				throw;
			}
		}

		///<summary>For funcIsThere: compares the row that the answer has with the one that is stored. funcRead throws 404 when it is gone. Throws changed_since when one of the values that say what it is differs: what staff
		///entered is not there as they entered it. funcGetValues: those values; funcDescribe: what it says now, for the message only.</summary>
		internal static bool IsThere<T>(ApiOperation apiOperation,T rowAnswered,Func<T> funcRead,Func<T,object?[]> funcGetValues,Func<T,string> funcDescribe) where T:TableBase {
			T rowStored=funcRead();
			if(funcGetValues(rowStored).SequenceEqual(funcGetValues(rowAnswered))) {
				return true;
			}
			throw MoneySaves.MakeChangedSince(apiOperation,funcDescribe(rowStored));
		}

		///<summary>Opens no session, and never throws: a window that closes asks, also while the API is not there.</summary>
		private static ApiKeptSaves? GetKeptSaves() {
			return !IsOn() ? null : ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride().KeptSaves : ApiConnection.GetKeptSaves();
		}

		///<summary>Whether a save of this object got no answer, or stopped part-way: it may have been done, or done in part. Asked when a window closes without saving.</summary>
		public static bool IsUnfinished(object saved) {
			return GetKeptSaves()?.IsMaybeDone(saved)==true;
		}

		///<summary>As IsUnfinished, and also when staff have read since that it is there: what is shown beside the window is read anew after it.</summary>
		public static bool IsMaybeThere(object saved) {
			return GetKeptSaves()?.IsUnanswered(saved)==true;
		}

		///<summary>Name, guarantor, provider and clinic. Not a whole row: never saved as one.</summary>
		internal static Patient ToPatient(AccountPerson accountPerson) {
			return new Patient { PatNum=accountPerson.PatNum,LName=accountPerson.LName,FName=accountPerson.FName,MiddleI=accountPerson.MiddleI,Preferred=accountPerson.Preferred,Guarantor=accountPerson.Guarantor,
				ClinicNum=accountPerson.ClinicNum??0,PriProv=accountPerson.PriProv??0 };
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return SetupListCalls.Path(name,key);
		}
		#endregion Calls

		#region Rows
		///<summary>A row of an answer as the program's class.</summary>
		public static T ToRow<T>(JsonNode? jsonNode,ApiOperation apiOperation) where T:TableBase {
			if(!(jsonNode is JsonObject jsonObject)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,typeof(T).Name);
			}
			return (T)ApiRowValues.FromJson(ApiRowTables.Get<T>(),jsonObject,apiOperation.OperationId);
		}

		public static List<T> ToRows<T>(JsonNode? jsonNode,ApiOperation apiOperation) where T:TableBase {
			if(!(jsonNode is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,typeof(T).Name);
			}
			return jsonArray.Select(x => ToRow<T>(x,apiOperation)).ToList();
		}

		///<summary>The columns that differ between the two rows and that the operation takes.</summary>
		public static List<ApiRowField> GetChanged<T>(T rowNew,T rowOld,ApiRowUse apiRowUse=ApiRowUse.Update) where T:TableBase {
			return ApiRowTables.Get<T>().Fields.Where(x => x.Column.Uses.HasFlag(apiRowUse) && x.Column.Name!=ApiRowTables.Get<T>().Key
				&& ApiRowValues.IsChanged(x,rowNew,rowOld) && !(IsWithoutClinic(x,rowNew) && IsWithoutClinic(x,rowOld))).ToList();
		}

		///<summary>Whether this is the row's clinic and it has none. A row of an earlier version can have a number below 0 there, which the API answers as none (api-rows.md).</summary>
		private static bool IsWithoutClinic(ApiRowField apiRowField,TableBase row) {
			return apiRowField.Column.Name=="ClinicNum" && apiRowField.FieldInfo.GetValue(row) is long clinicNum && clinicNum<=0;
		}

		///<summary>The clinic as it is sent: 0 for none, also when an old row has a number below 0.</summary>
		public static long ToClinic(long clinicNum) {
			return Math.Max(0,clinicNum);
		}

		///<summary>The columns with what people type.</summary>
		private static readonly string[] _arrayColumnsNote={ nameof(Adjustment.AdjNote),nameof(PayPlanCharge.Note) };

		///<summary>A request's members from these columns of the row. A card number that somebody typed into a note never reaches the API (owner, 2026-12-12), here and in every other request of the
		///ledger: CardNote.WithoutCardNumbers masks it before it is sent.</summary>
		public static JsonObject ToBody<T>(T row,IEnumerable<ApiRowField> enumerableFields) where T:TableBase {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in enumerableFields) {
				JsonNode? jsonNode=ApiRowValues.ToSend(ApiRowTables.Get<T>(),apiRowField,row);
				if(_arrayColumnsNote.Contains(apiRowField.Column.Name) && jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? text)) {
					jsonNode=JsonValue.Create(VendorDirect.CardNote.WithoutCardNumbers(text,null));
				}
				jsonObject[apiRowField.Column.Name]=jsonNode;
			}
			return jsonObject;
		}

		///<summary>Every column a new row takes, but for stamps, which the API makes.</summary>
		public static JsonObject ToCreate<T>(T row) where T:TableBase {
			return ToBody(row,ApiRowTables.Get<T>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create) && !x.IsStamp && !x.IsStampOnInsert));
		}

		///<summary>Puts what is stored into the window's row.</summary>
		public static void TakeStored<T>(T row,T rowStored) where T:TableBase {
			foreach(ApiRowField apiRowField in ApiRowTables.Get<T>().Fields) {
				apiRowField.FieldInfo.SetValue(row,apiRowField.FieldInfo.GetValue(rowStored));
			}
		}

		///<summary>The ETag of the stored row, for a save of what the window read as rowOld and has as rowNew. Throws when someone else changed one of the columns since: the program would have
		///written over that change. compared: the columns looked at, null for all that the operation takes.</summary>
		public static string CheckUnchanged<T>(ApiOperation apiOperation,ApiOperation apiOperationRead,IReadOnlyDictionary<string,long> pathValues,T rowNew,T rowOld,string what,IReadOnlyCollection<string>? compared=null) where T:TableBase {
			ApiResponse<JsonObject> apiResponse=Read<JsonObject>(apiOperationRead,pathValues);
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperationRead.OperationId,"its ETag");
			}
			T rowStored=ToRow<T>(apiResponse.Value,apiOperationRead);
			HashSet<string> hashSetElsewhere=new HashSet<string>(GetChanged(rowStored,rowOld).Select(x => x.Column.Name),StringComparer.Ordinal);
			hashSetElsewhere.IntersectWith(GetChanged(rowStored,rowNew).Select(x => x.Column.Name));//stored as this save would have it: no conflict
			if(compared!=null) {
				hashSetElsewhere.IntersectWith(compared);
			}
			if(hashSetElsewhere.Count>0) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,what);
			}
			return apiResponse.ETag;
		}
		#endregion Rows

		#region Refusals
		///<summary>A save that had stopped can't be finished: what it wrote is there, changed since, or was settled by a person.</summary>
		internal static bool IsPartThere(ApiException apiException) {
			return apiException.Code==CodeRecordChanged || apiException.Code==CodeSaveClosed;
		}

		///<summary>A refusal with the program's own message, made here: nothing was sent.</summary>
		public static ApiException MakeRefused(ApiOperation apiOperation,string code,string message) {
			ApiException apiException=new ApiException(apiOperation.OperationId,409,code,"",message);
			ApiLog.Write("MA-ROUTE-LEDGER: "+apiException.ToLogLine());
			return apiException;
		}

		///<summary>A refusal in words for the user: the program's own words, which the API gives, else the problem's title. "" for a save the user stopped.</summary>
		public static string GetUserText(ApiException apiException) {
			switch(apiException.Code) {
				case CardTransactionCalls.CodeAccountMissing:
					return Lans.g(LAN,"The practice's account at the card company that this card belongs to is not known, or has no settings any more. Save the card once more with the patient, then run it.")
						+"\r\n\r\n"+ProcedureCalls.GetUserText(apiException);
				case QuickBooksOnlineCalls.CodeSendInProgress when apiException.OperationId==ApiOperations.SaveDeposit.OperationId || apiException.OperationId==ApiOperations.DeleteDeposit.OperationId:
					return QuickBooksOnlineCalls.GetText(apiException);
				case CodeEnteredSince:
					return Lans.g(LAN,"This was not saved: another one was entered for this patient since the first try, and it may be the same one. Look at the account. If it is there, close this window "
						+"without saving.");
			}
			if(MoneySaves.IsMaybeUnfinishedSave(apiException)) {
				return MoneySaves.GetText(apiException);
			}
			return ProcedureCalls.GetUserText(apiException);
		}
		#endregion Refusals
	}
}
