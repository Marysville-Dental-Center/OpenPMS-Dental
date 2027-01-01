// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 7): what the saves of insurance setup and fees share: whether the area is switched on, a save with
// its Idempotency-Key and the questions the API asks back, and a refusal in the words the program's callers know.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>The insurance setup area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class InsuranceCalls {
		public const string Yes="Yes";
		public const string No="No";
		///<summary>More than any save asks: an API that keeps asking is stopped.</summary>
		private const int QUESTIONS_MAX=10;
		///<summary>A merge, a combine or a change of every plan answers when it is done.</summary>
		public static readonly TimeSpan TimeoutMany=TimeSpan.FromMinutes(30);
		///<summary>Set while something runs that the API has no operation for yet (KeepDirect), for its own thread and what it starts.</summary>
		private static readonly AsyncLocal<int> _asyncLocalKeptDirect=new AsyncLocal<int>();

		#region Whether the area is routed
		///<summary>Whether the business methods of the area go to the API. Throws when it cannot be used (ApiRouting.IsRouted).</summary>
		public static bool IsRouted() {
			return _asyncLocalKeptDirect.Value==0 && ApiRouting.IsRouted(ApiArea.InsuranceSetup);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for what is not a save (a window that opens, a question asked,
		///a read), which must work while the API is away.</summary>
		public static bool IsOn() {
			return _asyncLocalKeptDirect.Value==0 && (ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.InsuranceSetup)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.InsuranceSetup));
		}

		///<summary>For tests: answers IsYearlyMaximumKept instead of the server's features.</summary>
		public static Func<bool>? FuncIsYearlyMaximumKeptOverride { get; set; }

		///<summary>Whether a save keeps what staff decide about a limit and the yearly maximum (Benefit.YearlyMaximum): the program's own saves do, the API's when it says so. Sends nothing, never throws: for a window's
		///layout. Without it nothing is sent, and a decision that is there already is still shown and used.</summary>
		public static bool IsYearlyMaximumKept() {
			if(FuncIsYearlyMaximumKeptOverride!=null) {
				return FuncIsYearlyMaximumKeptOverride();
			}
			return !IsOn() || (ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities
				&& ApiRouting.IsFeatureServed(systemCapabilities,InsuranceOperations.ResourcePath,InsuranceOperations.FeatureYearlyMaximum));
		}

		///<summary>Inside KeepDirect.</summary>
		internal static bool IsKeptDirect => _asyncLocalKeptDirect.Value>0;

		///<summary>First in a writer that no routed save calls (InsPlans.Insert, Benefits.UpdateList, ...): were it called, it would write beside the API, so it
		///stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and insurance setup is saved through the OpenPMS API.");
			}
		}

		///<summary>For what the specification has no operation for yet (docs/port-notes/MA-ROUTE-INS.md, "Not routed"): until the result is disposed, the area's
		///tables are written directly, on this thread and in what it starts. Every use must be gone before the area is switched on.</summary>
		public static IDisposable KeepDirect() {
			_asyncLocalKeptDirect.Value++;
			return new KeptDirect();
		}

		private sealed class KeptDirect:IDisposable {
			private bool _isDisposed;

			public void Dispose() {
				if(!_isDisposed) {
					_isDisposed=true;
					_asyncLocalKeptDirect.Value--;
				}
			}
		}
		#endregion Whether the area is routed

		#region Requests
		public static ApiRowAdapter<T> Rows<T>() where T:TableBase {
			return new ApiRowAdapter<T>(ApiRowTables.Get<T>(),SetupListCalls.GetSession);
		}

		///<summary>A generated request as JSON, without its members left null; a request that is JSON already is itself.</summary>
		public static JsonObject ToBody(object request) {
			return request as JsonObject??JsonSerializer.SerializeToNode(request,request.GetType(),ApiJson.Options)!.AsObject();
		}

		///<summary>An operation that takes no If-Match and asks nothing. A retry after a lost answer is a new request: only for what does the same twice.</summary>
		public static T Post<T>(ApiOperation apiOperation,object? body=null,string pathName="",long key=0,TimeSpan? timeout=null) where T:class {
			return Save<T>(new object(),apiOperation,body,"",pathName:pathName,key:key,timeout:timeout);
		}

		///<summary>One of the area's saves. saved: what the program saves (a window's row, a list), with which its Idempotency-Key is kept while no answer came, so
		///that Save pressed again does nothing twice. what: what a 412 calls it. funcReadETag: reads the ETag of what is saved, called unless the same save is sent
		///again. isCreating: a new record: the key of a try without an answer goes with it, also when it was changed since. funcAsk: puts a question of the API to
		///the user and returns the choice's value, null to stop. funcToSend: called for a new request, never when one without an answer is sent again: gets the body, and of the last try of saved whose
		///answer never came (null: none) the body as it was given then and as it was sent, and returns what is sent. Throws ApiConfirmDeclinedException when the user stopped it: nothing was saved.</summary>
		public static T Save<T>(object saved,ApiOperation apiOperation,object? body,string what,Func<ApiQuestion,string?>? funcAsk=null,string pathName="",long key=0,
			Func<string>? funcReadETag=null,bool isCreating=false,TimeSpan? timeout=null,string signature="",Func<JsonObject,(JsonObject given,JsonObject sent)?,JsonObject>? funcToSend=null) where T:class
		{
			ApiSession apiSession=SetupListCalls.GetSession();
			JsonObject? jsonObjectBody=body==null ? null : ToBody(body);
			string signatureStart=apiOperation.OperationId+" "+ToText(key)+" ";
			signature=signatureStart+(signature=="" ? jsonObjectBody?.ToJsonString() : signature);
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved,signature);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				JsonObject jsonObjectToSend=jsonObjectBody??new JsonObject();
				if(funcToSend!=null) {
					//The signature of a save without one of its own is the body as it was given.
					jsonObjectToSend=funcToSend(jsonObjectToSend,apiKeptSave==null || !apiKeptSave.Signature.StartsWith(signatureStart+"{",StringComparison.Ordinal) ? ((JsonObject given,JsonObject sent)?)null
						: (JsonNode.Parse(apiKeptSave.Signature.Substring(signatureStart.Length))!.AsObject(),apiKeptSave.Body));
				}
				apiKeptSave=new ApiKeptSave(signature,funcReadETag?.Invoke()??"",jsonObjectToSend,isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			return Send<T>(apiSession,saved,apiOperation,apiKeptSave,jsonObjectBody!=null,what,funcAsk,pathName,key,timeout);
		}

		///<summary>The kept save of an operation without a path, once more: the same request with its key.</summary>
		internal static T SaveKept<T>(object saved,ApiOperation apiOperation,ApiKeptSave apiKeptSave,Func<ApiQuestion,string?>? funcAsk,TimeSpan? timeout=null) where T:class {
			return Send<T>(SetupListCalls.GetSession(),saved,apiOperation,apiKeptSave,true,"",funcAsk,"",0,timeout);
		}

		private static T Send<T>(ApiSession apiSession,object saved,ApiOperation apiOperation,ApiKeptSave apiKeptSave,bool hasBody,string what,Func<ApiQuestion,string?>? funcAsk,string pathName,long key,
			TimeSpan? timeout) where T:class
		{
			HashSet<string> hashSetAnswered=new HashSet<string>(StringComparer.Ordinal);
			while(true) {
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathName=="" ? null : SetupListCalls.Path(pathName,key),Body=hasBody ? apiKeptSave.Body : null };
				if(apiKeptSave.ETag!="") {
					apiCall.IfMatch=apiKeptSave.ETag;
				}
				else if(apiOperation.RequiresIfMatch) {
					apiCall.IsCreatingWithoutIfMatch=true;
				}
				if(timeout!=null) {
					apiCall.Timeout=timeout;
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
					apiSession.KeptSaves.Forget(saved);
					return apiResponse.Value!;
				}
				catch(ApiPreconditionFailedException ex) when(what!="") {
					throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
				}
				catch(ApiException ex) when(ex.Question!=null && funcAsk!=null && hasBody && hashSetAnswered.Count<QUESTIONS_MAX
					&& hashSetAnswered.Add(ex.Question.Code))
				{
					string? value=funcAsk(ex.Question);
					if(value==null) {
						throw new ApiConfirmDeclinedException(ex);
					}
					//Refused, so nothing was done with its key: the answered request is another request, with a key of its own.
					JsonObject bodyAnswered=(JsonObject)apiKeptSave.Body.DeepClone();
					if(!(bodyAnswered["Answers"] is JsonObject jsonObjectAnswers)) {
						bodyAnswered["Answers"]=jsonObjectAnswers=new JsonObject();
					}
					jsonObjectAnswers[ex.Question.Code]=value;
					apiKeptSave=new ApiKeptSave(apiKeptSave.Signature,apiKeptSave.ETag,bodyAnswered);
				}
			}
		}

		///<summary>The ETag of a row, for an operation of it that is no plain save.</summary>
		public static string ReadETag<T>(long key) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return PatientsArea.PatientCalls.Read(apiRowTable.Get!,SetupListCalls.Path(apiRowTable.Key,key)).ETag;
		}

		///<summary>Deletes a row the program knows only by its key. Nothing is done for one that is gone already.</summary>
		public static void Delete<T>(long key,IReadOnlyList<KeyValuePair<string,string>>? listQuery=null) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			string eTag;
			try {
				eTag=ReadETag<T>(key);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return;
			}
			SetupListCalls.Send<ApiEmpty>(new ApiCall(apiRowTable.Delete!) { PathValues=SetupListCalls.Path(apiRowTable.Key,key),Query=listQuery,IfMatch=eTag });
		}
		#endregion Requests

		#region Values
		public static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A day as the API takes it: null for the program's empty date.</summary>
		public static DateOnly? ToDay(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		public static JsonNode? ToDayJson(DateTime date) {
			return date.Year<1880 ? null : JsonValue.Create(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
		}

		///<summary>A row of an answer.</summary>
		public static T FromJson<T>(JsonNode? jsonNode,ApiOperation apiOperation) where T:TableBase {
			return jsonNode is JsonObject jsonObject ? (T)ApiRowValues.FromJson(ApiRowTables.Get<T>(),jsonObject,apiOperation.OperationId)
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,typeof(T).Name);
		}
		#endregion Values

		#region Refusals
		///<summary>Tests only: there is no database to check in.</summary>
		public static bool IsCheckFirstSkipped { get; set; }

		///<summary>What the program checks before such a save, in its own words, before anything is sent: staff read what they always read. The API checks the same again,
		///and its words are only read when something changed in between, or when the area is read through the API: then nothing is checked here.</summary>
		public static bool IsCheckedFirst() {
			return !ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup) && !IsCheckFirstSkipped;
		}

		///<summary>Runs a save whose callers know a refusal as an ApplicationException (a delete, a move, a combine). Its message has no name in it (a crash report
		///and the logs write it); what staff read is GetUserText of it. The API away, or no permission, is a refusal too. What somebody else changed too is the window's to ask about.</summary>
		public static T Refusing<T>(Func<T> funcSave) {
			try {
				return funcSave();
			}
			catch(ApiException ex) when(!(ex is Rows.ApiFieldsChangedException)) {
				throw new ClaimsAreaFailedException(ClaimsAreaRouted.GetPlainText(ex),ex);
			}
		}

		///<summary>What staff read when somebody else has combined or deleted one of the records they picked. The API checks that all are there before its first write.</summary>
		public static string GetGoneText(string records) {
			return Lans.g("InsuranceCalls","Somebody else has just combined or deleted one of these "+records+". Nothing was changed. Choose them from the list again.");
		}

		///<summary>Runs a save of several records picked from a list. When one of them is gone, that is said in the program's words (GetGoneText), not "Not found" or a number.
		///records: "plans", "carriers", "discount plans".</summary>
		public static T SayingWhatIsGone<T>(string records,Func<T> funcSave) {
			try {
				return funcSave();
			}
			catch(ApiException ex) when(ex.Status==404 || ex.FieldErrors.Any(x => x.Code=="not_found")) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,GetGoneText(records),null,ex);
			}
		}

		public static void Refusing(Action actionSave) {
			Refusing(() => {
				actionSave();
				return true;
			});
		}

		///<summary>What staff read of a refusal: the program's own words, which the API gives as the detail or as its fields' messages, with the records named;
		///else the exception's message. "" for a save the user stopped at a question.</summary>
		public static string GetUserText(Exception ex) {
			ApiException? apiException=ex as ApiException??ex.InnerException as ApiException;
			if(apiException==null) {
				return ex.Message;
			}
			if(apiException is ApiConfirmDeclinedException) {
				return "";
			}
			if(apiException.UserDetail=="" && apiException.FieldErrors.Any(x => x.Message!="")) {
				return SetupListRefusal.GetText(apiException);
			}
			return ClaimsAreaRouted.GetUserText(apiException);
		}
		#endregion Refusals
	}
}
