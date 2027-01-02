// The one sender of requests to the OpenPMS API, waiting (Send) or awaited (SendAsync), with the token, Idempotency-Key, If-Match, JSON, the answer's
// ETag and every failure as an ApiException. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3 and 3.11); READS-G, piece G1
// (docs/specs/api-reads.md, sections 5.3 and 15.1): both ways are one piece of code. Piece G2: what an answer says of itself (ApiAnswerSays.cs), "has it changed?" and compression.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The answer type of an operation that answers with no body (204).</summary>
	public sealed class ApiEmpty {
	}

	///<summary>One call: the operation, its path values and query, the body, the ETag for If-Match, the bearer token, and the Idempotency-Key (null:
	///the transport makes one for an operation that takes one, and keeps it for the call's retry).</summary>
	public sealed class ApiCall {
		public ApiOperation Operation { get; }
		public IReadOnlyDictionary<string,long>? PathValues { get; set; }
		///<summary>MA-ROUTE-1: the path's values that are texts (a category, a dashboard group's name), each sent as one escaped segment.</summary>
		public IReadOnlyDictionary<string,string>? PathTexts { get; set; }
		public IReadOnlyList<KeyValuePair<string,string>>? Query { get; set; }
		///<summary>The operation's request type, or a JsonObject (API-2, 3.7.1): a partial update that must send an explicit null, or keep fields this
		///build does not know.</summary>
		public object? Body { get; set; }
		///<summary>API-1: JSON members of Body written as null (the JSON options write no null otherwise). A PUT sends only the fields it changes, and
		///null clears one (the specification's style); each name must be a field whose schema allows null (ApiNullableFields), left null in Body.
		///</summary>
		public IReadOnlyCollection<string>? NullFields { get; set; }
		///<summary>API-1: the answer is a secret shown once (a new PIN, an enroll code): its bytes are cleared once read.</summary>
		public bool IsAnswerSecret { get; set; }
		public string? IfMatch { get; set; }
		///<summary>"Has it changed?": the ETag of what the program shows, for a GET that answers with JSON. Unchanged is an answer without a value (ApiResponse.IsUnchanged). Left out when a person asked for
		///a refresh.</summary>
		public string? IfNoneMatch { get; set; }
		///<summary>The screen that the save shall answer with, one of ApiOperation.Screens; what became of it is in ApiResponse.Screen.</summary>
		public ApiNamedScreen? Screen { get; set; }
		///<summary>CRM-3c: an operation that requires If-Match once its object exists, sent without it to create the object (updateCommSoftphone
		///when the workstation has no softphone record yet; the API creates it). Only after a read answered 404. Or to an operation that
		///takes If-Match only with what it changes of the object itself (updateEtransNote without Note).</summary>
		public bool IsCreatingWithoutIfMatch { get; set; }
		public string? AccessToken { get; set; }
		///<summary>Change User of a signature box: the access tokens of the people who sign, when they are not the signed-in user (ApiSigner.Put); for an operation that
		///takes them (ApiOperation.Signers). Sent in their headers and nowhere else: never logged, kept or put in a message.</summary>
		internal string? TokenSigner { get; set; }
		internal string? TokenSigner2 { get; set; }
		///<summary>With TokenSigner: the others who sign, for an operation that takes several persons in Openpms-Signer (ApiSigner.PutSeveral).</summary>
		internal string[]? ArrayTokensSignerMore { get; set; }
		public string? IdempotencyKey { get; set; }
		///<summary>The call's time limit; null for ApiTransport.DefaultTimeout.</summary>
		public TimeSpan? Timeout { get; set; }
		///<summary>CLAIMS-MOVE-12 (F28): the caller's own cancellation (a window's Cancel, another patient): the call stops waiting and throws
		///OperationCanceledException, never retried. None by default. The one token of Send and SendAsync.</summary>
		public CancellationToken CancellationToken { get; set; }
		///<summary>Sent as Openpms-Background: true, so the API serves it without counting it as the session's activity: a request the program makes
		///on its own, without the user's input (the event stream's reconnect after a drop), and the token refresh such a request needs (3.14; ApiSession
		///marks it). Any operation may carry it (common.yaml Background).</summary>
		public bool IsBackground { get; set; }
		///<summary>Sent as Openpms-Background: reread: a person asks to see the same thing once more. It counts as activity, but is no second opening of the record in the audit trail. The API writes the
		///first one in any case.</summary>
		public bool IsReread { get; set; }
		///<summary>Failure statuses the operation answers with its own schema, read as an answer (getHealth's 503 with a SystemHealth).</summary>
		public IReadOnlyCollection<int>? StatusesAsAnswer { get; set; }
		///<summary>False: never sent twice, not even when the connection failed (the sign-out at log off).</summary>
		public bool IsRetryAllowed { get; set; }=true;
		///<summary>CRM-2 (docs/specs/crm.md, 14.12): a file sent with the body as multipart/form-data (ApiTransport.SendMultipart): the body goes as
		///the JSON part named MultipartJsonName, the file as its own part. Null: the body is JSON alone.</summary>
		public ApiFilePart? FilePart { get; set; }
		///<summary>The name of the JSON part of a multipart body ("Text" for sendCommText).</summary>
		public string MultipartJsonName { get; set; }="";
		///<summary>CH-API (docs/specs/clearinghouse-openpms-api.md, 2): an X12 interchange sent as the body, application/edi-x12 (ApiTransport.SendX12).
		///Null: no X12 body.</summary>
		public string? X12Body { get; set; }
		///<summary>CH-API: the Prefer header (RFC 7240), "wait=120" or "respond-async"; null sends none. Only the tokens the specification names.</summary>
		public string? Prefer { get; set; }

		public ApiCall(ApiOperation apiOperation) {
			Operation=apiOperation;
		}
	}

	///<summary>CRM-2: a file part of a multipart/form-data body: its part name, media type and bytes, kept in memory only (never logged).</summary>
	public sealed class ApiFilePart {
		public string Name { get; }
		public string MediaType { get; }
		public long Length { get; }
		///<summary>The most bytes the part may have.</summary>
		public long MaxLength { get; }
		private readonly Func<System.IO.Stream> _funcOpen;

		public ApiFilePart(string name,string mediaType,byte[] bytes)
			:this(name,mediaType,() => new System.IO.MemoryStream(bytes,writable:false),bytes.Length,ApiTransport.MaxAnswerBytes) {
		}

		///<summary>MA-ROUTE-IMAGES: a file that is read while it is sent, never whole in memory. funcOpen: opens it from its start, once for each try. maxLength: what the server
		///takes (getDocumentStore, MaxFileBytes).</summary>
		public ApiFilePart(string name,string mediaType,Func<System.IO.Stream> funcOpen,long length,long maxLength) {
			Name=name;
			MediaType=mediaType;
			Length=length;
			MaxLength=maxLength;
			_funcOpen=funcOpen;
		}

		///<summary>The file from its start; who opens it disposes it.</summary>
		public System.IO.Stream Open() {
			return _funcOpen();
		}
	}

	///<summary>A successful answer: the status, the value (null for ApiEmpty), the ETag (raw, as it goes back in If-Match; "" when none), whether it
	///replays the first answer to the same Idempotency-Key, and the key that was sent.</summary>
	public sealed class ApiResponse<T> where T:class {
		public int Status { get; }
		public T? Value { get; }
		public string ETag { get; }
		public bool IsReplayed { get; }
		public string IdempotencyKey { get; }
		///<summary>The answer's Date header, or null.</summary>
		public DateTimeOffset? Date { get; }
		///<summary>When the answer arrived, by the workstation's clock (the transport's TimeProvider).</summary>
		public DateTimeOffset ReceivedAt { get; }
		///<summary>The refresh signals (signalod) the save wrote, of an answer without a body to say them in (Openpms-Signal-Nums).</summary>
		public IReadOnlyList<long> ListSignalNums { get; internal set; }=Array.Empty<long>();
		///<summary>A read: how new the answer is. A save: what its screens must have from now on. Null when the answer does not say, which is no failure unless the operation promises it
		///(ApiOperation.IsAsOfAlways).</summary>
		public ApiAsOf? AsOf { get; internal set; }
		///<summary>304: what the program has under ApiCall.IfNoneMatch is still so. There is no Value.</summary>
		public bool IsUnchanged => Status==304;
		///<summary>Where the server's time went, or null. For measuring only.</summary>
		public ApiServerTiming? ServerTiming { get; internal set; }
		///<summary>What became of the screen that the save named (ApiCall.Screen); null when it named none.</summary>
		public ApiNamedScreenAnswer? Screen { get; internal set; }

		public ApiResponse(int status,T? value,string eTag,bool isReplayed,string idempotencyKey,DateTimeOffset? date,DateTimeOffset receivedAt) {
			Status=status;
			Value=value;
			ETag=eTag;
			IsReplayed=isReplayed;
			IdempotencyKey=idempotencyKey;
			Date=date;
			ReceivedAt=receivedAt;
		}
	}

	///<summary>CH-API (docs/specs/clearinghouse-openpms-api.md, 2): the answer of a call that speaks X12. X12: the interchange (a 999, TA1, 271 or a
	///report), or null when the answer is JSON (a 202: the payer is slow; fetch Location after RetryAfterSeconds). InquiryNum: the Openpms-Inquiry
	///header, or null.</summary>
	public sealed class ApiX12Answer {
		public int Status { get; }
		public string? X12 { get; }
		public string Location { get; }
		public int? RetryAfterSeconds { get; }
		public long? InquiryNum { get; }
		public bool IsReplayed { get; }
		public string IdempotencyKey { get; }

		public ApiX12Answer(int status,string? x12,string location,int? retryAfterSeconds,long? inquiryNum,bool isReplayed,string idempotencyKey) {
			Status=status;
			X12=x12;
			Location=location;
			RetryAfterSeconds=retryAfterSeconds;
			InquiryNum=inquiryNum;
			IsReplayed=isReplayed;
			IdempotencyKey=idempotencyKey;
		}
	}

	///<summary>CRM-1: a media answer (a recording, a voicemail's audio): the status, its media type (lower case, without parameters) and its bytes,
	///kept in memory only.</summary>
	public sealed class ApiMedia {
		public int Status { get; }
		public string MediaType { get; }
		public byte[] Bytes { get; }

		public ApiMedia(int status,string mediaType,byte[] bytes) {
			Status=status;
			MediaType=mediaType;
			Bytes=bytes;
		}
	}

	///<summary>READS-IMAGES: what became of a stored file that was asked for (ApiTransport.SendForFile).</summary>
	public sealed class ApiFileAnswer {
		///<summary>The version that was asked about (If-None-Match) is still the one that is stored; nothing was written.</summary>
		public bool IsUnchanged { get; }
		///<summary>The file's version, "" when the answer has none.</summary>
		public string ETag { get; }
		public long Length { get; }

		public ApiFileAnswer(bool isUnchanged,string eTag,long length) {
			IsUnchanged=isUnchanged;
			ETag=eTag;
			Length=length;
		}
	}

	///<summary>The JSON options of every request and answer: the property names exactly as the specification has them, nulls not written, unknown
	///members skipped (the specification adds fields within v1), numbers strict. Read-only once made.</summary>
	public static class ApiJson {
		public static JsonSerializerOptions Options { get; }=CreateOptions();

		private static JsonSerializerOptions CreateOptions() {
			JsonSerializerOptions jsonSerializerOptions=new JsonSerializerOptions(JsonSerializerDefaults.General);
			jsonSerializerOptions.DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull;
			jsonSerializerOptions.PropertyNameCaseInsensitive=false;
			jsonSerializerOptions.NumberHandling=JsonNumberHandling.Strict;
			jsonSerializerOptions.UnmappedMemberHandling=JsonUnmappedMemberHandling.Skip;
			jsonSerializerOptions.MaxDepth=64;
			jsonSerializerOptions.TypeInfoResolver=new DefaultJsonTypeInfoResolver();
			jsonSerializerOptions.MakeReadOnly();
			return jsonSerializerOptions;
		}
	}

	///<summary>Sends calls to one API server over one HttpClient (ApiHttp). One piece of code sends both ways: with isAsync false it takes HttpClient.Send
	///and a synchronous read of the answer and never awaits anything that is not done, so its task is complete when it returns (TakeCompleted) and no
	///thread waits for a task (CLAUDE.md, "C#"); with isAsync true it awaits the same steps. Only this server's base URI is ever requested. Retries once, at once, only a GET, a POST that only reads, or a call with an
	///Idempotency-Key (a POST, and since API-ROWS a PUT that takes one) whose connection failed before an answer; never an answer, never any other PUT
	///or a DELETE, and it never sleeps. Accepts JSON and problem
	///details answers of at most MaxAnswerBytes only.</summary>
	public sealed class ApiTransport:IDisposable {
		public static readonly TimeSpan DefaultTimeout=TimeSpan.FromSeconds(30);
		public const int MaxAnswerBytes=16*1024*1024;
		///<summary>The most values that one filter has in one address; more are asked in portions. The service allows 1,000, but its server takes 16 KB for the address and all headers together, and a key has up to
		///19 digits.</summary>
		public const int ValuesPerCall=500;
		///<summary>503: the store of the practice's images and files does not answer the API. Try again later; never a sign that something is missing or was deleted.</summary>
		public const string CodeStoreUnavailable="store_unavailable";
		private const string MessageStoreUnavailable="The image store cannot be reached right now, so this was not finished. Nothing is lost: try again in a few minutes.";
		private const string MediaJson="application/json";
		private const string MediaProblem="application/problem+json";
		private const string EncodingGzip="gzip";
		///<summary>API-EVENTS: the event stream's answer (streamEvents).</summary>
		private const string MediaEventStream="text/event-stream";
		///<summary>A request the API serves without counting it as the session's activity (the specification's session rules).</summary>
		public const string HeaderBackground="Openpms-Background";
		///<summary>The person who makes a signature with this request, and the one who makes a group note's second.</summary>
		public const string HeaderSigner="Openpms-Signer";
		public const string HeaderSigner2="Openpms-Signer2";
		///<summary>CH-API: X12 at the boundary (the clearinghouse).</summary>
		public const string MediaX12="application/edi-x12";
		///<summary>API-PIN2 (3.12): createAuthSession's 403 for a user the communication settings name as a service account (ExcludedUserNames).</summary>
		public const string CodeServiceAccount="service_account";
		public const string MessageServiceAccount="The OpenPMS API does not sign people in as this user: it is a service account that programs use. Sign in "
			+"to Open PMS as yourself.";
		///<summary>createAuthSession's 403 for somebody who signed in with a badge alone and has no stored password (docs/port-notes/ANS-ACCESS.md, "Badges"). The log-on window refuses them first.</summary>
		public const string CodeBadgeNeedsPassword="badge_needs_password";
		private readonly HttpClient _httpClient;
		private readonly bool _isHttpClientOwned;
		private readonly ApiServerCertificateValidator? _apiServerCertificateValidator;
		private readonly Action<string> _actionLog;
		private readonly TimeProvider _timeProvider;
		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.1): told of every call that got no answer and every answer; null notes nothing.</summary>
		private readonly ApiFailFast? _apiFailFast;
		///<summary>READS-RD9: told of the time that each answer says; null notes nothing.</summary>
		private readonly ApiServerClock? _apiServerClock;
		private readonly ApiRequestLog _apiRequestLog;

		public ApiAddress Address { get; }

		///<summary>actionLog gets one line per failure (ApiException.ToLogLine and the reason of a refused certificate); null logs to the program's log
		///folder OpenPmsApi. apiFailFast, when given, is told of each call that got no answer (it could not connect, or the time ran out) and of
		///each answer, whatever its status.</summary>
		public ApiTransport(ApiAddress apiAddress,HttpClient httpClient,ApiServerCertificateValidator? apiServerCertificateValidator,
			Action<string>? actionLog=null,bool isHttpClientOwned=true,TimeProvider? timeProvider=null,ApiFailFast? apiFailFast=null,ApiServerClock? apiServerClock=null,
			ApiRequestLog? apiRequestLog=null)
		{
			Address=apiAddress;
			_httpClient=httpClient;
			_apiServerCertificateValidator=apiServerCertificateValidator;
			_actionLog=actionLog??ApiLog.Write;
			_isHttpClientOwned=isHttpClientOwned;
			_timeProvider=timeProvider??TimeProvider.System;
			_apiFailFast=apiFailFast;
			_apiServerClock=apiServerClock;
			_apiRequestLog=apiRequestLog??ApiConnection.RequestLog;
		}

		///<summary>Sends the call and returns the answer, or throws ApiException (ApiUnavailableException, ApiPreconditionFailedException,
		///ApiForbiddenException). T is the operation's answer type, ApiEmpty for none, or JsonObject for an operation that answers with an object (API-2:
		///every field kept, also those this build does not know). Throws ArgumentException or InvalidOperationException, before
		///anything is sent, for a call the operation does not allow (a PUT or DELETE without If-Match, a token missing, a body of the wrong type).</summary>
		public ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			CheckNoFile(apiCall);
			return TakeCompleted(SendChecked<T>(false,apiCall));
		}

		///<summary>Send for a window that must go on answering the mouse: the same call with the same checks, retry, time limits, failures and log. Nothing of it runs on the
		///caller's thread, not even making the request or reading the JSON; the caller's await comes back where the caller was. apiCall belongs to the call until it ends:
		///the caller does not change it. Cancelled by apiCall.CancellationToken with an OperationCanceledException.</summary>
		public async Task<ApiResponse<T>> SendAsync<T>(ApiCall apiCall) where T:class {
			await LeaveCallersThread();
			CheckNoFile(apiCall);
			return await SendChecked<T>(true,apiCall).ConfigureAwait(false);
		}

		///<summary>For ApiSession, which has its own Send and SendAsync over one piece of code.</summary>
		internal ValueTask<ApiResponse<T>> Send<T>(bool isAsync,ApiCall apiCall) where T:class {
			CheckNoFile(apiCall);
			return SendChecked<T>(isAsync,apiCall);
		}

		private static void CheckNoFile(ApiCall apiCall) {
			if(apiCall.FilePart!=null) {
				throw new ArgumentException(apiCall.Operation.OperationId+": a call with a file goes through SendMultipart.",nameof(apiCall));
			}
		}

		///<summary>The first await of an asynchronous call: what follows runs on a thread of the pool.</summary>
		internal static ConfiguredTaskAwaitable LeaveCallersThread() {
			return System.Threading.Tasks.Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
		}

		///<summary>The result, or the exception as it was thrown, of the shared code run with isAsync false. That way awaits nothing that is not done, so this never waits;
		///a change that breaks the rule throws here at once instead of making a window wait for a task.</summary>
		internal static TResult TakeCompleted<TResult>(ValueTask<TResult> valueTask) {
			if(!valueTask.IsCompleted) {
				throw new InvalidOperationException("The synchronous way of a call to the OpenPMS API awaited something.");
			}
			return valueTask.GetAwaiter().GetResult();
		}

		///<summary>CRM-2 (docs/specs/crm.md, 14.12): sends the call's body as multipart/form-data: the body as a JSON part named MultipartJsonName and
		///FilePart as a file part, whose media type must be one of mediaTypesAllowed and whose size is at most its MaxLength (refused before anything is
		///sent otherwise). The answer, failures, retries (with the same Idempotency-Key) and the log as for Send; the file is never logged.</summary>
		public ApiResponse<T> SendMultipart<T>(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) where T:class {
			ApiFilePart? apiFilePart=apiCall.FilePart;
			if(apiFilePart==null || apiCall.Body==null || string.IsNullOrWhiteSpace(apiCall.MultipartJsonName) || apiCall.Operation.Method!="POST") {
				throw new ArgumentException(apiCall.Operation.OperationId+": a multipart call is a POST with a body, its JSON part's name and a file.",
					nameof(apiCall));
			}
			if(!mediaTypesAllowed.Any(x => string.Equals(x,apiFilePart.MediaType,StringComparison.OrdinalIgnoreCase))) {
				throw new ArgumentException(apiCall.Operation.OperationId+": the file is not "+string.Join(" or ",mediaTypesAllowed)+".",nameof(apiCall));
			}
			if(apiFilePart.Length<=0 || apiFilePart.Length>apiFilePart.MaxLength || string.IsNullOrWhiteSpace(apiFilePart.Name)) {
				throw new ArgumentException(apiCall.Operation.OperationId+": the file is empty, has no part name, or is larger than "+apiFilePart.MaxLength+" bytes.",
					nameof(apiCall));
			}
			return TakeCompleted(SendChecked<T>(false,apiCall));
		}

		private ValueTask<ApiResponse<T>> SendChecked<T>(bool isAsync,ApiCall apiCall) where T:class {
			CheckCall<T>(apiCall);
			return SendWithRetry(apiCall,(uri,idempotencyKey,timeout) => SendOnce(isAsync,apiCall,uri,idempotencyKey,timeout,
				(httpResponseMessage,arrayAnswer) => ReadAnswer<T>(apiCall,httpResponseMessage,arrayAnswer,idempotencyKey)));
		}

		///<summary>CRM-1 (docs/specs/crm.md, 11.4): sends a GET whose operation answers with no JSON body (a recording, a voicemail's audio) and returns
		///the answer's bytes and media type, which must be one of arrayMediaTypes (compared without parameters, ignoring case). At most MaxAnswerBytes,
		///refused as a whole otherwise. Failures, retries, the token and the log as for Send.</summary>
		public ApiMedia SendForMedia(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.Method!="GET" || apiOperation.TypeResponse!=null) {
				throw new ArgumentException(apiOperation.OperationId+" is not an operation that answers with media.",nameof(apiCall));
			}
			if(apiCall.Body!=null || apiCall.StatusesAsAnswer!=null) {
				throw new ArgumentException(apiOperation.OperationId+" takes no body and answers failures as failures.",nameof(apiCall));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			return TakeCompleted(SendWithRetry(apiCall,(uri,idempotencyKey,timeout) => SendOnce(false,apiCall,uri,idempotencyKey,timeout,
				(httpResponseMessage,arrayAnswer) => ReadMedia(apiCall,httpResponseMessage,arrayAnswer,mediaTypesAllowed),mediaTypesAllowed)));
		}

		///<summary>READS-IMAGES: sends a GET whose operation answers with a stored file, and writes the file to streamTarget as it comes, so that a video is never whole in memory. streamTarget is empty at
		///first and can seek; after a failure what is in it is of no use. apiCall.IfNoneMatch may be the version of an earlier answer. A file longer than lengthMax is refused as a whole. Whatever the media
		///type, it is only bytes: who reads them goes by the record. Failures, retries, the token and the log as for Send.</summary>
		public ApiFileAnswer SendForFile(ApiCall apiCall,Stream streamTarget,long lengthMax) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.Method!="GET" || apiOperation.TypeResponse!=null) {
				throw new ArgumentException(apiOperation.OperationId+" is not an operation that answers with a file.",nameof(apiCall));
			}
			if(apiCall.Body!=null || apiCall.StatusesAsAnswer!=null) {
				throw new ArgumentException(apiOperation.OperationId+" takes no body and answers failures as failures.",nameof(apiCall));
			}
			if(!streamTarget.CanSeek || !streamTarget.CanWrite || streamTarget.Length!=0) {
				throw new ArgumentException(apiOperation.OperationId+": the file is written to an empty stream that can seek.",nameof(streamTarget));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			FileTarget fileTarget=new FileTarget(streamTarget,lengthMax);
			return TakeCompleted(SendWithRetry(apiCall,(uri,idempotencyKey,timeout) => SendOnce(false,apiCall,uri,idempotencyKey,timeout,
				(httpResponseMessage,arrayAnswer) => ReadFile(apiCall,httpResponseMessage,arrayAnswer,fileTarget),new[] { "*/*" },fileTarget),isFile:true));
		}

		///<summary>Where the file of an answer goes, instead of into memory.</summary>
		private sealed class FileTarget {
			public Stream Stream { get; }
			public long LengthMax { get; }

			public FileTarget(Stream stream,long lengthMax) {
				Stream=stream;
				LengthMax=lengthMax;
			}
		}

		private ApiFileAnswer ReadFile(ApiCall apiCall,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,FileTarget fileTarget) {
			int status=(int)httpResponseMessage.StatusCode;
			if(status==304 && !string.IsNullOrEmpty(apiCall.IfNoneMatch)) {
				return new ApiFileAnswer(true,apiCall.IfNoneMatch!,0);
			}
			if(status==200) {
				return new ApiFileAnswer(false,httpResponseMessage.Headers.ETag?.ToString()??"",fileTarget.Stream.Length);
			}
			if(status>=200 && status<300) {//no Range is ever sent, so a part is not the file; and one without a file has none
				throw Fail(ApiException.MakeUnread(apiCall.Operation.OperationId,status,"The OpenPMS API's answer to "+apiCall.Operation.OperationId+" is not the whole file."));
			}
			ReadAnswer<ApiEmpty>(apiCall,httpResponseMessage,arrayAnswer,"");
			throw new InvalidOperationException(apiCall.Operation.OperationId+": a failure status was read as an answer.");
		}

		///<summary>CH-API (docs/specs/clearinghouse-openpms-api.md, 2): sends a call that speaks X12: X12Body (when set) as application/edi-x12, and
		///accepts an X12 answer, or JSON for a 2xx that has none (a 202). The X12 answer is UTF-8, at most MaxAnswerBytes, starts with ISA and has no
		///control characters but CR, LF and tab; anything else is refused as a whole. A failure status throws as for Send. Retries, the token and the
		///log as for Send; the X12 is never logged (patient data).</summary>
		public ApiX12Answer SendX12(ApiCall apiCall) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiCall.Body!=null || apiCall.FilePart!=null || apiCall.StatusesAsAnswer!=null || apiOperation.TypeRequest!=null) {
				throw new ArgumentException(apiOperation.OperationId+": an X12 call has no JSON body and answers failures as failures.",nameof(apiCall));
			}
			if((apiOperation.Method=="POST")!=(apiCall.X12Body!=null)) {
				throw new ArgumentException(apiOperation.OperationId+": X12 is sent with a POST, and only with a POST.",nameof(apiCall));
			}
			if(apiCall.X12Body!=null && (apiCall.X12Body.Length==0 || Encoding.UTF8.GetByteCount(apiCall.X12Body)>MaxAnswerBytes)) {
				throw new ArgumentException(apiOperation.OperationId+": the X12 is empty or larger than "+MaxAnswerBytes+" bytes.",nameof(apiCall));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			return TakeCompleted(SendWithRetry(apiCall,(uri,idempotencyKey,timeout) => SendOnce(false,apiCall,uri,idempotencyKey,timeout,
				(httpResponseMessage,arrayAnswer) => ReadX12(apiCall,httpResponseMessage,arrayAnswer,idempotencyKey),new[] { MediaX12 })));
		}

		///<summary>An X12 call's answer (SendX12).</summary>
		private ApiX12Answer ReadX12(ApiCall apiCall,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,string idempotencyKey) {
			string operationId=apiCall.Operation.OperationId;
			int status=(int)httpResponseMessage.StatusCode;
			if(status<200 || status>=300) {
				ReadAnswer<ApiEmpty>(apiCall,httpResponseMessage,arrayAnswer,"");
				throw new InvalidOperationException(operationId+": a failure status was read as an answer.");
			}
			string location=httpResponseMessage.Headers.Location?.ToString()??"";
			int? retryAfterSeconds=null;
			TimeSpan? timeSpanRetryAfter=httpResponseMessage.Headers.RetryAfter?.Delta;
			if(timeSpanRetryAfter!=null) {
				retryAfterSeconds=(int)Math.Min(3600,Math.Max(0,timeSpanRetryAfter.Value.TotalSeconds));
			}
			long? inquiryNum=null;
			if(httpResponseMessage.Headers.TryGetValues("Openpms-Inquiry",out IEnumerable<string>? enumerableInquiry)
				&& long.TryParse(enumerableInquiry.FirstOrDefault()?.Trim(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,
				out long inquiryNumParsed) && inquiryNumParsed>0)
			{
				inquiryNum=inquiryNumParsed;
			}
			bool isReplayed=httpResponseMessage.Headers.TryGetValues("Idempotent-Replayed",out IEnumerable<string>? enumerableReplayed)
				&& enumerableReplayed.Any(x => string.Equals(x.Trim(),"true",StringComparison.OrdinalIgnoreCase));
			string mediaType=httpResponseMessage.Content.Headers.ContentType?.MediaType??"";
			if(string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase)) {
				//A 2xx without X12 (the payer is slow): the headers say where to fetch it.
				return new ApiX12Answer(status,null,location,retryAfterSeconds,inquiryNum,isReplayed,idempotencyKey);
			}
			if(!string.Equals(mediaType,MediaX12,StringComparison.OrdinalIgnoreCase)) {
				throw Fail(new ApiException(operationId,status,"invalid_answer","","The OpenPMS API's answer to "+operationId+" is not X12."));
			}
			string x12;
			try {
				x12=new UTF8Encoding(false,true).GetString(arrayAnswer);
			}
			catch(DecoderFallbackException ex) {
				throw Fail(new ApiException(operationId,status,"invalid_answer","","The OpenPMS API's answer to "+operationId+" is not UTF-8 text.",null,ex));
			}
			if(!IsX12Interchange(x12)) {
				throw Fail(new ApiException(operationId,status,"invalid_answer","","The OpenPMS API's answer to "+operationId+" is not an X12 interchange."));
			}
			return new ApiX12Answer(status,x12,location,retryAfterSeconds,inquiryNum,isReplayed,idempotencyKey);
		}

		///<summary>CH-API: starts with ISA (after leading white space) and has no control character but CR, LF and tab.</summary>
		internal static bool IsX12Interchange(string text) {
			if(!text.TrimStart().StartsWith("ISA",StringComparison.Ordinal)) {
				return false;
			}
			return !text.Any(x => char.IsControl(x) && x!='\r' && x!='\n' && x!='\t');
		}

		private async ValueTask<TResult> SendWithRetry<TResult>(ApiCall apiCall,Func<Uri,string,TimeSpan,ValueTask<TResult>> funcSendOnce,bool isFile=false) {
			ApiOperation apiOperation=apiCall.Operation;
			Uri uri=BuildUri(apiCall);
			CheckScreenAndVersion(apiCall,isFile);
			string idempotencyKey="";
			if(apiOperation.TakesIdempotencyKey) {
				idempotencyKey=string.IsNullOrEmpty(apiCall.IdempotencyKey) ? Guid.NewGuid().ToString("N") : apiCall.IdempotencyKey!;
			}
			bool isRetrySafe=apiCall.IsRetryAllowed && !apiOperation.IsNeverRepeated && (apiOperation.Method=="GET" || apiOperation.IsReadsOnly || idempotencyKey!="");
			int countAttempts=isRetrySafe ? 2 : 1;
			TimeSpan timeout=apiCall.Timeout??DefaultTimeout;
			bool mayHaveReachedApi=false;//by any try: the first one's answer may be lost and the second one refused
			for(int attempt=1;;attempt++) {
				try {
					return await funcSendOnce(uri,idempotencyKey,timeout).ConfigureAwait(false);
				}
				catch(ApiConnectionFailedException ex) when(attempt<countAttempts && ex.IsRetryable) {
					mayHaveReachedApi|=!Eclaims.ClaimHandOver.IsNotReached(ex);
					_actionLog(apiOperation.OperationId+": the connection failed before an answer; trying once more.");
				}
				catch(ApiException ex) when(mayHaveReachedApi) {
					ex.IsEarlierTryLost=true;
					throw;
				}
				catch(ApiConnectionFailedException ex) {
					ApiUnavailableException apiUnavailableException=new ApiUnavailableException(apiOperation.OperationId,ex.Message,ex.InnerException) {
						MayHaveReachedApi=mayHaveReachedApi || !Eclaims.ClaimHandOver.IsNotReached(ex),IsTimeUp=ex.IsTimeUp };
					_actionLog(apiUnavailableException.ToLogLine()+(ex.Reason=="" ? "" : " "+ex.Reason));
					_apiFailFast?.NoteFailure();
					throw apiUnavailableException;
				}
			}
		}

		///<summary>For every way of sending: a file, X12 and the like take neither.</summary>
		private static void CheckScreenAndVersion(ApiCall apiCall,bool isFile=false) {
			ApiOperation apiOperation=apiCall.Operation;
			if(!string.IsNullOrEmpty(apiCall.IfNoneMatch) && (apiOperation.Method!="GET" || (apiOperation.TypeResponse==null && !isFile) || !ApiAnswerSays.IsETag(apiCall.IfNoneMatch))) {
				throw new ArgumentException(apiOperation.OperationId+": If-None-Match is the ETag of a GET's earlier answer.",nameof(apiCall));
			}
			if(apiCall.Screen!=null && !apiOperation.Screens.Contains(apiCall.Screen.Operation.OperationId)) {
				throw new ArgumentException(apiOperation.OperationId+" cannot answer with "+apiCall.Screen.Operation.OperationId+".",nameof(apiCall));
			}
		}

		///<summary>Tests only: sees each call just before it goes, whatever answers it, and may throw (ReleasedServer: what the server of an older release would refuse).</summary>
		public static Action<ApiCall>? ActionSendingForTests { get; set; }

		private void CheckCall<T>(ApiCall apiCall) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.RequiresIfMatch && string.IsNullOrEmpty(apiCall.IfMatch) && !apiCall.IsCreatingWithoutIfMatch) {
				throw new ArgumentException(apiOperation.OperationId+" requires If-Match: send the ETag of the object as it was read.",nameof(apiCall));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			if((apiCall.TokenSigner!=null && apiOperation.Signers<1) || (apiCall.TokenSigner2!=null && apiOperation.Signers<2)) {
				throw new ArgumentException(apiOperation.OperationId+" takes no signature of another user.",nameof(apiCall));
			}
			//A file goes with its record in an operation that takes nothing else: its request has no JSON type (SendMultipart).
			if(apiOperation.TypeRequest==null && apiCall.Body!=null && !(apiCall.FilePart!=null && apiCall.Body is JsonObject)) {
				throw new ArgumentException(apiOperation.OperationId+" takes no body.",nameof(apiCall));
			}
			if(apiOperation.TypeRequest!=null && !(apiCall.Body==null && apiOperation.IsBodyOptional) && (apiCall.Body==null || (apiCall.Body.GetType()!=apiOperation.TypeRequest && !(apiCall.Body is JsonObject)))) {
				throw new ArgumentException(apiOperation.OperationId+" takes a "+apiOperation.TypeRequest.Name+" or a JsonObject.",nameof(apiCall));
			}
			if(apiCall.NullFields!=null && apiCall.NullFields.Count>0) {
				IReadOnlyList<string> listNullable=apiOperation.TypeRequest==null ? Array.Empty<string>() : ApiNullableFields.Get(apiOperation.TypeRequest);
				System.Text.Json.Nodes.JsonObject jsonObjectBody=(System.Text.Json.Nodes.JsonObject)JsonSerializer.SerializeToNode(apiCall.Body!,
					apiCall.Body!.GetType(),ApiJson.Options)!;
				foreach(string name in apiCall.NullFields) {
					if(!listNullable.Contains(name)) {
						throw new ArgumentException(apiOperation.OperationId+": "+name+" cannot be cleared (its schema does not allow null).",nameof(apiCall));
					}
					if(jsonObjectBody.ContainsKey(name)) {
						throw new ArgumentException(apiOperation.OperationId+": "+name+" is both set and cleared.",nameof(apiCall));
					}
				}
			}
			Type typeExpected=apiOperation.TypeResponse??typeof(ApiEmpty);
			if(typeof(T)!=typeExpected && !(typeof(T)==typeof(JsonObject) && apiOperation.TypeResponse!=null)) {
				throw new ArgumentException(apiOperation.OperationId+" answers with a "+typeExpected.Name+", not a "+typeof(T).Name+".",nameof(apiCall));
			}
			ActionSendingForTests?.Invoke(apiCall);
		}

		///<summary>The body as JSON: the request type with the options, and each of NullFields written as null.</summary>
		internal static byte[] SerializeBody(ApiCall apiCall) {
			object body=apiCall.Body!;
			if(apiCall.NullFields==null || apiCall.NullFields.Count==0) {
				return JsonSerializer.SerializeToUtf8Bytes(body,body.GetType(),ApiJson.Options);
			}
			System.Text.Json.Nodes.JsonObject jsonObject=(System.Text.Json.Nodes.JsonObject)JsonSerializer.SerializeToNode(body,body.GetType(),ApiJson.Options)!;
			foreach(string name in apiCall.NullFields) {
				jsonObject[name]=null;
			}
			return JsonSerializer.SerializeToUtf8Bytes(jsonObject,ApiJson.Options);
		}

		private Uri BuildUri(ApiCall apiCall) {
			StringBuilder stringBuilder=new StringBuilder(apiCall.Operation.GetRelativePath(apiCall.PathValues,apiCall.PathTexts));
			if(apiCall.Query!=null && apiCall.Query.Count>0) {
				stringBuilder.Append('?');
				stringBuilder.Append(string.Join("&",apiCall.Query.Select(x => Uri.EscapeDataString(x.Key)+"="+Uri.EscapeDataString(x.Value).Replace("%2C",","))));
			}
			Uri uri=new Uri(Address.BaseUri,stringBuilder.ToString());
			if(!Address.IsOwnUri(uri)) {
				throw new InvalidOperationException(apiCall.Operation.OperationId+" would leave the configured server.");
			}
			return uri;
		}

		private async ValueTask<TResult> SendOnce<TResult>(bool isAsync,ApiCall apiCall,Uri uri,string idempotencyKey,TimeSpan timeout,
			Func<HttpResponseMessage,byte[],TResult> funcRead,IReadOnlyCollection<string>? mediaTypesAccepted=null,FileTarget? fileTarget=null)
		{
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.Method!="GET" && !apiOperation.IsReadsOnly) {
				DataConnectionBase.ProgramWrites.Note();//SPEED step 2, also when the answer does not come
			}
			using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(new HttpMethod(apiOperation.Method),uri);
			//HTTP/1.1 exactly: the synchronous HttpClient.Send supports no other version, and both ways share the open connections.
			httpRequestMessage.Version=System.Net.HttpVersion.Version11;
			httpRequestMessage.VersionPolicy=HttpVersionPolicy.RequestVersionExact;
			foreach(string mediaType in mediaTypesAccepted??Array.Empty<string>()) {
				httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
			}
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaJson));
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaProblem));
			//Only JSON is asked for compressed, and never an answer with a token or another secret: its length could tell something of it.
			bool isGzipAsked=mediaTypesAccepted==null && !apiOperation.IsAnswerSecret && !apiCall.IsAnswerSecret;
			if(isGzipAsked) {
				httpRequestMessage.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(EncodingGzip));
			}
			if(apiOperation.NeedsToken) {
				httpRequestMessage.Headers.Authorization=new AuthenticationHeaderValue("Bearer",apiCall.AccessToken);
			}
			if(!string.IsNullOrEmpty(apiCall.IfNoneMatch)) {
				httpRequestMessage.Headers.TryAddWithoutValidation("If-None-Match",apiCall.IfNoneMatch);
			}
			if(apiCall.Screen!=null && !apiCall.Screen.IsTooLong) {
				httpRequestMessage.Headers.TryAddWithoutValidation(ApiAnswerSays.HEADER_SCREEN,apiCall.Screen.Text);
			}
			if(apiCall.TokenSigner!=null) {
				httpRequestMessage.Headers.TryAddWithoutValidation(HeaderSigner,"Bearer "+apiCall.TokenSigner
					+string.Concat((apiCall.ArrayTokensSignerMore??new string[0]).Select(x => ", Bearer "+x)));
			}
			if(apiCall.TokenSigner2!=null) {
				httpRequestMessage.Headers.TryAddWithoutValidation(HeaderSigner2,"Bearer "+apiCall.TokenSigner2);
			}
			if(idempotencyKey!="") {
				httpRequestMessage.Headers.TryAddWithoutValidation("Idempotency-Key",idempotencyKey);
			}
			if(!string.IsNullOrEmpty(apiCall.IfMatch)) {
				httpRequestMessage.Headers.TryAddWithoutValidation("If-Match",apiCall.IfMatch);
			}
			if(apiCall.IsBackground || apiCall.IsReread) {
				httpRequestMessage.Headers.TryAddWithoutValidation(HeaderBackground,apiCall.IsBackground ? "true" : "reread");
			}
			if(!string.IsNullOrEmpty(apiCall.Prefer)) {
				if(!System.Text.RegularExpressions.Regex.IsMatch(apiCall.Prefer,@"^(respond-async|wait=[0-9]{1,3})$")) {
					throw new ArgumentException(apiOperation.OperationId+": Prefer is respond-async or wait=<seconds>.",nameof(apiCall));
				}
				httpRequestMessage.Headers.TryAddWithoutValidation("Prefer",apiCall.Prefer);
			}
			if(apiCall.Body!=null) {
				byte[] arrayBody=SerializeBody(apiCall);
				ByteArrayContent byteArrayContent=new ByteArrayContent(arrayBody);
				byteArrayContent.Headers.ContentType=new MediaTypeHeaderValue(MediaJson);
				if(apiCall.FilePart==null) {
					httpRequestMessage.Content=byteArrayContent;
				}
				else {
					//CRM-2: the JSON part and the file part (SendMultipart checked both); the request message disposes the content.
					MultipartFormDataContent multipartFormDataContent=new MultipartFormDataContent();
					multipartFormDataContent.Add(byteArrayContent,apiCall.MultipartJsonName);
					StreamContent streamContentFile=new StreamContent(apiCall.FilePart.Open());//disposed with the request message
					streamContentFile.Headers.ContentLength=apiCall.FilePart.Length;
					streamContentFile.Headers.ContentType=new MediaTypeHeaderValue(apiCall.FilePart.MediaType);
					string extension=apiCall.FilePart.MediaType.EndsWith("png",StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
					multipartFormDataContent.Add(streamContentFile,apiCall.FilePart.Name,apiCall.FilePart.Name.ToLowerInvariant()+extension);
					httpRequestMessage.Content=multipartFormDataContent;
				}
			}
			else if(apiCall.X12Body!=null) {
				//CH-API: the interchange as it is (the program's X12 is ASCII; UTF-8 for any other character).
				ByteArrayContent byteArrayContentX12=new ByteArrayContent(Encoding.UTF8.GetBytes(apiCall.X12Body));
				byteArrayContentX12.Headers.ContentType=new MediaTypeHeaderValue(MediaX12);
				httpRequestMessage.Content=byteArrayContentX12;
			}
			using CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(apiCall.CancellationToken);
			cancellationTokenSource.CancelAfter(timeout);
			using ApiRequestNoted apiRequestNoted=_apiRequestLog.Begin(apiOperation,_timeProvider);
			HttpResponseMessage httpResponseMessage;
			try {
				httpResponseMessage=isAsync
					? await _httpClient.SendAsync(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSource.Token).ConfigureAwait(false)
					: _httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSource.Token);
			}
			catch(Exception ex) when(apiCall.CancellationToken.IsCancellationRequested && (ex is OperationCanceledException || ex is HttpRequestException)) {
				apiRequestNoted.NoteEnding("cancelled");
				throw new OperationCanceledException(apiOperation.OperationId+": cancelled by the caller.",ex,apiCall.CancellationToken);
			}
			catch(HttpRequestException ex) {
				throw ConnectionFailed(apiOperation,ex);
			}
			catch(OperationCanceledException ex) when(cancellationTokenSource.IsCancellationRequested) {
				throw new ApiConnectionFailedException(ApiException.GetNotAvailableText(),"did not answer within "+(int)timeout.TotalSeconds+" seconds.",false,ex) { IsTimeUp=true };
			}
			catch(OperationCanceledException ex) {
				//Neither the caller's nor this call's: the connection's own limit, its TLS handshake included (ApiTls.ConnectTimeout), which .NET tells as a cancelled task. The server's computer is switched
				//off, or the network is gone. Nothing was sent (ClaimHandOver.IsNotReached), and it isn't tried again at once, as that would only wait as long again.
				throw new ApiConnectionFailedException(ApiException.GetNotAvailableText(),"no connection was made in time.",false,
					new HttpRequestException(HttpRequestError.ConnectionError,"No connection was made in time.",ex));
			}
			_apiFailFast?.NoteSuccess();//an answer, whatever its status
			apiRequestNoted.NoteStatus((int)httpResponseMessage.StatusCode);
			bool isAnswerSecret=apiCall.IsAnswerSecret || apiOperation.IsAnswerSecret;
			using(httpResponseMessage) {
				bool isGzip=IsGzip(apiOperation,httpResponseMessage,isGzipAsked);
				bool isOk=(int)httpResponseMessage.StatusCode==200;
				byte[] arrayAnswer;
				try {
					//A stalled answer ends with the call's time limit: disposing the answer unblocks the read.
					using CancellationTokenRegistration cancellationTokenRegistration=cancellationTokenSource.Token.Register(() => httpResponseMessage.Dispose());
					arrayAnswer=await ReadBounded(isAsync,httpResponseMessage,cancellationTokenSource.Token,isAnswerSecret,isGzip,isOk ? fileTarget : null).ConfigureAwait(false);
				}
				catch(Exception ex) when(apiCall.CancellationToken.IsCancellationRequested && (ex is IOException || ex is ObjectDisposedException
					|| ex is OperationCanceledException || ex is HttpRequestException || ex is InvalidDataException))
				{
					apiRequestNoted.NoteEnding("cancelled");
					throw new OperationCanceledException(apiOperation.OperationId+": cancelled by the caller.",ex,apiCall.CancellationToken);
				}
				catch(InvalidDataException ex) when(!cancellationTokenSource.IsCancellationRequested) {//not gzip, or damaged (of one that is cut short, .NET may hand out the part before the cut: its JSON has no end, and is refused below)
					throw Fail(ApiException.MakeUnread(apiOperation.OperationId,(int)httpResponseMessage.StatusCode,"The OpenPMS API's answer to "+apiOperation.OperationId
						+" could not be unpacked.",ex));
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is HttpRequestException || ex is InvalidDataException) {
					apiRequestNoted.NoteEnding("stopped while answering");
					throw new ApiConnectionFailedException(ApiException.GetNotAvailableText(),"stopped while answering.",false,ex);
				}
				try {
					return funcRead(httpResponseMessage,arrayAnswer);
				}
				finally {
					if(isAnswerSecret) {
						Array.Clear(arrayAnswer,0,arrayAnswer.Length);
					}
				}
			}
		}

		///<summary>A media answer (SendForMedia): a 2xx of an allowed media type and not empty; a failure as ReadAnswer reads it.</summary>
		private ApiMedia ReadMedia(ApiCall apiCall,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,IReadOnlyCollection<string> mediaTypesAllowed) {
			int status=(int)httpResponseMessage.StatusCode;
			if(status<200 || status>=300) {
				//A failure: problem details to an ApiException, as for every other call (no status is read as an answer here: SendForMedia refuses them).
				ReadAnswer<ApiEmpty>(apiCall,httpResponseMessage,arrayAnswer,"");
				throw new InvalidOperationException(apiCall.Operation.OperationId+": a failure status was read as an answer.");
			}
			if(status==206) {
				//No Range is ever sent (11.4): a partial answer is not the recording, and is refused as a whole.
				throw Fail(new ApiException(apiCall.Operation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "
					+apiCall.Operation.OperationId+" is only part of the recording."));
			}
			string mediaType=httpResponseMessage.Content.Headers.ContentType?.MediaType??"";
			if(!mediaTypesAllowed.Any(x => string.Equals(x,mediaType,StringComparison.OrdinalIgnoreCase)) || arrayAnswer.Length==0) {
				throw Fail(new ApiException(apiCall.Operation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "
					+apiCall.Operation.OperationId+" is not "+string.Join(" or ",mediaTypesAllowed)+"."));
			}
			return new ApiMedia(status,mediaType.ToLowerInvariant(),arrayAnswer);
		}
		///<summary>API-0b: the texts are ApiTls.DescribeConnectionFailure's (DataConnectionBase), which the connection settings tool's Test uses too. Of a server that is only not there now, staff read
		///what they read for every missing answer; what has to be set right (the name, a certificate) is said as it is.</summary>
		private ApiConnectionFailedException ConnectionFailed(ApiOperation apiOperation,HttpRequestException ex) {
			string message=ApiTls.DescribeConnectionFailure(ex,Address.ToString(),_apiServerCertificateValidator?.CertificateCheck,out string reason,
				out bool isRetryable);
			if(isRetryable) {
				return new ApiConnectionFailedException(ApiException.GetNotAvailableText(),"is not answering. "+ex.HttpRequestError,true,ex);
			}
			if(reason=="dns" && apiOperation.NeedsToken) {
				message=ApiException.GetNotAvailableText();//the name was found at the sign-in, so the network is gone; before that it may be mistyped, which the text says then
			}
			return new ApiConnectionFailedException(message,reason,isRetryable,ex);
		}

		///<summary>Whether the answer is compressed with gzip. Any other encoding, and one that was not asked for (above all of an answer with a secret), is refused as a whole.</summary>
		private bool IsGzip(ApiOperation apiOperation,HttpResponseMessage httpResponseMessage,bool isGzipAsked) {
			string[] arrayEncodings=httpResponseMessage.Content.Headers.ContentEncoding.Where(x => !string.Equals(x,"identity",StringComparison.OrdinalIgnoreCase)).ToArray();
			if(arrayEncodings.Length==0) {
				return false;
			}
			if(isGzipAsked && arrayEncodings.Length==1 && string.Equals(arrayEncodings[0],EncodingGzip,StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
			throw Fail(ApiException.MakeUnread(apiOperation.OperationId,(int)httpResponseMessage.StatusCode,"The OpenPMS API's answer to "+apiOperation.OperationId
				+" is compressed in a way that was not asked for."));
		}

		///<summary>The answer's body, at most MaxAnswerBytes, counted unpacked; refused as a whole when it is larger. isSecret: the read buffers are cleared after the
		///copy (the answer is a secret shown once). fileTarget: a file goes there, at most as long as that says, and nothing is returned.</summary>
		private static async ValueTask<byte[]> ReadBounded(bool isAsync,HttpResponseMessage httpResponseMessage,CancellationToken cancellationToken,bool isSecret,bool isGzip=false,FileTarget? fileTarget=null) {
			long? lengthDeclared=httpResponseMessage.Content.Headers.ContentLength;
			long lengthMax=fileTarget?.LengthMax??MaxAnswerBytes;
			if(lengthDeclared>lengthMax) {
				throw new IOException("The answer is larger than "+lengthMax+" bytes.");
			}
			fileTarget?.Stream.SetLength(0);//what an earlier try left
			using Stream streamReceived=isAsync ? await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false)
				: httpResponseMessage.Content.ReadAsStream(cancellationToken);
			using GZipStream? gZipStream=isGzip ? new GZipStream(streamReceived,CompressionMode.Decompress,leaveOpen:true) : null;
			Stream stream=gZipStream??streamReceived;
			using MemoryStream memoryStream=new MemoryStream();
			Stream streamTo=fileTarget?.Stream??memoryStream;
			byte[] arrayBuffer=new byte[81920];
			try {
				while(true) {
					int countRead=isAsync ? await stream.ReadAsync(arrayBuffer,cancellationToken).ConfigureAwait(false) : stream.Read(arrayBuffer,0,arrayBuffer.Length);
					if(countRead==0) {
						break;
					}
					if(streamTo.Length+countRead>lengthMax) {
						throw new IOException("The answer is larger than "+lengthMax+" bytes.");
					}
					try {
						streamTo.Write(arrayBuffer,0,countRead);
					}
					catch(IOException ex) {//this computer's disk, not the connection
						throw new InvalidOperationException("The file could not be written on this computer.",ex);
					}
				}
				return memoryStream.ToArray();
			}
			finally {
				if(isSecret) {
					Array.Clear(arrayBuffer,0,arrayBuffer.Length);
					byte[] arrayStream=memoryStream.GetBuffer();
					Array.Clear(arrayStream,0,arrayStream.Length);
				}
			}
		}

		///<summary>"123,124" of the header, at most a thousand; what is not a number is passed over.</summary>
		private static List<long> GetSignalNums(HttpResponseMessage httpResponseMessage) {
			if(!httpResponseMessage.Headers.TryGetValues("Openpms-Signal-Nums",out IEnumerable<string>? enumerableValues)) {
				return new List<long>();
			}
			return enumerableValues.SelectMany(x => x.Split(',',1000)).Select(x => long.TryParse(x.Trim(),System.Globalization.NumberStyles.None,
				System.Globalization.CultureInfo.InvariantCulture,out long signalNum) ? signalNum : 0).Where(x => x>0).ToList();
		}

		private ApiResponse<T> ReadAnswer<T>(ApiCall apiCall,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,string idempotencyKey)
			where T:class
		{
			ApiOperation apiOperation=apiCall.Operation;
			int status=(int)httpResponseMessage.StatusCode;
			DateTimeOffset dateTimeReceived=_timeProvider.GetUtcNow();
			DateTimeOffset? dateAnswer=httpResponseMessage.Headers.Date;
			bool isAnswer=(status>=200 && status<300) || (apiCall.StatusesAsAnswer!=null && apiCall.StatusesAsAnswer.Contains(status));
			string mediaType=httpResponseMessage.Content.Headers.ContentType?.MediaType??"";
			bool isUnchanged=status==304 && !string.IsNullOrEmpty(apiCall.IfNoneMatch);
			ApiAsOf? asOf=null;
			if(isAnswer || isUnchanged) {
				asOf=ApiAnswerSays.GetAsOf(httpResponseMessage.Headers,out bool isAsOfThere);
				if(asOf==null && apiOperation.IsAsOfAlways && (status==200 || isUnchanged)) {
					throw Fail(ApiException.MakeUnread(apiOperation.OperationId,status,"The OpenPMS API's answer to "+apiOperation.OperationId+" does not say how new it is."));
				}
				if(asOf==null && isAsOfThere) {
					_actionLog(apiOperation.OperationId+": "+ApiAnswerSays.HEADER_AS_OF+" could not be read; the answer's age is not known.");
				}
			}
			if(isUnchanged) {//the version is the one that was asked about
				_apiServerClock?.NoteAnswer(dateAnswer,null,isReplayed:false);
				return new ApiResponse<T>(status,null,apiCall.IfNoneMatch!,false,idempotencyKey,dateAnswer,dateTimeReceived) { AsOf=asOf,
					ServerTiming=ApiAnswerSays.GetServerTiming(httpResponseMessage.Headers) };
			}
			if(isAnswer) {
				string eTag=httpResponseMessage.Headers.ETag?.ToString()??"";
				bool isReplayed=httpResponseMessage.Headers.TryGetValues("Idempotent-Replayed",out IEnumerable<string>? enumerableReplayed)
					&& enumerableReplayed.Any(x => string.Equals(x.Trim(),"true",StringComparison.OrdinalIgnoreCase));
				List<long> listSignalNums=GetSignalNums(httpResponseMessage);
				if(typeof(T)==typeof(ApiEmpty)) {
					return Complete(null);
				}
				if(!string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase) || arrayAnswer.Length==0) {
					throw Fail(ApiException.MakeUnread(apiOperation.OperationId,status,"The OpenPMS API's answer to "+apiOperation.OperationId+" is not JSON."));
				}
				T? value;
				try {
					value=JsonSerializer.Deserialize<T>(arrayAnswer,ApiJson.Options);
				}
				catch(JsonException ex) {
					throw Fail(ApiException.MakeUnread(apiOperation.OperationId,status,"The OpenPMS API's answer to "+apiOperation.OperationId+" could not be read.",ex));
				}
				if(value==null) {
					throw Fail(ApiException.MakeUnread(apiOperation.OperationId,status,"The OpenPMS API's answer to "+apiOperation.OperationId+" is empty."));
				}
				return Complete(value);
				ApiResponse<T> Complete(T? valueAnswer) {
					_apiServerClock?.NoteAnswer(dateAnswer,valueAnswer,isReplayed);
					ApiNamedScreenAnswer? apiNamedScreenAnswer=null;
					if(apiCall.Screen!=null) {
						bool isJson=string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase);//a 204 has none
						apiNamedScreenAnswer=ReadScreen(apiOperation,apiCall.Screen,isJson ? arrayAnswer : Array.Empty<byte>());
						(valueAnswer as JsonObject)?.Remove(ApiAnswerSays.MEMBER_SCREEN);//the rest is the save's own answer
					}
					return new ApiResponse<T>(status,valueAnswer,eTag,isReplayed,idempotencyKey,dateAnswer,dateTimeReceived) { ListSignalNums=listSignalNums,AsOf=asOf,
						ServerTiming=ApiAnswerSays.GetServerTiming(httpResponseMessage.Headers),Screen=apiNamedScreenAnswer };
				}
			}
			Problem? problem=null;
			if(arrayAnswer.Length>0 && (string.Equals(mediaType,MediaProblem,StringComparison.OrdinalIgnoreCase)
				|| string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase)))
			{
				problem=ReadRefusal<Problem>(arrayAnswer);
			}
			string code=Clean(problem?.Code,80,isCode:true);
			string requestId=Clean(problem?.Instance,100,isCode:false);
			string title=CleanText(problem?.Title,300);
			int? retryAfterSeconds=null;
			TimeSpan? timeSpanRetryAfter=httpResponseMessage.Headers.RetryAfter?.Delta;
			if(timeSpanRetryAfter!=null) {
				retryAfterSeconds=(int)Math.Min(int.MaxValue,Math.Max(0,timeSpanRetryAfter.Value.TotalSeconds));
			}
			switch(status) {
				case 412:
					string detailChanged=CleanLines(problem?.Detail,1000);
					ApiPreconditionFailedException apiPreconditionFailedException=IsChangedDetailForUser(detailChanged)
						? ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,code,requestId,detailChanged)
						: new ApiPreconditionFailedException(apiOperation.OperationId,code,requestId);
					apiPreconditionFailedException.ProcNums=GetNums(problem?.ProcNums);
					apiPreconditionFailedException.References=GetShownReferences(problem,apiPreconditionFailedException.Message,"");
					throw Fail(apiPreconditionFailedException);
				case 403:
					(List<string> listPermissions,bool isDateLimit)=GetPermissionsRefused(arrayAnswer);
					isDateLimit|=code==CodeDateLimit;
					throw Fail(new ApiForbiddenException(apiOperation.OperationId,code,requestId,
						GetForbiddenMessage(apiOperation,code,title,CleanLines(problem?.Detail,1000),listPermissions,isDateLimit)) {
						IsPermissionNamed=listPermissions.Count>0,UserDetail=AddPermissions(GetUserDetail(apiOperation,status,code,problem),listPermissions,isDateLimit),Entry=GetEntry(problem),FieldErrors=GetFieldErrors(problem) });//MA-ROUTE-PREFS: which settings, and the permission of each
			}
			if(status==409 && code=="save_in_doubt") {//no refusal: the message, which every window shows, says so and where to look
				throw Fail(new ApiException(apiOperation.OperationId,status,code,requestId,ApiException.GetInDoubtText(apiOperation.OperationId),retryAfterSeconds));
			}
			string message=status==503 && code==CodeStoreUnavailable ? MessageStoreUnavailable : title!="" ? title : ApiException.GetStatusText(apiOperation.OperationId,status,requestId);
			if(status==409 && code==ApiException.CodeRecordBusy && !HasOwnBusyText(apiOperation)) {
				message=ApiException.GetBusyText();
			}
			if(Ledger.MoneySaves.IsAnotherUnfinished(status,code)) {
				message=Ledger.MoneySaves.GetTextOfAnother(code);
			}
			if(status==409 && code==ApiInUseException.CODE_IN_USE) {
				string detailInUse=GetUserDetail(apiOperation,status,code,problem);//MA-ROUTE-INS: "Not allowed to delete a carrier that has plans..." and what else it lists
				throw Fail(new ApiInUseException(apiOperation.OperationId,requestId,message,GetInUseReferences(problem),problem?.Count) {
					UserDetail=detailInUse,References=GetShownReferences(problem,message,detailInUse),UsedByKinds=GetUsedByKinds(problem) });
			}
			ApiException apiException=new ApiException(apiOperation.OperationId,status,code,requestId,message,retryAfterSeconds);
			apiException.FieldErrors=GetFieldErrors(problem);
			apiException.Question=GetQuestion(problem);
			apiException.MayBeWithPayer=GetMayBeWithPayer(problem);
			apiException.Entry=GetEntry(problem);
			if(status==409 && code==SetupLists.SetupListCalls.CodeConfirmRequired) {
				apiException.ConfirmReason=GetConfirmReason(problem);
				apiException.Clients=GetTexts(problem?.Clients,20,200);
				apiException.CompanyName=CleanText(problem?.CompanyName,200);
				apiException.CountUsers=Math.Max(0,problem?.Count??0);
				apiException.AccountsSentBefore=(problem?.Accounts??new List<ProblemAccountsItem>()).Where(x => x!=null && x.PatNum>0).Take(5000).ToList();//as many as one request takes
			}
			if(status==409 && code==SecretsAgain.CODE_NEEDED) {
				apiException.SecretsNeeded=SecretsAgain.GetNeeded(problem);
			}
			if(status==409 && code==PatientsArea.PatientEditRouted.CodeFutureAppointments) {
				apiException.FutureAppointments=(problem?.Appointments??new List<ProblemAppointmentsItem>()).Where(x => x!=null && x.AptNum>0).Take(1000).ToList();
			}
			if(status==409 && code==PatientsArea.PatientEditRouted.CodeChartNumberTaken) {
				apiException.TakenBy=RecordNameText.GetApiName(problem?.References?.FirstOrDefault(x => (string?)x?.Kind=="Patient" && x!.Withheld!=true)?.Name)??"";
			}
			if(ImagesArea.ImagesCalls.IsOnASheet(apiException)) {
				apiException.NameOnASheet=RecordNameText.GetApiName(problem?.References?.FirstOrDefault(x => ((string?)x?.Kind=="Document" || (string?)x?.Kind=="Mount") && x!.Withheld!=true)?.Name)??"";
			}
			if(status==409 && code==ImagesArea.CaptureSaves.CodeMerged) {
				ProblemReferencesItem? itemKept=problem?.References?.FirstOrDefault(x => (string?)x?.Kind=="Patient" && x!.Num>0);
				apiException.PatNumKept=itemKept?.Num??0;
				apiException.NameOfKept=itemKept==null || itemKept.Withheld==true ? null : RecordNameText.GetApiName(itemKept.Name);
			}
			apiException.UserDetail=GetUserDetail(apiOperation,status,code,problem);
			if(status==409 && code==ApiException.CodeAppointmentConflicts) {
				apiException.AptNums=GetNums(problem?.AptNums);
				apiException.CountAppointments=Math.Max(problem?.Count??0,apiException.AptNums.Count);
			}
			if(status==409 && apiOperation==ApiOperations.SaveDeposit) {
				apiException.PayNums=GetNums(problem?.Payments?.PayNums);
				apiException.ClaimPaymentNums=GetNums(problem?.Payments?.ClaimPaymentNums);
			}
			if(code==ImagesArea.ImagesCalls.CodeFileTooLarge) {
				apiException.MaxFileMegabytes=GetMaxFileMegabytes(problem);
			}
			if(apiOperation==ApiOperations.CreatePatientClone) {
				apiException.PatNumClone=GetNum(problem?.PatNumClone);
			}
			apiException.References=GetShownReferences(problem,message,apiException.UserDetail);
			apiException.CardTransactionNum=problem?.References?.FirstOrDefault(x => (string?)x.Kind=="CardTransaction" && x.Num>0)?.Num??0;
			apiException.RunNum=problem?.References?.FirstOrDefault(x => (string?)x.Kind=="WorkflowRun" && x.Num>0)?.Num??0;
			if((status==422 && code==Eclaims.LegacyFinish.CodeIdempotencyMismatch) || (status==409 && code==ApiClaims.CodeSendSettled)) {
				apiException.LegacySendNum=GetNum(problem?.LegacySendNum);
			}
			if(status==409 && code==Ledger.LedgerCalls.CodeEnteredSince) {
				apiException.EnteredSince=Ledger.EnteredSince.Parse(problem?.Resource,GetNum(problem?.LedgerSaveNum));
			}
			if(status==401 && apiOperation.OperationId==ApiOperations.RefreshAuthSession.OperationId && problem!=null) {
				apiException.EndedReason=GetEndedReason(arrayAnswer);
			}
			throw Fail(apiException);
		}

		///<summary>The screen in a save's answer. The save is done, so nothing that is wrong with the screen fails it: the log says it, and the program asks for the screen.</summary>
		private ApiNamedScreenAnswer ReadScreen(ApiOperation apiOperation,ApiNamedScreen apiNamedScreen,byte[] arrayAnswer) {
			if(apiNamedScreen.IsTooLong || arrayAnswer.Length==0) {
				return ApiNamedScreenAnswer.MakeNotAnswered(apiNamedScreen);
			}
			ApiNamedScreenAnswer apiNamedScreenAnswer=ApiNamedScreenAnswer.Read(arrayAnswer,apiNamedScreen,out string problem);
			if(problem!="") {
				_actionLog(apiOperation.OperationId+": the screen "+apiNamedScreen.Operation.OperationId+" in its answer cannot be used: "+problem+".");
			}
			return apiNamedScreenAnswer;
		}

		///<summary>Whether a 412's detail is written for staff: the program's own sentence (ApiPreconditionFailedException.GetUserMessage) for what changed, and then why the save was refused. The detail
		///of any other 412 is for the program ("Read it again, re-apply the change and retry."), and the program's sentence is shown.</summary>
		private static bool IsChangedDetailForUser(string detail) {
			return detail.Contains("changed on another computer",StringComparison.Ordinal);
		}

		///<summary>NAMES: the records the problem's shown texts name, checked against those texts.</summary>
		private static IReadOnlyList<RecordReference> GetShownReferences(Problem? problem,string message,string userDetail) {
			return RecordNameText.FromApi(problem?.References?.Select(x => ((string?)x.Kind,x.Num,(string?)x.Text,x.Name,x.Withheld)),message+"\n"+userDetail);
		}

		///<summary>CLAIMS-MOVE-4: the problem codes whose detail is the program's words for staff (the specification: claim_not_made, "the program's
		///words in the problem's detail"). Every other detail never reaches the log, and the user only with a 403 that no permission would have changed (GetForbiddenMessage). PAYER-FREQ: payer_history_off and nothing_to_read
		///(readWorkflowFrequencyCheck; docs/specs/payer-history-frequencies.md 1.3: Edit Appointment shows the problem's detail). file_in_use: a file that is open
		///somewhere; its title only says that it was not deleted. publish_running (publishReleasePart): whose publish of a release is in the way. not_set_up (a 503 of deleteOldSecurityLogs): whoever runs the server has to prepare it once. Shown at any status.</summary>
		internal static readonly HashSet<string> CodesWithUserDetail=new HashSet<string>(StringComparer.Ordinal) { "claim_not_made",
			"payer_history_off","nothing_to_read","file_in_use","not_set_up","eligibility_refused","publish_running",Workflow.JobPreviews.CodeUnavailable };

		///<summary>The sends whose refusals say why, or what to do, in their detail (IsSendDetailForUser).</summary>
		private static readonly HashSet<string> _hashSetClaimSends=new HashSet<string>(StringComparer.Ordinal) { ApiOperations.SendClaims.OperationId,ApiOperations.ResendClaim.OperationId,
			ApiOperations.RetryClaim.OperationId };

		///<summary>Operations whose record_busy means more than the common one, so the API says it: a claim batch, of which an earlier try may have been taken, with the other calls of the program's own sends; a claim from
		///which a procedure was taken away meanwhile; fees that a fee tool is changing.</summary>
		private static bool HasOwnBusyText(ApiOperation apiOperation) {
			return apiOperation==ApiOperations.SubmitClearinghouseBatch || apiOperation==ApiOperations.SplitClaim || apiOperation==ApiOperations.SplitEraClaim
				|| apiOperation==ApiOperations.SaveFees || ApiClaims.OperationIdsLegacySending.Contains(apiOperation.OperationId);
		}

		///<summary>What a refused send says only in its detail: what the claim's earlier send is at (already_sent, specification 4e7c43a), which claims were received or held meanwhile, for which procedures the provider has to complete the
		///attachments, how a claim that waits for its seat goes, and the program's own refusals ("This carrier is marked to not receive e-claims."), whose title is "The claim cannot be sent" for all
		///of them. Not when the problem lists each claim's missing data: those lines are shown (ClaimsSendRouted.GetRefusalText).</summary>
		private static bool IsSendDetailForUser(string operationId,string code,Problem? problem) {
			if(operationId==ApiOperations.SendClearinghouseDelivery.OperationId || operationId==ApiOperations.RetryClearinghouseDelivery.OperationId) {//Claims to Send
				return code==ApiClaims.CodeAttachmentsIncomplete;
			}
			return _hashSetClaimSends.Contains(operationId) && (code==ApiClaims.CodeAlreadySent || code==ApiClaims.CodeClaimReceived || code==ApiClaims.CodeClaimNotWaiting || code==ApiClaims.CodeClaimSeatHeld || code==ApiClaims.CodeAttachmentsIncomplete
				|| (code==ApiClaims.CodeClaimsInvalid && !(problem?.Errors?.Count>0)));
		}

		///<summary>The problem's detail when it is the program's words for staff: a code of CodesWithUserDetail, or any refusal of the procedures area (MA-ROUTE-PROC), of
		///claims but for their sends, or of insurance setup (MA-ROUTE-INS), whose titles only say that it was refused. "" otherwise. A failure of the server (5xx) and an answer
		///without a problem's code are no refusals: of those only a code of CodesWithUserDetail shows its detail, no area as a whole does.</summary>
		private static string GetUserDetail(ApiOperation apiOperation,int status,string code,Problem? problem) {
			if(CodesWithUserDetail.Contains(code)) {
				return CleanLines(problem?.Detail,1000);
			}
			if(status==409 && code==ApiException.CodeRecordBusy && !HasOwnBusyText(apiOperation)) {
				return "";//the same words for every save (ApiException.GetBusyText)
			}
			if(Ledger.MoneySaves.IsAnotherUnfinished(status,code)) {
				return "";//the same words in every window (MoneySaves.GetTextOfAnother)
			}
			if(Clinical.ErxServer.IsDetailForUser(apiOperation.OperationId,code)) {//DoseSpot's own words too, whose status is a server's
				return CleanLines(problem?.Detail,1000);
			}
			if(status>=500 || code=="") {
				return "";
			}
			return IsSendDetailForUser(apiOperation.OperationId,code,problem) || Procs.ProceduresArea.IsDetailForUser(apiOperation.OperationId)
				|| AppointmentsArea.AppointmentOperations.IsDetailForUser(apiOperation.OperationId)
				|| InsuranceSetup.InsuranceOperations.IsDetailForUser(apiOperation.OperationId)
				|| TreatPlansArea.TreatPlanOperations.IsDetailForUser(apiOperation.OperationId)
				|| ApiClaims.IsDetailForUser(apiOperation.OperationId)
				|| ApiClaims.IsLegacyDetailForUser(apiOperation.OperationId,code)
				|| Ledger.LedgerOperations.IsDetailForUser(apiOperation.OperationId)
				|| (code==SetupLists.SetupListCalls.CodeConfirmRequired && apiOperation==ApiOperations.SaveProgramLink)//the fingerprint that the question is about
				|| (code==ApiInUseException.CODE_IN_USE && apiOperation==ApiOperations.DeletePatFieldDef)//which items of its pick list patients have
				|| ProgramLinks.PostcardCalls.IsDetailForUser(apiOperation.OperationId,code)
				|| Hl7.Hl7Calls.IsDetailForUser(apiOperation.OperationId)
				|| SecurityArea.SecurityOperations.IsDetailForUser(apiOperation.OperationId) ? CleanLines(problem?.Detail,1000) : "";
		}

		///<summary>The number in "At most 47 MiB are taken", which the server says of a file that is too large; 0 when it says something else.</summary>
		private static int GetMaxFileMegabytes(Problem? problem) {
			System.Text.RegularExpressions.Match match=System.Text.RegularExpressions.Regex.Match(problem?.Detail??"","^At most ([0-9]{1,9}) MiB ");
			return match.Success ? int.Parse(match.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture) : 0;
		}

		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 3): the problem's question (409 question: a prompt of the program the API asks
		///back), bounded: its code as a code, its text and at most ApiQuestion.ChoicesMax choices; null when it has none, or no code or choice.</summary>
		internal static ApiQuestion? GetQuestion(Problem? problem) {
			ProblemQuestion? problemQuestion=problem?.Question;
			if(problemQuestion==null) {
				return null;
			}
			string code=CleanQuestionCode(problemQuestion.Code);
			List<(string label,string value)> listChoices=new List<(string,string)>();
			foreach(ProblemQuestionChoicesItem problemQuestionChoicesItem in (problemQuestion.Choices??new List<ProblemQuestionChoicesItem>()).Take(ApiQuestion.ChoicesMax)) {
				//G15: the specification's choice values have capitals (WaitingToSend, Yes, No): letters, digits and _ - . : only, bounded.
				string value=Clean(problemQuestionChoicesItem?.Value,80,isCode:false);
				if(value=="") {
					continue;
				}
				string label=CleanText(problemQuestionChoicesItem!.Label,100);
				listChoices.Add((label=="" ? value : label,value));
			}
			if(code=="" || listChoices.Count==0) {
				return null;
			}
			//G15: the claims it names, positive, each once, bounded.
			List<long> listClaimNums=(problemQuestion.ClaimNums??new List<long>()).Where(x => x>0).Distinct().Take(ApiQuestion.ClaimNumsMax).ToList();
			string text=CleanLines(problemQuestion.Text,code==ApiQuestion.CodeRxAllergy ? 100000 : 1000);//RX-ALLERGIES: no allergy is left out
			return new ApiQuestion(code,text,listChoices,listClaimNums) {
				CodeNum=GetNum(problem!.CodeNum),Entry=GetEntry(problem),
				ProcNoteNum=GetNum(problem!.ProcNoteNum),References=GetShownReferences(problem,text,""),HasPayment=problemQuestion.Payment!=null,
			};
		}

		///<summary>The most deliveries of a refused batch that are kept.</summary>
		internal const int MAY_BE_WITH_PAYER_MAX=1000;

		///<summary>MAY-BE-WITH-PAYER: the deliveries a refused batch's claims have, each once.</summary>
		private static IReadOnlyList<ProblemMayBeWithPayerItem> GetMayBeWithPayer(Problem? problem) {
			return (problem?.MayBeWithPayer??new List<ProblemMayBeWithPayerItem>()).Where(x => x!=null && x.DeliveryNum>0).GroupBy(x => x.DeliveryNum).Select(x => x.First())
				.Take(MAY_BE_WITH_PAYER_MAX).Select(x => new ProblemMayBeWithPayerItem { DeliveryNum=x.DeliveryNum,ClaimNum=x.ClaimNum,ClaimIdentifier=CleanText(x.ClaimIdentifier,40),
					LookedForUntil=x.LookedForUntil }).ToList();
		}

		///<summary>A refusal's answer. A member that is not what the specification says (an untrusted server, a later one) is left out and the rest stays: the code decides what the program does. Null when it is no JSON object:
		///the status alone says what happened.</summary>
		internal static T? ReadRefusal<T>(byte[] arrayAnswer) where T : class {
			JsonObject? jsonObject=null;
			for(int i=0;i<=REFUSAL_MEMBERS_LEFT_OUT_MAX;i++) {
				try {
					return jsonObject==null ? JsonSerializer.Deserialize<T>(arrayAnswer,ApiJson.Options) : jsonObject.Deserialize<T>(ApiJson.Options);
				}
				catch(JsonException ex) {
					System.Text.RegularExpressions.Match match=_regexMember.Match(ex.Path??"");
					if(!match.Success) {
						return null;
					}
					try {
						jsonObject??=JsonNode.Parse(arrayAnswer) as JsonObject;
						System.Text.RegularExpressions.Match matchQuestion=_regexQuestionDetail.Match(ex.Path??"");
						if(matchQuestion.Success && jsonObject?["question"] is JsonObject jsonObjectQuestion && jsonObjectQuestion.Remove(matchQuestion.Groups[1].Value)) {
							continue;//its words and choices are enough to ask it: without the question staff would see an error in its place
						}
						if(jsonObject==null || !jsonObject.Remove(match.Groups[1].Value)) {
							return null;
						}
					}
					catch(Exception exParse) when(exParse is JsonException || exParse is ArgumentException) {//no JSON, or a member that is there twice
						return null;
					}
				}
			}
			return null;
		}

		private const int REFUSAL_MEMBERS_LEFT_OUT_MAX=20;
		///<summary>The object's own member that a JsonException's path begins with ("$.Entry", "$.Kinds[0].Count").</summary>
		private static readonly System.Text.RegularExpressions.Regex _regexMember=new System.Text.RegularExpressions.Regex(@"\A\$\.([A-Za-z_]+)",System.Text.RegularExpressions.RegexOptions.CultureInvariant);

		///<summary>What a question tells beside its code, text and choices.</summary>
		private static readonly System.Text.RegularExpressions.Regex _regexQuestionDetail=new System.Text.RegularExpressions.Regex(@"\A\$\.question\.(?!code\b|text\b|choices\b)([A-Za-z_]+)",
			System.Text.RegularExpressions.RegexOptions.CultureInvariant);

		///<summary>The place of the entry that a problem names, from 0; -1 for none.</summary>
		private static int GetEntry(Problem? problem) {
			return problem?.Entry>=0 ? problem.Entry.Value : -1;
		}

		///<summary>A record's number; 0 for none.</summary>
		private static long GetNum(long? num) {
			return Math.Max(num??0,0);
		}

		///<summary>The numbers of several records: positive, each once, bounded.</summary>
		private static IReadOnlyList<long> GetNums(List<long>? listNums) {
			return (listNums??new List<long>()).Take(1000).Where(x => x>0).Distinct().ToList();
		}

		///<summary>MA-ROUTE-SECURITY: texts for a question, cleaned, at most countMax of at most lengthMax.</summary>
		private static IReadOnlyList<string> GetTexts(List<string>? listTexts,int countMax,int lengthMax) {
			return (listTexts??new List<string>()).Take(countMax).Select(x => CleanText(x,lengthMax)).Where(x => x!="").ToList();
		}

		///<summary>A question's code, kept only when short and of a code's characters (letters, 0 to 9, _) and dots: G26's medical EOB questions are
		///per claim (medical_eob.{ClaimNum}, medical_eob_files.{ClaimNum}); those of schedules have capitals (ScheduleReplace). "" otherwise.</summary>
		internal static string CleanQuestionCode(string? code) {
			if(string.IsNullOrEmpty(code) || code.Length>80 || code[0]=='.' || code[code.Length-1]=='.') {
				return "";
			}
			if(code.Any(x => x>127)) {//none that only becomes a letter below
				return "";
			}
			return Clean(code.Replace('.','_').ToLowerInvariant(),80,isCode:true)=="" ? "" : code;
		}

		///<summary>MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, 5.2): the Reason of a 409 confirm_required, kept only when it is a code. "" otherwise: the refusal is then shown as any other.</summary>
		internal static string GetConfirmReason(Problem? problem) {
			return Clean(problem?.Reason,80,isCode:true);
		}

		///<summary>API-SESSION-END (3.14): the EndedReason of a refused refresh (AuthRefreshRefused), kept only when short and of safe characters
		///(letters, digits, _ - . :, as a request ID: it goes to the log); "" when it has none or the answer cannot be read as one.</summary>
		internal static string GetEndedReason(byte[] arrayAnswer) {
			return Clean(ReadRefusal<AuthRefreshRefused>(arrayAnswer)?.EndedReason,40,isCode:false);
		}

		///<summary>API-ROWS (docs/specs/api-rows.md, section 3): what a 409 in_use says refers to the row, as untrusted input: a kind of letters only, a
		///positive number, the name as RecordNameText.GetApiName takes it; at most RecordNameText.ApiReferencesMax. A kind this build does not know
		///is kept by its name: any table's row can refer to a list's.</summary>
		internal static IReadOnlyList<ApiInUseReference> GetInUseReferences(Problem? problem) {
			List<ApiInUseReference> listReferences=new List<ApiInUseReference>();
			foreach(ProblemReferencesItem? problemReferencesItem in (problem?.References??new List<ProblemReferencesItem>()).Take(RecordNameText.ApiReferencesMax)) {
				string kind=problemReferencesItem?.Kind??"";
				if(!IsKind(kind) || problemReferencesItem!.Num<=0) {
					continue;
				}
				string? name=problemReferencesItem.Withheld==true ? null : RecordNameText.GetApiName(problemReferencesItem.Name);
				listReferences.Add(new ApiInUseReference(kind,problemReferencesItem.Num,name));
			}
			return listReferences;
		}

		private static bool IsKind(string kind) {
			return kind!="" && kind.Length<=60 && kind.All(x => (x>='A' && x<='Z') || (x>='a' && x<='z'));
		}

		///<summary>Problem.UsedBy, bounded: the kinds of record that use the row, with how many.</summary>
		internal static IReadOnlyList<(string kind,int count)> GetUsedByKinds(Problem? problem) {
			if(problem?.UsedBy==null && problem?.Kinds!=null) {//deletePatient: the words that the program has for each, in its order
				return problem.Kinds.Take(RecordNameText.ApiReferencesMax).Where(x => x!=null && x.Count>0).Select(x => (CleanText(x.Kind,60),x.Count)).Where(x => x.Item1!="").ToList();
			}
			return (problem?.UsedBy??new List<ProblemUsedByItem>()).Take(RecordNameText.ApiReferencesMax).Where(x => x!=null && IsKind(x.Kind??"") && x.Count>0)
				.Select(x => (x.Kind,x.Count)).ToList();
		}

		///<summary>The problem's field errors, bounded (API-2, 3.7.1): at most ApiFieldError.MaxCount, a field name of at most 200 characters of
		///A-Za-z0-9_.[] (others dropped), its message cleaned and cut to 300 characters, its code kept when of at most 40 characters of a-z0-9_
		///(else "").</summary>
		internal static IReadOnlyList<ApiFieldError> GetFieldErrors(Problem? problem) {
			List<ApiFieldError> listFieldErrors=new List<ApiFieldError>();
			foreach(FieldError fieldError in problem?.Errors??new List<FieldError>()) {
				if(listFieldErrors.Count>=ApiFieldError.MaxCount) {
					break;
				}
				string field=fieldError?.Field??"";
				if(field=="" || field.Length>200 || !field.All(x => (x>='A' && x<='Z') || (x>='a' && x<='z') || (x>='0' && x<='9') || x=='_' || x=='.' || x=='[' || x==']')) {
					continue;
				}
				string code=Clean(fieldError!.Code,40,isCode:true);
				string message=CleanText(fieldError.Message,300);
				//TEXT-LENGTHS: the one place that says it for every window; the API's message has the limit, not the field's name.
				listFieldErrors.Add(new ApiFieldError(field,code==TextFit.CODE_TOO_LONG ? TextFit.GetTooLongText(field,message) : message,code));
			}
			return listFieldErrors;
		}

		///<summary>The user lacks a permission.</summary>
		private const string CodeNotGranted="not_granted";
		///<summary>The user has the permission, but not for records as old as this one.</summary>
		private const string CodeDateLimit="date_limit";
		private const int PERMISSIONS_MAX=20;

		///<summary>The message of a 403 (3.3): the certificate not registered (client_not_trusted_for_users, client_unregistered), a service account (service_account, 3.12), or a badge without a password (badge_needs_password). When the refusal names
		///the permissions that would have been enough (listPermissions): "Not authorized for" those, after the title where its code says more than that (a fee, where a program link's secret goes).
		///Else, for not_granted from an API that doesn't name them, the operation's x-permission. Any other: no permission would have been enough (clinic_restricted, not_yours), so the problem's
		///title and detail.</summary>
		internal static string GetForbiddenMessage(ApiOperation apiOperation,string code,string title,string detail="",IReadOnlyList<string>? listPermissions=null,bool isDateLimit=false) {
			if(ApiTls.IsCertificateNotRegistered(code)) {
				return "The OpenPMS API has not registered this computer's certificate as a workstation that signs its users in. Register its SHA-256 "
					+"fingerprint (the connection settings tool, OpenPMS API) with the API.";
			}
			if(code==CodeServiceAccount) {
				return MessageServiceAccount;
			}
			if(code==CodeBadgeNeedsPassword) {
				return UserLogOn.GetTextBadgeNeedsPassword();
			}
			bool isGeneral=code==CodeNotGranted || code=="forbidden" || code=="";//the last two say no more than the status
			if(listPermissions!=null && listPermissions.Count>0) {
				string notAuthorized=GetNotAuthorized(listPermissions,isDateLimit);
				return isGeneral || code==CodeDateLimit || title=="" || NamesPermission(title,listPermissions) ? notAuthorized : EndSentence(title)+"\r\n"+notAuthorized;
			}
			if(isGeneral && apiOperation.Permission!="") {
				return GetNotAuthorized(apiOperation.Permission.Split(','),isDateLimit);
			}
			if(title!="" && detail!="") {
				return EndSentence(title)+"\r\n"+detail;
			}
			if(title!="" || detail!="") {
				return title+detail;
			}
			return "Not authorized: the OpenPMS API refused this for the signed-in user.";
		}

		private static string EndSentence(string text) {
			return text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?') ? text : text+".";
		}

		///<summary>With Security.IsAuthorized's words for a permission that is limited by date.</summary>
		private static string GetNotAuthorized(IEnumerable<string> enumerablePermissions,bool isDateLimit) {
			return "Not authorized for "+GetPermissionNames(string.Join(",",enumerablePermissions))+"."+(isDateLimit ? " Date limitation." : "");
		}

		///<summary>The members that a 403 has beside the problem's own when a permission would have opened it, whatever its code. Permissions: the names of EnumPermType of which any one would have been
		///enough, each once, and only those that this build knows. They say what this request needed, which can be another one than the operation's x-permission: what a stopped save was for, where a
		///document comes from. DateLimit: the user has the permission, but only for records dated after that day. Untrusted: at most PERMISSIONS_MAX are looked at.</summary>
		internal static (List<string> listPermissions,bool isDateLimit) GetPermissionsRefused(byte[]? arrayAnswer) {
			List<string> listPermissions=new List<string>();
			try {
				using JsonDocument jsonDocument=JsonDocument.Parse(arrayAnswer??Array.Empty<byte>());
				if(jsonDocument.RootElement.ValueKind!=JsonValueKind.Object || !jsonDocument.RootElement.TryGetProperty("Permissions",out JsonElement jsonElement) || jsonElement.ValueKind!=JsonValueKind.Array) {
					return (listPermissions,false);
				}
				listPermissions.AddRange(jsonElement.EnumerateArray().Take(PERMISSIONS_MAX).Where(x => x.ValueKind==JsonValueKind.String).Select(x => x.GetString()??"")
					.Where(x => x!=nameof(EnumPermType.None) && Enum.IsDefined(typeof(EnumPermType),x)).Distinct());//by its exact name: never a number or a list
				return (listPermissions,jsonDocument.RootElement.TryGetProperty("DateLimit",out JsonElement jsonElementDate) && jsonElementDate.ValueKind==JsonValueKind.String
					&& DateOnly.TryParseExact(jsonElementDate.GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateOnly _));
			}
			catch(JsonException) {
				return (listPermissions,false);
			}
		}

		///<summary>The program's words in a refusal's detail, with the permissions that would have been enough when the words don't name one as staff know it. "" for the API's own words with a
		///permission's internal name ("Needs one of: PaymentCreate, PaymentEdit."): the message says it better.</summary>
		private static string AddPermissions(string detail,List<string> listPermissions,bool isDateLimit) {
			if(detail=="" || listPermissions.Count==0) {
				return detail;
			}
			if(NamesPermission(detail,listPermissions)) {
				return "";
			}
			return listPermissions.Exists(x => detail.Contains(GetPermissionNames(x),StringComparison.OrdinalIgnoreCase)) ? detail : detail+"\r\n"+GetNotAuthorized(listPermissions,isDateLimit);
		}

		///<summary>Whether the text has one of the permissions by its internal name, which staff don't know. The program's own words never do.</summary>
		private static bool NamesPermission(string text,IReadOnlyList<string> listPermissions) {
			return listPermissions.Any(x => GetPermissionNames(x)!=x && text.Split(' ',',','.',':',';','(',')','`','\r','\n').Contains(x));
		}

		///<summary>CRM-1 (crm.md 11.6, review finding 10): an operation's x-permission ("CommContacts,CommlogEdit") as people read the permissions, by
		///their display names ("Communication Contacts, Notes and Inbox, Commlog Edit"); a name the program does not know is kept as it is.</summary>
		internal static string GetPermissionNames(string permission) {
			List<string> listNames=new List<string>();
			foreach(string name in permission.Split(',')) {
				string nameTrimmed=name.Trim();
				if(nameTrimmed=="") {
					continue;
				}
				string nameShown=nameTrimmed;
				if(Enum.TryParse(nameTrimmed,ignoreCase:false,out EnumPermType enumPermType) && Enum.IsDefined(typeof(EnumPermType),enumPermType)) {
					try {
						string description=GroupPermissions.GetDesc(enumPermType);
						if(!string.IsNullOrWhiteSpace(description)) {
							nameShown=description;
						}
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						ex.DoNothing();//no description available (the translation cache not filled): the enum name stays
					}
				}
				listNames.Add(nameShown);
			}
			return string.Join(", ",listNames);
		}

		///<summary>API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): opens the event stream (streamEvents) with the same TLS, certificate
		///and token as every call: types (a comma-separated list of types and families) and lastEventId ("" for none, else the last EventNum, sent as
		///Last-Event-ID). The answer's headers within DefaultTimeout; then the stream's lines are read with readTimeout and no overall limit. A failure
		///status throws as for Send (a 401 for the session to refresh); a 200 that is not text/event-stream is refused as a whole. Not retried: the
		///stream reconnects on its own schedule.</summary>
		public async Task<ApiEventConnection> OpenEventStreamAsync(ApiCall apiCall,string lastEventId,TimeSpan readTimeout,CancellationToken cancellationToken) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.Method!="GET" || apiOperation.TypeResponse!=null || apiCall.Body!=null) {
				throw new ArgumentException(apiOperation.OperationId+" is not an operation that answers with an event stream.",nameof(apiCall));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			if(lastEventId!="" && !lastEventId.All(x => x>='0' && x<='9')) {
				throw new ArgumentException("Last-Event-ID is an EventNum.",nameof(lastEventId));
			}
			Uri uri=BuildUri(apiCall);
			using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Get,uri);
			httpRequestMessage.Version=System.Net.HttpVersion.Version11;
			httpRequestMessage.VersionPolicy=HttpVersionPolicy.RequestVersionExact;
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaEventStream));
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaProblem));
			if(apiOperation.NeedsToken) {
				httpRequestMessage.Headers.Authorization=new AuthenticationHeaderValue("Bearer",apiCall.AccessToken);
			}
			if(lastEventId!="") {
				httpRequestMessage.Headers.TryAddWithoutValidation("Last-Event-ID",lastEventId);
			}
			if(apiCall.IsBackground) {
				httpRequestMessage.Headers.TryAddWithoutValidation(HeaderBackground,"true");
			}
			using CancellationTokenSource cancellationTokenSourceHeaders=new CancellationTokenSource(DefaultTimeout,_timeProvider);
			using CancellationTokenSource cancellationTokenSourceLinked=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
				cancellationTokenSourceHeaders.Token);
			HttpResponseMessage httpResponseMessage;
			try {
				httpResponseMessage=await _httpClient.SendAsync(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSourceLinked.Token)
					.ConfigureAwait(false);
			}
			catch(HttpRequestException ex) {
				ApiConnectionFailedException apiConnectionFailedException=ConnectionFailed(apiOperation,ex);
				_apiFailFast?.NoteFailure();
				throw Fail(new ApiUnavailableException(apiOperation.OperationId,apiConnectionFailedException.Message,ex),apiConnectionFailedException.Reason);
			}
			catch(OperationCanceledException ex) when(!cancellationToken.IsCancellationRequested) {
				_apiFailFast?.NoteFailure();
				throw Fail(new ApiUnavailableException(apiOperation.OperationId,ApiException.GetNotAvailableText(),ex) { IsTimeUp=true },
					"did not answer within "+(int)DefaultTimeout.TotalSeconds+" seconds.");
			}
			_apiFailFast?.NoteSuccess();//an answer, whatever its status
			int status=(int)httpResponseMessage.StatusCode;
			string mediaType=httpResponseMessage.Content.Headers.ContentType?.MediaType??"";
			if(status==200 && string.Equals(mediaType,MediaEventStream,StringComparison.OrdinalIgnoreCase)) {
				try {
					Stream stream=await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
					return new ApiEventConnection(httpResponseMessage,stream,readTimeout,_timeProvider);
				}
				catch(Exception) {
					httpResponseMessage.Dispose();
					throw;
				}
			}
			using(httpResponseMessage) {
				byte[] arrayAnswer;
				try {
					arrayAnswer=await ReadBounded(true,httpResponseMessage,cancellationTokenSourceLinked.Token,false).ConfigureAwait(false);
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is HttpRequestException) {
					if(!cancellationToken.IsCancellationRequested) {
						_apiFailFast?.NoteFailure();
					}
					throw Fail(new ApiUnavailableException(apiOperation.OperationId,ApiException.GetNotAvailableText(),ex),"stopped while answering.");
				}
				//A failure status: problem details to an ApiException, as for every other call.
				ReadAnswer<ApiEmpty>(apiCall,httpResponseMessage,arrayAnswer,"");
				throw Fail(new ApiException(apiOperation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "+apiOperation.OperationId
					+" is not an event stream."));
			}
		}

		private ApiException Fail(ApiException apiException,string reason="") {
			_actionLog(apiException.ToLogLine()+(reason=="" ? "" : " "+reason));
			return apiException;
		}

		///<summary>A code or request ID from the server, kept only when it is short and of safe characters (it goes to the log); otherwise "".</summary>
		internal static string Clean(string? text,int maxLength,bool isCode) {
			return ApiTls.CleanCode(text,maxLength,isCode);
		}

		///<summary>A title from the server for the user: control characters removed, at most maxLength characters.</summary>
		internal static string CleanText(string? text,int maxLength) {
			return ApiTls.CleanText(text,maxLength);
		}

		///<summary>CleanText of a text of several lines: its line breaks stay, for the program's words have them ("...at least one completed procedure.", then "Not authorized for: ...").</summary>
		private static string CleanLines(string? text,int maxLength) {
			return CleanText((text??"").Replace("\r\n","\n").Replace('\n','\u2028'),maxLength).Replace("\u2028","\r\n").Trim();
		}

		public void Dispose() {
			if(_isHttpClientOwned) {
				_httpClient.Dispose();
			}
		}

		///<summary>No answer came: the connection failed (IsRetryable: before anything was answered), the TLS handshake failed, or the time ran out.
		///Reason is for the log only.</summary>
		private sealed class ApiConnectionFailedException:Exception {
			public bool IsRetryable { get; }
			public string Reason { get; }
			public bool IsTimeUp { get; set; }

			public ApiConnectionFailedException(string message,string reason,bool isRetryable,Exception inner):base(message,inner) {
				Reason=reason;
				IsRetryable=isRetryable;
			}
		}
	}
}
