// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 5 and 7): the setup lists' saves that are more than one plain row: a record with its rows, a
// list replaced whole, and a question the API asks back. The plain rows are Rows/ApiRows.cs; the areas' own calls are the other files of this folder.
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

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>A save of something the API keeps with one ETag: a record with its rows, or a whole list.</summary>
	public sealed class SetupListSave<TWhole> where TWhole:class {
		///<summary>What the window holds and saves: a save whose answer never came is sent again with the same key by it (ApiKeptSaves).</summary>
		public object Saved { get; }
		///<summary>Says what is saved, so the same save sent again is known from another one.</summary>
		public string Signature { get; }
		///<summary>What changed elsewhere, in the message ("letter merge", "list").</summary>
		public string What { get; }
		public ApiOperation OperationSave { get; }
		///<summary>Reads what is saved with its ETag; null for a new record, which has none.</summary>
		public ApiOperation? OperationRead { get; set; }
		public IReadOnlyDictionary<string,long>? PathValues { get; set; }
		public IReadOnlyDictionary<string,string>? PathTexts { get; set; }
		///<summary>The path's values are of the read alone (a record is read by its key and saved without it).</summary>
		public bool IsPathOfReadOnly { get; set; }
		///<summary>READS-APPT: the version that the window showed, with what it showed ("" and null: none). It is sent without a read before; only when it is no longer the stored one, what is stored is
		///read as without it, so a change that does not matter to this save does not stop it.</summary>
		public string ETagShown { get; set; }="";
		public TWhole? WholeShown { get; set; }
		///<summary>Whether the API has it as the window loaded it; when not, someone else changed it.</summary>
		public Func<TWhole,bool> FuncIsAsLoaded { get; set; }=x => true;
		///<summary>Whether the API has it as it is to be: nothing is sent.</summary>
		public Func<TWhole,bool> FuncIsAsWanted { get; set; }=x => false;
		///<summary>The body, from what was read (null for a new record).</summary>
		public Func<TWhole?,object> FuncMakeBody { get; }
		///<summary>Asks the user the question of a 409 confirm_required, by its Reason; null: nothing is asked, and the refusal stands.</summary>
		public Func<string,bool>? FuncConfirm { get; set; }

		public SetupListSave(object saved,string signature,string what,ApiOperation operationSave,Func<TWhole?,object> funcMakeBody) {
			Saved=saved;
			Signature=signature;
			What=what;
			OperationSave=operationSave;
			FuncMakeBody=funcMakeBody;
		}
	}

	///<summary>The user answered No to a question the API asked: nothing was saved, and the window says nothing more.</summary>
	public sealed class ApiConfirmDeclinedException:ApiException {
		public ApiConfirmDeclinedException(ApiException inner)
			:base(inner.OperationId,inner.Status,inner.Code,inner.RequestId,inner.Message,null,inner)
		{
		}
	}

	///<summary>The calls of this folder, in the signed-in user's session, the one ApiRows uses.</summary>
	public static class SetupListCalls {
		public const string CodeConfirmRequired="confirm_required";
		private static readonly JsonSerializerOptions _jsonSerializerOptionsNulls=MakeOptionsNulls();

		private static JsonSerializerOptions MakeOptionsNulls() {
			JsonSerializerOptions jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options);
			jsonSerializerOptions.DefaultIgnoreCondition=JsonIgnoreCondition.Never;
			jsonSerializerOptions.MakeReadOnly();
			return jsonSerializerOptions;
		}

		///<summary>Whether the business methods of the area go to the API. Throws when it cannot be used (ApiRouting.IsRouted).</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.SetupLists);
		}

		///<summary>Whether this build of the program writes the setup lists itself, answered without the API: for what is not a save (a list read, a window
		///opened, a question asked), which must work while the API is away.</summary>
		public static bool IsDirect() {
			return ApiRouting.FuncIsRoutedOverride!=null ? !ApiRouting.FuncIsRoutedOverride(ApiArea.SetupLists)
				: !ApiRouting.AreasInThisBuild.Contains(ApiArea.SetupLists);
		}

		///<summary>First in a writer of single rows that a routed window no longer calls: were it called, it would write beside the API.</summary>
		public static void CheckDirect(string tableName) {
			if(!IsDirect()) {
				throw new InvalidOperationException("A row of "+tableName+" is saved with its record or list, through the OpenPMS API.");
			}
		}

		public static ApiSession GetSession() {
			return ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		public static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		///<summary>READS-SETUP: what belongs to a record that a list on this computer still has. Gone, the user is told so (ApiDeletedElsewhereException). what: "discount plan".</summary>
		public static T SendOfRecord<T>(ApiCall apiCall,string what) where T:class {
			try {
				return Send<T>(apiCall).Value!;
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				throw new ApiDeletedElsewhereException(ex,what);
			}
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return new Dictionary<string,long> { { name,key } };
		}

		///<summary>A request with every member, null ones as null: a whole save says each column, and null is no key or no date. The string columns are
		///never null here. What the request says of how something was as it was read (ETags, NoteOld) is left out when nobody set it: an earlier server refuses a member that it does not know.</summary>
		public static JsonObject ToBody(object request) {
			if(request is JsonObject jsonObjectRequest) {
				return jsonObjectRequest;
			}
			JsonObject jsonObject=JsonSerializer.SerializeToNode(request,request.GetType(),_jsonSerializerOptionsNulls)!.AsObject();
			foreach(string name in jsonObject.Where(x => x.Value==null && (x.Key=="ETags" || x.Key.EndsWith("Old",StringComparison.Ordinal))).Select(x => x.Key).ToList()) {
				jsonObject.Remove(name);
			}
			return jsonObject;
		}

		///<summary>What a request says, for comparing two.</summary>
		public static string ToText(object request) {
			return ToBody(request).ToJsonString();
		}

		///<summary>A key as the API takes it: none is null.</summary>
		public static long? ToKey(long key) {
			return key==0 ? (long?)null : key;
		}

		///<summary>Text as the program's writers store it.</summary>
		public static string ToText(string? text) {
			return text??"";
		}

		///<summary>Saves it, unless it is saved already (null) or someone else changed it since the window loaded it (ApiPreconditionFailedException).
		///Returns the API's answer, which is what is stored.</summary>
		public static ApiResponse<TWhole>? Save<TWhole>(SetupListSave<TWhole> setupListSave) where TWhole:class {
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(setupListSave.Saved);
			if(setupListSave.OperationRead==null) {
				//A new record. The key of an earlier try that got no answer goes with it, also when it was changed since, as ApiRows.Insert.
				JsonObject jsonObjectBody=ToBody(setupListSave.FuncMakeBody(null));
				apiKeptSave=new ApiKeptSave(setupListSave.Signature,"",jsonObjectBody,apiKeptSave?.IdempotencyKey,apiKeptSave?.Confirm??"");
			}
			else if(apiKeptSave==null || apiKeptSave.Signature!=setupListSave.Signature) {
				apiKeptSave=setupListSave.ETagShown!="" && setupListSave.WholeShown!=null
					? new ApiKeptSave(setupListSave.Signature,setupListSave.ETagShown,ToBody(setupListSave.FuncMakeBody(setupListSave.WholeShown))) : ReadForSave(apiSession,setupListSave);
				if(apiKeptSave==null) {
					return null;
				}
			}
			//Else the same save again after a lost answer, word for word and with its key, as ApiRows.Sync.
			ApiResponse<TWhole> Send(ApiKeptSave apiKeptSaveNow) {
				return SendAsking<TWhole>(apiSession,setupListSave.Saved,apiKeptSaveNow,() => new ApiCall(setupListSave.OperationSave) {
					PathValues=setupListSave.IsPathOfReadOnly ? null : setupListSave.PathValues,PathTexts=setupListSave.IsPathOfReadOnly ? null : setupListSave.PathTexts },
					setupListSave.FuncConfirm);
			}
			try {
				try {
					return Send(apiKeptSave);
				}
				catch(ApiPreconditionFailedException) when(setupListSave.OperationRead!=null && setupListSave.ETagShown!="" && apiKeptSave.ETag==setupListSave.ETagShown) {
					apiKeptSave=ReadForSave(apiSession,setupListSave);//another request, with a key of its own; throws when what this save is about was changed
					return apiKeptSave==null ? null : Send(apiKeptSave);
				}
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,setupListSave.What);
			}
		}

		///<summary>First of a save of something stored: an earlier try of the same object that got no answer, and was changed since, is sent again word for word. Its answer is what is stored, for the comparison to
		///come: else the window's own first try looks like somebody else's change. Null: there is none, or it was refused and did nothing. The same save again is Save's own.</summary>
		public static ApiResponse<TWhole>? FinishKept<TWhole>(object saved,string signature,ApiOperation apiOperation) where TWhole:class {
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || apiKeptSave.Signature==signature) {
				return null;
			}
			try {
				return SendAsking<TWhole>(apiSession,saved,apiKeptSave,() => new ApiCall(apiOperation),null);
			}
			catch(ApiException ex) when(IsRefused(ex)) {
				ApiLog.Write("LOST-CHANGES: a save without an answer was refused when it was sent again: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>The API surely did nothing.</summary>
		internal static bool IsRefused(ApiException ex) {
			return ex.Status>=400 && ex.Status<500 && ex.Status!=401 && ex.Status!=408 && ex.Status!=429 && ex.Code!="idempotency_in_progress" && !ex.IsSaveInDoubt && !ex.IsRecordBusy;
		}

		///<summary>What is stored is read, compared with what the window loaded, and the save made from it. Null: it is stored as it is to be.</summary>
		private static ApiKeptSave? ReadForSave<TWhole>(ApiSession apiSession,SetupListSave<TWhole> setupListSave) where TWhole:class {
			ApiResponse<TWhole> apiResponseRead=apiSession.Send<TWhole>(new ApiCall(setupListSave.OperationRead!) { PathValues=setupListSave.PathValues,
				PathTexts=setupListSave.PathTexts });
			if(apiResponseRead.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(setupListSave.OperationRead!.OperationId,"its ETag");
			}
			if(setupListSave.FuncIsAsWanted(apiResponseRead.Value!)) {
				return null;
			}
			if(!setupListSave.FuncIsAsLoaded(apiResponseRead.Value!)) {
				throw MakeChangedElsewhere(setupListSave.OperationSave,setupListSave.What);
			}
			return new ApiKeptSave(setupListSave.Signature,apiResponseRead.ETag,ToBody(setupListSave.FuncMakeBody(apiResponseRead.Value!)));
		}

		///<summary>Sends a request that may be answered with a question (409 confirm_required): the user is asked, and the same request goes again with
		///the answers given. Throws ApiConfirmDeclinedException for a No. saved: what the program saves, for the key of a try that got no answer.
		///</summary>
		public static ApiResponse<T> SendAsking<T>(object saved,Func<ApiCall> funcMakeCall,object? body,string signature,Func<string,bool>? funcConfirm) where T:class {
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,"",body==null ? new JsonObject() : ToBody(body));
			}
			return SendAsking<T>(apiSession,saved,apiKeptSave,() => {
				ApiCall apiCall=funcMakeCall();
				if(body==null) {
					apiCall.Body=null;
				}
				return apiCall;
			},funcConfirm,hasBody:body!=null);
		}

		private static ApiResponse<T> SendAsking<T>(ApiSession apiSession,object saved,ApiKeptSave apiKeptSave,Func<ApiCall> funcMakeCall,Func<string,bool>? funcConfirm,
			bool hasBody=true) where T:class
		{
			while(true) {
				ApiCall apiCall=funcMakeCall();
				if(hasBody) {
					apiCall.Body=apiKeptSave.Body;
				}
				if(apiKeptSave.ETag!="") {
					apiCall.IfMatch=apiKeptSave.ETag;
				}
				else {
					apiCall.IsCreatingWithoutIfMatch=true;//a new record: Save has read none
				}
				if(apiKeptSave.Confirm!="") {
					apiCall.Query=new[] { new KeyValuePair<string,string>("Confirm",apiKeptSave.Confirm) };
				}
				try {
					ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
					apiSession.KeptSaves.Forget(saved);
					return apiResponse;
				}
				catch(ApiException ex) when(ex.Code==CodeConfirmRequired && ex.ConfirmReason!="" && funcConfirm!=null
					&& !apiKeptSave.Confirm.Split(',').Contains(ex.ConfirmReason,StringComparer.Ordinal))
				{
					if(!funcConfirm(ex.ConfirmReason)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					//Refused, so nothing was done with its key: the answered request is another request, with a key of its own.
					apiKeptSave=new ApiKeptSave(apiKeptSave.Signature,apiKeptSave.ETag,apiKeptSave.Body,null,
						apiKeptSave.Confirm=="" ? ex.ConfirmReason : apiKeptSave.Confirm+","+ex.ConfirmReason);
				}
			}
		}

		///<summary>Someone else changed what the window loaded: refused as the API's own 412 is, with nothing sent.</summary>
		public static ApiPreconditionFailedException MakeChangedElsewhere(ApiOperation apiOperation,string what) {
			ApiPreconditionFailedException apiPreconditionFailedException=new ApiPreconditionFailedException(apiOperation.OperationId,"changed_elsewhere","",what);
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			return apiPreconditionFailedException;
		}

		///<summary>The same with what was changed, a line each, in words for staff; shown only. None: the message alone.</summary>
		public static ApiPreconditionFailedException MakeChangedElsewhere(ApiOperation apiOperation,string what,IReadOnlyCollection<string> listChanged) {
			if(listChanged.Count==0) {
				return MakeChangedElsewhere(apiOperation,what);
			}
			ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,"changed_elsewhere","",
				ApiPreconditionFailedException.GetUserMessage(what)+string.Concat(listChanged.Select(x => "\r\n- "+x)));
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			return apiPreconditionFailedException;
		}

		///<summary>Reads the ETag of one item, then deletes it, with the answers to the API's questions. eTagShown: the version that the window showed; it is sent without the read, which comes only
		///when it is no longer the stored one.</summary>
		public static void Delete(ApiOperation apiOperationGet,ApiOperation apiOperationDelete,string nameKey,long key,Func<string,bool>? funcConfirm=null,string eTagShown="") {
			ApiSession apiSession=GetSession();
			if(eTagShown!="") {
				try {
					SendAsking<ApiEmpty>(apiSession,new object(),new ApiKeptSave("",eTagShown,new JsonObject()),() => new ApiCall(apiOperationDelete) { PathValues=Path(nameKey,key) },funcConfirm,
						hasBody:false);
					return;
				}
				catch(ApiPreconditionFailedException) {//changed since it was shown: deleted all the same, as without eTagShown
				}
			}
			ApiResponse<JsonObject> apiResponse=apiSession.Send<JsonObject>(new ApiCall(apiOperationGet) { PathValues=Path(nameKey,key) });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperationGet.OperationId,"its ETag");
			}
			SendAsking<ApiEmpty>(apiSession,new object(),new ApiKeptSave("",apiResponse.ETag,new JsonObject()),
				() => new ApiCall(apiOperationDelete) { PathValues=Path(nameKey,key) },funcConfirm,hasBody:false);
		}

		///<summary>An enum's value by its name in an answer; one this build does not know cannot be shown or saved, so the answer is refused.</summary>
		public static T ToEnum<T>(string? name,string operationId,string field) where T:struct,Enum {
			if(name!=null && Enum.TryParse(name,ignoreCase:false,out T value) && Enum.IsDefined(value) && !char.IsAsciiDigit(name[0]) && name[0]!='-') {
				return value;
			}
			throw ApiRowValues.MakeInvalidAnswer(operationId,field);
		}

		///<summary>"FieldLocations" for the names of a flags value, in the enum's order; none is no name.</summary>
		public static List<string> ToFlagNames<T>(T value) where T:struct,Enum {
			long bits=Convert.ToInt64(value,CultureInfo.InvariantCulture);
			List<string> listNames=new List<string>();
			foreach(T valueOne in Enum.GetValues<T>()) {
				long bitsOne=Convert.ToInt64(valueOne,CultureInfo.InvariantCulture);
				if(bitsOne>0 && (bitsOne & (bitsOne-1))==0 && (bits & bitsOne)!=0) {
					listNames.Add(valueOne.ToString());
				}
			}
			return listNames;
		}

		public static T FromFlagNames<T>(IEnumerable<string>? enumerableNames,string operationId,string field) where T:struct,Enum {
			long bits=0;
			foreach(string name in enumerableNames??Array.Empty<string>()) {
				bits|=Convert.ToInt64(ToEnum<T>(name,operationId,field),CultureInfo.InvariantCulture);
			}
			return (T)Enum.ToObject(typeof(T),bits);
		}
	}
}
