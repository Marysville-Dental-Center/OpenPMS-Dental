// The one sender of requests to the OpenPMS API: synchronous, with the token, Idempotency-Key, If-Match, JSON, the answer's ETag and every failure
// as an ApiException. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3 and 3.11).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The answer type of an operation that answers with no body (204).</summary>
	public sealed class ApiEmpty {
	}

	///<summary>One call: the operation, its path values and query, the body, the ETag for If-Match, the bearer token, and the Idempotency-Key (null:
	///the transport makes one for a POST that takes one, and keeps it for the call's retry).</summary>
	public sealed class ApiCall {
		public ApiOperation Operation { get; }
		public IReadOnlyDictionary<string,long>? PathValues { get; set; }
		public IReadOnlyList<KeyValuePair<string,string>>? Query { get; set; }
		public object? Body { get; set; }
		///<summary>API-1: JSON members of Body written as null (the JSON options write no null otherwise). A PUT sends only the fields it changes, and
		///null clears one (the specification's style); each name must be a field whose schema allows null (ApiNullableFields), left null in Body.
		///</summary>
		public IReadOnlyCollection<string>? NullFields { get; set; }
		///<summary>API-1: the answer is a secret shown once (a new PIN, an enroll code): its bytes are cleared once read.</summary>
		public bool IsAnswerSecret { get; set; }
		public string? IfMatch { get; set; }
		public string? AccessToken { get; set; }
		public string? IdempotencyKey { get; set; }
		///<summary>The call's time limit; null for ApiTransport.DefaultTimeout.</summary>
		public TimeSpan? Timeout { get; set; }
		///<summary>Failure statuses the operation answers with its own schema, read as an answer (getHealth's 503 with a SystemHealth).</summary>
		public IReadOnlyCollection<int>? StatusesAsAnswer { get; set; }
		///<summary>False: never sent twice, not even when the connection failed (the sign-out at log off).</summary>
		public bool IsRetryAllowed { get; set; }=true;

		public ApiCall(ApiOperation apiOperation) {
			Operation=apiOperation;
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

	///<summary>Sends calls to one API server over one HttpClient (ApiHttp), synchronously: HttpClient.Send and a synchronous read of the answer, so
	///nothing here is a task (CLAUDE.md, "C#"). Only this server's base URI is ever requested. Retries once, at once, only a GET or a POST with an
	///Idempotency-Key whose connection failed before an answer; never an answer, never a PUT or DELETE, and it never sleeps. Accepts JSON and problem
	///details answers of at most MaxAnswerBytes only.</summary>
	public sealed class ApiTransport:IDisposable {
		public static readonly TimeSpan DefaultTimeout=TimeSpan.FromSeconds(30);
		public const int MaxAnswerBytes=16*1024*1024;
		private const string MediaJson="application/json";
		private const string MediaProblem="application/problem+json";
		private readonly HttpClient _httpClient;
		private readonly bool _isHttpClientOwned;
		private readonly ApiServerCertificateValidator? _apiServerCertificateValidator;
		private readonly Action<string> _actionLog;
		private readonly TimeProvider _timeProvider;

		public ApiAddress Address { get; }

		///<summary>actionLog gets one line per failure (ApiException.ToLogLine and the reason of a refused certificate); null logs to the program's log
		///folder OpenPmsApi.</summary>
		public ApiTransport(ApiAddress apiAddress,HttpClient httpClient,ApiServerCertificateValidator? apiServerCertificateValidator,
			Action<string>? actionLog=null,bool isHttpClientOwned=true,TimeProvider? timeProvider=null)
		{
			Address=apiAddress;
			_httpClient=httpClient;
			_apiServerCertificateValidator=apiServerCertificateValidator;
			_actionLog=actionLog??ApiLog.Write;
			_isHttpClientOwned=isHttpClientOwned;
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>Sends the call and returns the answer, or throws ApiException (ApiUnavailableException, ApiPreconditionFailedException,
		///ApiForbiddenException). T is the operation's answer type, ApiEmpty for none. Throws ArgumentException or InvalidOperationException, before
		///anything is sent, for a call the operation does not allow (a PUT or DELETE without If-Match, a token missing, a body of the wrong type).</summary>
		public ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			ApiOperation apiOperation=apiCall.Operation;
			CheckCall<T>(apiCall);
			Uri uri=BuildUri(apiCall);
			string idempotencyKey="";
			if(apiOperation.Method=="POST" && apiOperation.TakesIdempotencyKey) {
				idempotencyKey=string.IsNullOrEmpty(apiCall.IdempotencyKey) ? Guid.NewGuid().ToString("N") : apiCall.IdempotencyKey!;
			}
			bool isRetrySafe=apiCall.IsRetryAllowed && (apiOperation.Method=="GET" || idempotencyKey!="");
			int countAttempts=isRetrySafe ? 2 : 1;
			TimeSpan timeout=apiCall.Timeout??DefaultTimeout;
			for(int attempt=1;;attempt++) {
				try {
					return SendOnce<T>(apiCall,uri,idempotencyKey,timeout);
				}
				catch(ApiConnectionFailedException ex) when(attempt<countAttempts && ex.IsRetryable) {
					_actionLog(apiOperation.OperationId+": the connection failed before an answer; trying once more.");
				}
				catch(ApiConnectionFailedException ex) {
					ApiUnavailableException apiUnavailableException=new ApiUnavailableException(apiOperation.OperationId,ex.Message,ex.InnerException);
					_actionLog(apiUnavailableException.ToLogLine()+(ex.Reason=="" ? "" : " "+ex.Reason));
					throw apiUnavailableException;
				}
			}
		}

		private void CheckCall<T>(ApiCall apiCall) {
			ApiOperation apiOperation=apiCall.Operation;
			if(apiOperation.RequiresIfMatch && string.IsNullOrEmpty(apiCall.IfMatch)) {
				throw new ArgumentException(apiOperation.OperationId+" requires If-Match: send the ETag of the object as it was read.",nameof(apiCall));
			}
			if(apiOperation.NeedsToken && string.IsNullOrEmpty(apiCall.AccessToken)) {
				throw new InvalidOperationException(apiOperation.OperationId+" needs a session's access token.");
			}
			if(apiOperation.TypeRequest==null && apiCall.Body!=null) {
				throw new ArgumentException(apiOperation.OperationId+" takes no body.",nameof(apiCall));
			}
			if(apiOperation.TypeRequest!=null && (apiCall.Body==null || apiCall.Body.GetType()!=apiOperation.TypeRequest)) {
				throw new ArgumentException(apiOperation.OperationId+" takes a "+apiOperation.TypeRequest.Name+".",nameof(apiCall));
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
			if(typeof(T)!=typeExpected) {
				throw new ArgumentException(apiOperation.OperationId+" answers with a "+typeExpected.Name+", not a "+typeof(T).Name+".",nameof(apiCall));
			}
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
			StringBuilder stringBuilder=new StringBuilder(apiCall.Operation.GetRelativePath(apiCall.PathValues));
			if(apiCall.Query!=null && apiCall.Query.Count>0) {
				stringBuilder.Append('?');
				stringBuilder.Append(string.Join("&",apiCall.Query.Select(x => Uri.EscapeDataString(x.Key)+"="+Uri.EscapeDataString(x.Value))));
			}
			Uri uri=new Uri(Address.BaseUri,stringBuilder.ToString());
			if(!Address.IsOwnUri(uri)) {
				throw new InvalidOperationException(apiCall.Operation.OperationId+" would leave the configured server.");
			}
			return uri;
		}

		private ApiResponse<T> SendOnce<T>(ApiCall apiCall,Uri uri,string idempotencyKey,TimeSpan timeout) where T:class {
			ApiOperation apiOperation=apiCall.Operation;
			using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(new HttpMethod(apiOperation.Method),uri);
			//HTTP/1.1 exactly: the synchronous HttpClient.Send supports no other version.
			httpRequestMessage.Version=System.Net.HttpVersion.Version11;
			httpRequestMessage.VersionPolicy=HttpVersionPolicy.RequestVersionExact;
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaJson));
			httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaProblem));
			if(apiOperation.NeedsToken) {
				httpRequestMessage.Headers.Authorization=new AuthenticationHeaderValue("Bearer",apiCall.AccessToken);
			}
			if(idempotencyKey!="") {
				httpRequestMessage.Headers.TryAddWithoutValidation("Idempotency-Key",idempotencyKey);
			}
			if(!string.IsNullOrEmpty(apiCall.IfMatch)) {
				httpRequestMessage.Headers.TryAddWithoutValidation("If-Match",apiCall.IfMatch);
			}
			if(apiCall.Body!=null) {
				byte[] arrayBody=SerializeBody(apiCall);
				ByteArrayContent byteArrayContent=new ByteArrayContent(arrayBody);
				byteArrayContent.Headers.ContentType=new MediaTypeHeaderValue(MediaJson);
				httpRequestMessage.Content=byteArrayContent;
			}
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(timeout);
			HttpResponseMessage httpResponseMessage;
			try {
				httpResponseMessage=_httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSource.Token);
			}
			catch(HttpRequestException ex) {
				throw ConnectionFailed(apiOperation,ex);
			}
			catch(OperationCanceledException ex) when(cancellationTokenSource.IsCancellationRequested) {
				throw new ApiConnectionFailedException("The OpenPMS API at "+Address+" did not answer within "+(int)timeout.TotalSeconds+" seconds.","",
					false,ex);
			}
			using(httpResponseMessage) {
				byte[] arrayAnswer;
				try {
					//A stalled answer ends with the call's time limit: disposing the answer unblocks the read.
					using CancellationTokenRegistration cancellationTokenRegistration=cancellationTokenSource.Token.Register(() => httpResponseMessage.Dispose());
					arrayAnswer=ReadBounded(httpResponseMessage,cancellationTokenSource.Token,apiCall.IsAnswerSecret);
				}
				catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is HttpRequestException) {
					throw new ApiConnectionFailedException("The OpenPMS API at "+Address+" stopped while answering.","",false,ex);
				}
				try {
					return ReadAnswer<T>(apiCall,httpResponseMessage,arrayAnswer,idempotencyKey);
				}
				finally {
					if(apiCall.IsAnswerSecret) {
						Array.Clear(arrayAnswer,0,arrayAnswer.Length);
					}
				}
			}
		}

		private ApiConnectionFailedException ConnectionFailed(ApiOperation apiOperation,HttpRequestException ex) {
			if(ex.InnerException is AuthenticationException) {
				string refusal=_apiServerCertificateValidator?.RefusalLast??"";
				if(refusal!="") {
					return new ApiConnectionFailedException("The OpenPMS API server's certificate was refused: "+refusal,refusal,false,ex);
				}
				return new ApiConnectionFailedException("The secure connection to the OpenPMS API at "+Address+" failed: the server did not accept this "
					+"computer's certificate, or it does not offer TLS 1.3.","tls: "+ex.InnerException.Message,false,ex);
			}
			return new ApiConnectionFailedException("The OpenPMS API at "+Address+" is not answering.","",true,ex);
		}

		///<summary>The answer's body, at most MaxAnswerBytes; refused as a whole when it is larger. isSecret: the read buffers are cleared after the
		///copy (the answer is a secret shown once).</summary>
		private static byte[] ReadBounded(HttpResponseMessage httpResponseMessage,CancellationToken cancellationToken,bool isSecret) {
			long? lengthDeclared=httpResponseMessage.Content.Headers.ContentLength;
			if(lengthDeclared>MaxAnswerBytes) {
				throw new IOException("The answer is larger than "+MaxAnswerBytes+" bytes.");
			}
			using Stream stream=httpResponseMessage.Content.ReadAsStream(cancellationToken);
			using MemoryStream memoryStream=new MemoryStream();
			byte[] arrayBuffer=new byte[81920];
			try {
				while(true) {
					int countRead=stream.Read(arrayBuffer,0,arrayBuffer.Length);
					if(countRead==0) {
						break;
					}
					if(memoryStream.Length+countRead>MaxAnswerBytes) {
						throw new IOException("The answer is larger than "+MaxAnswerBytes+" bytes.");
					}
					memoryStream.Write(arrayBuffer,0,countRead);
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

		private ApiResponse<T> ReadAnswer<T>(ApiCall apiCall,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,string idempotencyKey)
			where T:class
		{
			ApiOperation apiOperation=apiCall.Operation;
			int status=(int)httpResponseMessage.StatusCode;
			DateTimeOffset dateTimeReceived=_timeProvider.GetUtcNow();
			DateTimeOffset? dateAnswer=httpResponseMessage.Headers.Date;
			bool isAnswer=(status>=200 && status<300) || (apiCall.StatusesAsAnswer!=null && apiCall.StatusesAsAnswer.Contains(status));
			string mediaType=httpResponseMessage.Content.Headers.ContentType?.MediaType??"";
			if(isAnswer) {
				string eTag=httpResponseMessage.Headers.ETag?.ToString()??"";
				bool isReplayed=httpResponseMessage.Headers.TryGetValues("Idempotent-Replayed",out IEnumerable<string>? enumerableReplayed)
					&& enumerableReplayed.Any(x => string.Equals(x.Trim(),"true",StringComparison.OrdinalIgnoreCase));
				if(typeof(T)==typeof(ApiEmpty)) {
					return new ApiResponse<T>(status,null,eTag,isReplayed,idempotencyKey,dateAnswer,dateTimeReceived);
				}
				if(!string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase) || arrayAnswer.Length==0) {
					throw Fail(new ApiException(apiOperation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "+apiOperation.OperationId
						+" is not JSON."));
				}
				T? value;
				try {
					value=JsonSerializer.Deserialize<T>(arrayAnswer,ApiJson.Options);
				}
				catch(JsonException ex) {
					throw Fail(new ApiException(apiOperation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "+apiOperation.OperationId
						+" could not be read.",null,ex));
				}
				if(value==null) {
					throw Fail(new ApiException(apiOperation.OperationId,status,"invalid_answer","","The OpenPMS API's answer to "+apiOperation.OperationId
						+" is empty."));
				}
				return new ApiResponse<T>(status,value,eTag,isReplayed,idempotencyKey,dateAnswer,dateTimeReceived);
			}
			Problem? problem=null;
			if(arrayAnswer.Length>0 && (string.Equals(mediaType,MediaProblem,StringComparison.OrdinalIgnoreCase)
				|| string.Equals(mediaType,MediaJson,StringComparison.OrdinalIgnoreCase)))
			{
				try {
					problem=JsonSerializer.Deserialize<Problem>(arrayAnswer,ApiJson.Options);
				}
				catch(JsonException) {
					problem=null;//Not problem details: the status alone says what happened.
				}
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
					throw Fail(new ApiPreconditionFailedException(apiOperation.OperationId,code,requestId));
				case 403:
					throw Fail(new ApiForbiddenException(apiOperation.OperationId,code,requestId,GetForbiddenMessage(apiOperation,code,title)));
			}
			string message=title!="" ? title : "The OpenPMS API answered "+apiOperation.OperationId+" with status "+status+".";
			throw Fail(new ApiException(apiOperation.OperationId,status,code,requestId,message,retryAfterSeconds));
		}

		///<summary>The message of a 403 (3.3): the certificate not registered (client_not_trusted_for_users), "Not authorized for" the operation's
		///x-permission, or the problem's title when the operation names no permission.</summary>
		internal static string GetForbiddenMessage(ApiOperation apiOperation,string code,string title) {
			if(code=="client_not_trusted_for_users") {
				return "The OpenPMS API has not registered this computer's certificate as a workstation that signs its users in. Register its SHA-256 "
					+"fingerprint (Setup, OpenPMS API) with the API.";
			}
			if(apiOperation.Permission!="") {
				return "Not authorized for "+apiOperation.Permission.Replace(",",", ")+".";
			}
			if(title!="") {
				return title;
			}
			return "Not authorized: the OpenPMS API refused this for the signed-in user.";
		}

		private ApiException Fail(ApiException apiException) {
			_actionLog(apiException.ToLogLine());
			return apiException;
		}

		///<summary>A code or request ID from the server, kept only when it is short and of safe characters (it goes to the log); otherwise "".</summary>
		internal static string Clean(string? text,int maxLength,bool isCode) {
			if(string.IsNullOrEmpty(text) || text!.Length>maxLength) {
				return "";
			}
			foreach(char c in text) {
				bool isAllowed=(c>='a' && c<='z') || (c>='0' && c<='9') || c=='_'
					|| (!isCode && ((c>='A' && c<='Z') || c=='-' || c=='.' || c==':'));
				if(!isAllowed) {
					return "";
				}
			}
			return text;
		}

		///<summary>A title from the server for the user: control characters removed, at most maxLength characters.</summary>
		internal static string CleanText(string? text,int maxLength) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			string textClean=new string(text!.Where(x => !char.IsControl(x)).ToArray()).Trim();
			if(textClean.Length>maxLength) {
				textClean=textClean.Substring(0,maxLength);
			}
			return textClean;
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

			public ApiConnectionFailedException(string message,string reason,bool isRetryable,Exception inner):base(message,inner) {
				Reason=reason;
				IsRetryable=isRetryable;
			}
		}
	}
}
