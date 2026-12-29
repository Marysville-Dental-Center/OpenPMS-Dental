// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, sections 4 and 7): what the saves of images, sheets, eForms, layouts, chart letters and EOBs through the OpenPMS API
// share: whether the area is routed, a save with its Idempotency-Key kept until an answer came, a file sent with its record, and a row as the API has it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>The area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class ImagesCalls {
		///<summary>A file's part of a request: the record beside it says what the file is.</summary>
		private const string MediaFile="application/octet-stream";
		private static readonly TimeSpan _timeoutFile=TimeSpan.FromMinutes(2);
		///<summary>A large file, a video, has more time: as long as this much of it a second takes.</summary>
		private const long _bytesPerSecondSlowest=1024*1024;
		///<summary>422: the file is larger than the server takes, or than its store keeps.</summary>
		public const string CodeFileTooLarge="file_too_large";
		///<summary>What the store takes, by the session it was read in.</summary>
		private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ApiSession,DocumentStore> _conditionalWeakTableStores
			=new System.Runtime.CompilerServices.ConditionalWeakTable<ApiSession,DocumentStore>();

		///<summary>What nobody waits for: a line in the security log.</summary>
		public static BackgroundSaves Background { get; set; }=new BackgroundSaves();

		#region Whether the area is routed
		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.Images);
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, and for what is not a save.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Images)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.Images);
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and images, sheets and forms are saved through the OpenPMS API.");
			}
		}
		#endregion Whether the area is routed

		#region Calls
		public static ApiSession GetSession() {
			IsRouted();//throws when the API cannot be used
			return SetupListCalls.GetSession();
		}

		///<summary>One save. saved: what the program saves (a window, or the row), with which the save's Idempotency-Key is kept while no answer came, so that Save
		///pressed again does nothing twice. pathValues: the record in the path, null for none. eTag: of what is saved, "" for a new record. what: what a refusal calls
		///what someone else changed. listSigners: who signed with Change User, first who signs now.</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,JsonObject? body,IReadOnlyDictionary<string,long>? pathValues=null,string eTag="",
			string what="item",IReadOnlyList<ApiSigner>? listSigners=null,TimeSpan? timeout=null,bool isBackground=false,IReadOnlyList<KeyValuePair<string,string>>? query=null)
			where T:class
		{
			ApiSession apiSession=GetSession();
			string signature=apiOperation.OperationId+" "+string.Join(",",(pathValues??new Dictionary<string,long>()).Select(x => ProcedureCalls.ToText(x.Value)))+" "
				+body?.ToJsonString();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved,signature);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,eTag,body??new JsonObject());
			}
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues,Body=body==null ? null : apiKeptSave.Body,IsBackground=isBackground,Timeout=timeout };
			if(query!=null) {
				apiCall.Query=query.ToArray();
			}
			PutETag(apiCall,apiKeptSave.ETag);
			ApiSigner.PutSeveral(apiCall,listSigners??Array.Empty<ApiSigner>());
			return Send<T>(apiSession,saved,apiKeptSave,apiCall,what);
		}

		///<summary>Sends the save of this object that got no answer again, word for word, so that what became of it is known; null when there is none.</summary>
		public static ApiResponse<T>? SendKeptAgain<T>(object saved,ApiOperation apiOperation,IReadOnlyList<ApiSigner>? listSigners=null) where T:class {
			ApiSession apiSession=GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || !apiKeptSave.Signature.StartsWith(apiOperation.OperationId+" ",StringComparison.Ordinal)) {
				return null;
			}
			ApiCall apiCall=new ApiCall(apiOperation) { Body=apiKeptSave.Body };
			PutETag(apiCall,apiKeptSave.ETag);
			ApiSigner.PutSeveral(apiCall,listSigners??Array.Empty<ApiSigner>());
			return Send<T>(apiSession,saved,apiKeptSave,apiCall,"item");
		}

		///<summary>As SendKeptAgain, first of a new save: null too when it was refused, as it did nothing then.</summary>
		public static ApiResponse<JsonObject>? FinishKept(object saved,ApiOperation apiOperation,IReadOnlyList<ApiSigner>? listSigners=null) {
			try {
				return SendKeptAgain<JsonObject>(saved,apiOperation,listSigners);
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500 && !ex.IsSaveInDoubt && !ex.IsRecordBusy) {
				ApiLog.Write("MA-ROUTE-FORMS: a save without an answer was refused when it was sent again: "+ex.ToLogLine());
				return null;
			}
		}

		private static void PutETag(ApiCall apiCall,string eTag) {
			if(eTag!="") {
				apiCall.IfMatch=eTag;
			}
			else if(apiCall.Operation.RequiresIfMatch) {
				apiCall.IsCreatingWithoutIfMatch=true;
			}
		}

		private static ApiResponse<T> Send<T>(ApiSession apiSession,object saved,ApiKeptSave apiKeptSave,ApiCall apiCall,string what) where T:class {
			try {
				ApiResponse<T> apiResponse=ApiKeptSaves.Send<T>(apiSession,saved,apiKeptSave,apiCall);
				apiSession.KeptSaves.Forget(saved);
				return apiResponse;
			}
			catch(ApiPreconditionFailedException ex) {//changed between the read and the save
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
			}
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,params (string name,string value)[] arrayQuery)
			where T:class
		{
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=pathValues };
			if(arrayQuery.Length>0) {
				apiCall.Query=arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
			}
			return GetSession().Send<T>(apiCall);
		}

		///<summary>Reads a record as a save needs it: with its ETag.</summary>
		public static (JsonObject answer,string eTag) ReadWhole(ApiOperation apiOperation,string pathName,long key) {
			ApiResponse<JsonObject> apiResponse=Read<JsonObject>(apiOperation,Path(pathName,key));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			return (apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Runs a save of the image or mount that a window shows. When it is gone, that is said in the program's words (ApiDeletedElsewhereException).</summary>
		internal static T WhileThere<T>(string what,Func<T> func) {
			try {
				return func();
			}
			catch(ApiException ex) when(ex.Status==404 && !(ex is ApiDeletedElsewhereException)) {
				throw new ApiDeletedElsewhereException(ex,what);
			}
		}

		///<summary>After a 404 of an operation that names more than one record: whether it is this one that is gone.</summary>
		internal static bool IsGone(ApiOperation apiOperationRead,string pathName,long key) {
			try {
				ReadWhole(apiOperationRead,pathName,key);
				return false;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return true;
			}
		}

		///<summary>Whether the API refused to delete or move an image or a mount because a sheet shows it. Its answer does not say which sheet.</summary>
		internal static bool IsOnASheet(ApiException ex) {
			return ex.Status==409 && ex.Code=="on_a_sheet";
		}

		///<summary>The same refusal with the dates of the sheets, as the program has always said it.</summary>
		internal static ApiException MakeOnASheet(ApiException ex,string text,IEnumerable<DateTime> enumerableDates) {
			return new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,text+":\r\n"+string.Join("\r\n",enumerableDates.Select(x => x.ToShortDateString())),null,ex);
		}

		///<summary>Deletes a record as it is now, whoever changed it since the program read it; one that is gone is no error.</summary>
		public static void DeleteWhole(ApiOperation apiOperationRead,ApiOperation apiOperationDelete,string pathName,long key,string what) {
			try {
				string eTag=ReadWhole(apiOperationRead,pathName,key).eTag;
				Save<ApiEmpty>(new object(),apiOperationDelete,null,Path(pathName,key),eTag,what);
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("MA-ROUTE-FORMS: "+what+" "+key+" was gone already: "+ex.ToLogLine());
			}
		}

		///<summary>A file with its record: the API writes both, or neither. fileKey: made once for this file and kept with it, so that the same file sent again after an
		///answer that never came is answered with the record that was made.</summary>
		public static ApiResponse<T> SendFile<T>(ApiOperation apiOperation,string nameJsonPart,JsonObject record,byte[] arrayFile,Guid fileKey,
			IReadOnlyDictionary<string,long>? pathValues=null) where T:class
		{
			ApiCall apiCall=MakeFileCall(apiOperation,nameJsonPart,record,arrayFile,fileKey,pathValues);
			return SendFile<T>(GetSession(),apiCall);
		}

		internal static ApiResponse<T> SendFile<T>(ApiSession apiSession,ApiCall apiCall) where T:class {
			return apiSession.SendMultipart<T>(apiCall,new[] { MediaFile });
		}

		internal static ApiCall MakeFileCall(ApiOperation apiOperation,string nameJsonPart,JsonObject record,byte[] arrayFile,Guid fileKey,
			IReadOnlyDictionary<string,long>? pathValues)
		{
			if(arrayFile.Length==0) {
				throw MakeRefused(apiOperation,422,"empty_file",Lans.g("ImagesCalls","The file is empty."));
			}
			JsonObject body=record.DeepClone().AsObject();
			body["FileKey"]=fileKey.ToString("D");
			body["Sha256"]=Convert.ToHexString(SHA256.HashData(arrayFile)).ToLowerInvariant();
			return new ApiCall(apiOperation) { PathValues=pathValues,Body=body,MultipartJsonName=nameJsonPart,
				//How large a file may be is the server's to say: it refuses one that its store does not take.
				FilePart=new ApiFilePart("File",MediaFile,() => new MemoryStream(arrayFile,writable:false),arrayFile.Length,long.MaxValue),
				Timeout=_timeoutFile+TimeSpan.FromSeconds(arrayFile.Length/_bytesPerSecondSlowest) };
		}

		///<summary>As the other one, for a file that is read while it is sent and may be as large as the server's store takes. The caller's record says which file it is.</summary>
		public static ApiResponse<T> SendFile<T>(ApiOperation apiOperation,string nameJsonPart,JsonObject record,ImageFile imageFile,Guid fileKey,
			IReadOnlyDictionary<string,long>? pathValues=null,string? ifMatch=null) where T:class
		{
			ApiSession apiSession=GetSession();
			if(imageFile.Length==0) {
				throw MakeRefused(apiOperation,422,"empty_file",Lans.g("ImagesCalls","The file is empty."));
			}
			long lengthMax=GetMaxFileBytes(apiSession);
			if(imageFile.Length>lengthMax) {
				throw MakeTooLarge(apiOperation,lengthMax/1024/1024);
			}
			JsonObject body=record.DeepClone().AsObject();
			body["FileKey"]=fileKey.ToString("D");
			body["Sha256"]=imageFile.Sha256;
			try {
				return SendFile<T>(apiSession,new ApiCall(apiOperation) { PathValues=pathValues,IfMatch=ifMatch,Body=body,MultipartJsonName=nameJsonPart,
					FilePart=new ApiFilePart("File",MediaFile,imageFile.Open,imageFile.Length,lengthMax),
					Timeout=_timeoutFile+TimeSpan.FromSeconds(imageFile.Length/_bytesPerSecondSlowest) });
			}
			catch(ApiException ex) when(ex.Status==413 || ex.Code==CodeFileTooLarge) {
				throw MakeTooLarge(apiOperation,ex.MaxFileMegabytes,ex);
			}
		}

		///<summary>The same words, whether the size was known before the file was sent or the server said it. megabytesMax: 0 when the server did not say how much it takes.</summary>
		internal static ApiException MakeTooLarge(ApiOperation apiOperation,long megabytesMax,ApiException? inner=null) {
			return MakeRefused(apiOperation,422,CodeFileTooLarge,megabytesMax==0 ? Lans.g("ImagesCalls","The file is too large to be saved.")
				: Lans.g("ImagesCalls","The file is too large to be saved. The most, in megabytes, is")+" "+megabytesMax+".",inner);
		}

		///<summary>The largest file the server takes (getDocumentStore), read once in a session. A server that names none decides by itself when it gets the file. So it does for a user
		///without the Imaging module, who may not ask it but may keep the letter or the sheet of another window (bug 103).</summary>
		internal static long GetMaxFileBytes(ApiSession apiSession) {
			if(!_conditionalWeakTableStores.TryGetValue(apiSession,out DocumentStore? documentStore)) {
				try {
					documentStore=apiSession.Send<DocumentStore>(new ApiCall(ApiOperations.GetDocumentStore)).Value!;
				}
				catch(ApiForbiddenException ex) {
					ApiLog.Write("MA-ROUTE-IMAGES: the largest file is not known to this user, the server decides: "+ex.ToLogLine());
					documentStore=new DocumentStore();
				}
				_conditionalWeakTableStores.AddOrUpdate(apiSession,documentStore);
			}
			return documentStore.MaxFileBytes??long.MaxValue;
		}

		///<summary>Whether a save that failed may have been done all the same: no answer came, or none that says what became of it.</summary>
		public static bool IsWithoutAnswer(ApiException apiException) {
			return apiException.Status==0 || apiException.Status>=500;
		}

		public static Dictionary<string,long> Path(string name,long key) {
			return SetupListCalls.Path(name,key);
		}
		#endregion Calls

		#region Rows
		///<summary>A row of an answer as the program's class.</summary>
		public static T ToRow<T>(JsonNode? jsonNode,ApiOperation apiOperation,string field) where T:TableBase {
			if(!(jsonNode is JsonObject jsonObject)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
			}
			return (T)ApiRowValues.FromJson(FormTables.Get<T>(),jsonObject,apiOperation.OperationId);
		}

		public static List<T> ToRows<T>(JsonNode? jsonNode,ApiOperation apiOperation,string field) where T:TableBase {
			if(!(jsonNode is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
			}
			return jsonArray.Select(x => ToRow<T>(x,apiOperation,field)).ToList();
		}

		///<summary>The members of a request in which the two rows differ, of the columns a save takes. The clinic of an old row can be below 0, which the API answers as none.
		///</summary>
		public static JsonObject ToChanges<T>(T rowNew,T rowOld) where T:TableBase {
			return ToBody(rowNew,FormTables.Get<T>().Fields.Where(x => x.Column.Uses!=ApiRowUse.None
				&& ApiRowValues.IsChanged(x,rowNew,rowOld) && !(IsNoClinic(x,rowNew) && IsNoClinic(x,rowOld))));
		}

		private static bool IsNoClinic(ApiRowField apiRowField,TableBase row) {
			return apiRowField.Column.Name==nameof(Clinic.ClinicNum) && (ApiRowValues.FromField(apiRowField,row) is long clinicNum ? clinicNum<=0 : true);
		}

		///<summary>Every column a save takes.</summary>
		public static JsonObject ToCreate<T>(T row) where T:TableBase {
			return ToBody(row,FormTables.Get<T>().Fields.Where(x => x.Column.Uses!=ApiRowUse.None && !ApiLeftOut.IsNotKnown(x,row)));
		}

		private static JsonObject ToBody<T>(T row,IEnumerable<ApiRowField> enumerableFields) where T:TableBase {
			ApiRowTable apiRowTable=FormTables.Get<T>();
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in enumerableFields) {
				jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,row);
			}
			return jsonObject;
		}

		public static bool IsSameButLineEnds(string? text1,string? text2) {
			return ToOneLineEnd(text1)==ToOneLineEnd(text2);
		}

		private static string ToOneLineEnd(string? text) {
			return (text??"").Replace("\r\n","\n").Replace("\r","\n");
		}

		public static bool IsSameMinute(DateTime dateTime1,DateTime dateTime2) {
			return dateTime1.Ticks/TimeSpan.TicksPerMinute==dateTime2.Ticks/TimeSpan.TicksPerMinute;
		}

		public static long GetKey(JsonNode? jsonNode,ApiOperation apiOperation,string field) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out long key) && key>0 ? key
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
		}

		public static JsonArray ToArray(IEnumerable<JsonObject> enumerable) {
			return new JsonArray(enumerable.Select(x => (JsonNode?)x).ToArray());
		}
		#endregion Rows

		///<summary>A 403 for a permission that the user does not have, of an operation that lists none, because it depends on what is sent (uploadDocumentFile and createDocument, by where the document comes
		///from), from an API that doesn't name it yet: only the program knows which one it was.</summary>
		public static bool IsUnnamed(ApiForbiddenException ex) {
			return ex.Code=="not_granted" && !ex.IsPermissionNamed;
		}

		///<summary>The same refusal with the permission that was asked, for one that IsUnnamed.</summary>
		public static ApiForbiddenException MakeNotGranted(ApiForbiddenException ex,EnumPermType enumPermType) {
			return new ApiForbiddenException(ex.OperationId,ex.Code,ex.RequestId,"Not authorized for "+ApiTransport.GetPermissionNames(enumPermType.ToString())+".");
		}

		///<summary>A refusal with the program's own message, made here.</summary>
		public static ApiException MakeRefused(ApiOperation apiOperation,int status,string code,string message,Exception? inner=null) {
			ApiException apiException=new ApiException(apiOperation.OperationId,status,code,(inner as ApiException)?.RequestId??"",message,null,inner);
			ApiLog.Write("MA-ROUTE-FORMS: "+apiException.ToLogLine());
			return apiException;
		}
	}
}
