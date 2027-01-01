// MA-ROUTE-APPT (docs/specs/api-appointments.md, sections 4 and 7): what the saves of appointments and schedules share: whether the area is switched on, the work
// that still writes the tables itself, and one save: its Idempotency-Key kept until an answer came, the API's questions put to the user and answered in the same
// request, and someone else's change told, never overwritten.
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

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>The answers to an operation's questions, by the question's code, as the API names them.</summary>
	public static class AppointmentAnswer {
		public const string Yes="Yes";
		public const string No="No";
		public const string AppointmentsDeleted="appointments_deleted";
		public const string ProceduresMoved="procedures_moved";
		public const string Specialty="specialty";
		public const string RecallUnscheduled="recall_unscheduled";
		public const string InsurancePlans="insurance_plans";
		public const string Frequency="frequency";
		public const string Prospective="prospective";
		public const string NotProspective="not_prospective";
		public const string ResetConfirmation="reset_confirmation";
		public const string ProviderFee="provider_fee";
		public const string CompletedProvider="completed_provider";
		///<summary>Combine Operatories, and Update Provs on Future Appts.</summary>
		public const string AppointmentsMoved="appointments_moved";
		public const string UpdateProviders="update_providers";
		private static readonly HashSet<string> _hashSetChoices=new HashSet<string>(StringComparer.Ordinal) { Prospective,NotProspective,ResetConfirmation,ProviderFee,
			CompletedProvider };

		///<summary>Whether a No goes on, the other way. A No to any other question saves nothing.</summary>
		public static bool IsNoAChoice(string code) {
			return _hashSetChoices.Contains(code);
		}

		///<summary>What the API says of completed procedures whose provider stays (in three forms), which the program tells before the save.</summary>
		private const string TEXT_PROVIDER_STAYS="The appointment provider does not match the provider on at least one";

		///<summary>The warnings of an answer but for what the user was told already. isProviderTold: that the completed procedures keep their provider, and why.</summary>
		public static List<string> GetWarningsUntold(IEnumerable<string> enumerableWarnings,bool isProviderTold) {
			return enumerableWarnings.Where(x => !isProviderTold || !x.StartsWith(TEXT_PROVIDER_STAYS,StringComparison.Ordinal)).ToList();
		}

		public static string Of(bool isYes) {
			return isYes ? Yes : No;
		}
	}

	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class AppointmentCalls {
		///<summary>More than any save asks: an API that keeps asking is stopped.</summary>
		private const int QUESTIONS_MAX=30;
		///<summary>Set while work runs that the API has no operation for yet (KeepDirect), for its own thread and what it starts.</summary>
		private static readonly AsyncLocal<int> _asyncLocalKeptDirect=new AsyncLocal<int>();

		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return _asyncLocalKeptDirect.Value==0 && ApiRouting.IsRouted(ApiArea.Appointments);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return _asyncLocalKeptDirect.Value==0 && (ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Appointments)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.Appointments));
		}

		///<summary>Whether the plain readers of appointments ask the API (PLAIN-READS). Not inside KeepDirect: a save that writes the tables itself works on the database's rows.</summary>
		public static bool IsPlainReadOn() {
			return _asyncLocalKeptDirect.Value==0 && ApiRouting.IsReadRouted(ApiArea.Appointments);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and appointments and schedules are saved through the OpenPMS API.");
			}
		}

		///<summary>For what the API does not serve before its second round (docs/port-notes/MA-ROUTE-APPT.md, "Not routed"): until the result is disposed, the
		///area's tables are written directly, on this thread and in what it starts. Every use must be gone before the area is switched on.</summary>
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

		#region One save
		public static Dictionary<string,long> Path(string name,long key) {
			return new Dictionary<string,long> { [name]=key };
		}

		///<summary>A read, or a save without questions, an ETag or a record of its own that a retry must know again.</summary>
		public static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return SetupListCalls.Send<T>(apiCall);
		}

		///<summary>What a kept save is known by (ApiKeptSave.Signature).</summary>
		internal static string GetSignature(ApiOperation apiOperation,JsonObject? body,IReadOnlyDictionary<string,long>? pathValues=null) {
			return apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ToText(x.Value)))+" "+body?.ToJsonString();
		}

		///<summary>One save. saved: what the program saves (a window's row), with which its Idempotency-Key is kept while no answer came. funcReadETag: reads the ETag of
		///what is saved, and throws when someone else changed it since; called unless the same save is sent again after a lost answer. isCreating: a new record,
		///which must not be added twice: the key of a try without an answer goes with it, also when it was changed since. funcAsk: puts a question of the API to the
		///user and returns the answer, null to stop. what: what changed elsewhere, in a refusal. eTagShown: the version that the screen showed; it is sent without a read, and only when
		///it is no longer the stored one funcReadETag is called: a change that does not matter to this save does not stop it. Throws ApiConfirmDeclinedException when the user stopped it.
		///</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,JsonObject? body,Func<ApiQuestion,string?>? funcAsk=null,
			IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,bool isCreating=false,string what="appointment",TimeSpan? timeout=null,
			string eTagShown="",ApiKeptSave? apiKeptSaveAgain=null)
			where T:class
		{
			ApiSession apiSession=SetupListCalls.GetSession();
			//apiKeptSaveAgain: one that got no answer, once more, word for word (body is its own)
			string signature=apiKeptSaveAgain?.Signature??GetSignature(apiOperation,body,pathValues);
			ApiKeptSave? apiKeptSave=apiKeptSaveAgain??apiSession.KeptSaves.Get(saved,signature);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,eTagShown!="" ? eTagShown : funcReadETag?.Invoke()??"",body??new JsonObject(),isCreating ? apiKeptSave?.IdempotencyKey : null);
			}
			HashSet<string> hashSetAsked=new HashSet<string>(StringComparer.Ordinal);
			while(true) {
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=body==null ? null : apiKeptSave.Body };
				if(timeout!=null) {
					apiCall.Timeout=timeout.Value;
				}
				if(apiKeptSave.ETag!="") {
					apiCall.IfMatch=apiKeptSave.ETag;
				}
				else if(apiOperation.RequiresIfMatch) {
					apiCall.IsCreatingWithoutIfMatch=true;//a new record
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
					apiSession.KeptSaves.Forget(saved);
					return apiResponse;
				}
				catch(ApiPreconditionFailedException) when(eTagShown!="" && funcReadETag!=null && apiKeptSave.ETag==eTagShown) {//something of it was changed since it was drawn
					eTagShown="";
					apiKeptSave=new ApiKeptSave(signature,funcReadETag(),apiKeptSave.Body);//another request, with a key of its own; throws when what this save is about was changed
				}
				catch(ApiPreconditionFailedException ex) {//changed between the read and the save
					throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
				}
				catch(ApiException ex) when(ex.Question!=null && funcAsk!=null && body!=null && hashSetAsked.Count<QUESTIONS_MAX && hashSetAsked.Add(ex.Question.Code)) {
					string? value=funcAsk(ex.Question);
					if(value==null || (value==AppointmentAnswer.No && !AppointmentAnswer.IsNoAChoice(ex.Question.Code))) {
						throw new ApiConfirmDeclinedException(ex);
					}
					//Refused, so nothing was done with its key: the answered request is another request, with a key of its own.
					JsonObject bodyAnswered=(JsonObject)apiKeptSave.Body.DeepClone();
					if(!(bodyAnswered["Answers"] is JsonObject jsonObjectAnswers)) {
						jsonObjectAnswers=new JsonObject();
						bodyAnswered["Answers"]=jsonObjectAnswers;
					}
					jsonObjectAnswers[ex.Question.Code]=value;
					apiKeptSave=new ApiKeptSave(signature,apiKeptSave.ETag,bodyAnswered);
				}
			}
		}

		///<summary>Reads a record for its ETag.</summary>
		public static ApiResponse<JsonObject> Read(ApiOperation apiOperation,IReadOnlyDictionary<string,long> pathValues) {
			ApiResponse<JsonObject> apiResponse=Send<JsonObject>(new ApiCall(apiOperation) { PathValues=pathValues });
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
		}
		#endregion One save

		#region Values
		public static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A generated request as JSON, without its members left null.</summary>
		public static JsonObject ToBody(object request) {
			return JsonSerializer.SerializeToNode(request,request.GetType(),ApiJson.Options)!.AsObject();
		}

		public static JsonArray ToArray(IEnumerable<long> enumerableNums) {
			return new JsonArray(enumerableNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		public static string ToDate(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>A date and time with the practice's offset, null for none.</summary>
		public static JsonNode? ToDateTime(DateTime dateTime) {
			return dateTime.Year<1880 ? null : JsonValue.Create(PracticeClock.ToApiText(dateTime));
		}

		///<summary>HH:MM:SS, 24:00:00 at most.</summary>
		public static string ToTime(TimeSpan timeSpan) {
			return ((long)timeSpan.TotalHours).ToString("00",CultureInfo.InvariantCulture)+timeSpan.ToString("':'mm':'ss",CultureInfo.InvariantCulture);
		}

		public static JsonNode? ToKey(long key) {
			return key==0 ? null : JsonValue.Create(key);
		}

		public static JsonObject ToAnswers(IReadOnlyDictionary<string,string> dictAnswers) {
			return new JsonObject(dictAnswers.Select(x => new KeyValuePair<string,JsonNode?>(x.Key,JsonValue.Create(x.Value))));
		}

		public static List<long> GetNums(JsonObject jsonObject,string name,string operationId) {
			if(!(jsonObject[name] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,name);
			}
			return jsonArray.Select(x => x is JsonValue jsonValue && jsonValue.TryGetValue(out long value) ? value : throw ApiRowValues.MakeInvalidAnswer(operationId,name))
				.ToList();
		}
		#endregion Values
	}
}
