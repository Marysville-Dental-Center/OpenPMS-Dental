// API-0: a fake OpenPMS API in the test process: Kestrel on 127.0.0.1, TLS 1.3 only, the test server certificate, client certificates required and
// checked against the test CA. It serves health, capabilities and the session operations as the pinned specification has them, and a test
// resource (/test/items) for ETag, If-Match, 412 and Idempotency-Key replays. Every request is recorded (method, path, headers, body) so the tests can
// check what the program sends. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>One request as the fake API received it.</summary>
	public sealed class RecordedRequest {
		public string Method="";
		public string PathAndQuery="";
		public string Host="";
		public Dictionary<string,string> DictHeaders=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
		public string Body="";
		///<summary>CRM-2: the body's bytes as received (a multipart body with a picture is not text).</summary>
		public byte[] BodyBytes=Array.Empty<byte>();
		public string ClientThumbprint="";
		///<summary>CH-API: headers the answer carries (Location, Retry-After, Openpms-Inquiry), set by the part that answers.</summary>
		public Dictionary<string,string> DictHeadersAnswer=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
		///<summary>READS-G, G2: the status and the bytes of the answer's body, as they went out (compressed).</summary>
		public int StatusAnswer;
		public int CountBytesAnswered;
		///<summary>READS-L5: when it came, and how long the stand-in itself took for the answer.</summary>
		public DateTime DateTimeReceived;
		public double MsAnswer;
		///<summary>The connection it came on.</summary>
		public string ConnectionId="";

		public string GetHeader(string name) {
			return DictHeaders.TryGetValue(name,out string? value) ? value : "";
		}

		///<summary>Everything the program sent, as text: method, path, headers, body.</summary>
		public string GetAllText() {
			return Method+" "+PathAndQuery+"\n"+string.Join("\n",DictHeaders.Select(x => x.Key+": "+x.Value))+"\n"+Body;
		}
	}

	///<summary>READS-G, G2: an answer as a test wants it, whatever the rest of the stand-in would say.</summary>
	public sealed class FakeRawAnswer {
		public int Status=200;
		public string ContentType="application/json";
		public byte[] Body=Array.Empty<byte>();
		public Dictionary<string,string> DictHeaders=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
		///<summary>The server closes the connection a moment later, while nobody uses it, without having said so.</summary>
		public bool IsConnectionClosedAfter;
		///<summary>The request has come in and may be done, but no answer goes out: the connection breaks.</summary>
		public bool IsAnswerLost;
	}

	///<summary>The fake API. Start it with a server certificate; its Address is "127.0.0.1:port".</summary>
	public sealed class FakeApiServer:IDisposable {
		private readonly object _lock=new object();
		private readonly WebApplication _webApplication;
		private readonly X509Certificate2 _x509Certificate2Ca;
		private readonly List<RecordedRequest> _listRequests=new List<RecordedRequest>();
		private readonly Dictionary<string,long> _dictAccessTokens=new Dictionary<string,long>(StringComparer.Ordinal);
		private readonly Dictionary<string,long> _dictRefreshTokens=new Dictionary<string,long>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetRefreshUsed=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<long> _hashSetSessionsEnded=new HashSet<long>();
		private readonly Dictionary<string,(int status,string body,string eTag)> _dictIdempotent=new Dictionary<string,(int,string,string)>(StringComparer.Ordinal);
		private readonly Dictionary<long,int> _dictItemVersions=new Dictionary<long,int>();
		private long _sessionNumLast;
		private bool _isStopped;
		///<summary>API-1: the user of each session opened with createAuthSession.</summary>
		private readonly Dictionary<long,long> _dictSessionUsers=new Dictionary<long,long>();

		///<summary>API-1: the front desk part (FakeFrontDesk.cs).</summary>
		public FakeFrontDesk FrontDesk { get; }=new FakeFrontDesk();

		public string Address { get; }
		public bool IsHealthDown { get; set; }
		///<summary>API-0b: the TLS handshake refuses every client certificate, as a server that does not trust this computer's.</summary>
		public bool IsClientCertificateRefused { get; set; }
		///<summary>API-0b: when set, GET /health answers 403 with this code, as an API that has not registered the certificate.</summary>
		public string HealthRefuseCode { get; set; }="";
		///<summary>HL7-GUARD: when set, GET /capabilities without a token answers this, as an API does that tells a registered computer before anyone signs in; else 401.
		///</summary>
		public SystemCapabilities? CapabilitiesWithoutToken { get; set; }
		///<summary>What the capabilities name as the practice's.</summary>
		public string? TimeZone { get; set; }="America/Los_Angeles";
		///<summary>When set, POST /auth/sessions answers 403 with this code.</summary>
		public string RefuseSessionsCode { get; set; }="";
		///<summary>READS-G: more than 0: createAuthSession answers 423 locked_out with this Retry-After, as for a user who is locked.</summary>
		public int LockedSeconds { get; set; }
		public TimeSpan AccessTokenLifetime { get; set; }=TimeSpan.FromMinutes(15);
		///<summary>API-RECONNECT: the IdleTimeout every issue and refresh carries (duration-hms), null for none, as the API's staff sessions.</summary>
		public string? SessionIdleTimeout { get; set; }
		///<summary>API-RECONNECT: how long each createAuthSession takes, to let threads meet.</summary>
		public int CreateDelayMs { get; set; }
		///<summary>READS-L5: false for a server that leaves out the capabilities a new session asks for (WithCapabilities), as one that couldn't read them.</summary>
		public bool IsCapabilitiesIssued { get; set; }=true;
		///<summary>API-RECONNECT: each session's ExpiresAt, fixed at its open (12 hours) and never moved by a refresh, as the API does.</summary>
		private readonly Dictionary<long,DateTimeOffset> _dictSessionExpires=new Dictionary<long,DateTimeOffset>();
		///<summary>How long each refresh takes, to let threads meet.</summary>
		public int RefreshDelayMs { get; set; }
		///<summary>How long every request waits before it is worked on, as over a slow line.</summary>
		public int AnswerDelayMs { get; set; }
		///<summary>API-SESSION-END: each ended session's EndedReason, told with a refused refresh's session_ended as the service does since 65dfd01;
		///a session ended with none is refused as a service before it did (session_ended alone).</summary>
		private readonly Dictionary<long,string> _dictEndedReasons=new Dictionary<long,string>();
		///<summary>API-SESSION-END: when set, a refused refresh answers 401 with this code and no reason (invalid_token,
		///token_bound_to_another_client).</summary>
		public string RefreshRefusalCode { get; set; }="";
		///<summary>The next POST /test/items is carried out and then its connection aborted, as an answer lost on the wire.</summary>
		public bool IsNextCreateAnswerLost { get; set; }
		public int CountItemsCreated { get; private set; }
		public int CountRefreshes { get; private set; }
		public int CountSignOuts { get; private set; }
		public int CountRevokes { get; private set; }
		///<summary>CRM-1: the communication part this server serves, or null (none, as for API-0).</summary>
		public FakeCommApi? Comm { get; set; }
		///<summary>CH-API: the clearinghouse part this server serves, or null (none).</summary>
		public FakeClearinghouseApi? Clearinghouse { get; set; }
		///<summary>OS-EMAIL and OS-OPTOUT: the e-mail area and the chart's opt-outs, when a test gives the server them (FakeEmailApi).</summary>
		public FakeEmailApi? Email { get; set; }
		///<summary>SREL-1: the scheduling releases part this server serves, or null (none).</summary>
		public FakeSchedulingApi? Scheduling { get; set; }

		#region What an answer says of itself (READS-G, G2)
		///<summary>Openpms-As-Of of every answer to a signed-in caller, which the API always says; "" for an answer that lost it.</summary>
		public string AsOf { get; set; }="s1.1";
		///<summary>Server-Timing of every answer; "" for none.</summary>
		public string ServerTiming { get; set; }="";
		///<summary>JSON above 1 KB is compressed for whoever asks for it, but not under /auth.</summary>
		public bool IsCompressing { get; set; }
		///<summary>Every GET that answers with JSON has an ETag, and 304 to the same in If-None-Match.</summary>
		public bool IsConditional { get; set; }
		///<summary>Openpms-Screen of a save that succeeded: given the header, the request and the save's own answer, the JSON of the member Screen; null for an API that does not know the
		///header.</summary>
		public Func<string,RecordedRequest,string,string?>? FuncScreen { get; set; }
		///<summary>Asked first: the whole answer to a request, null to go on as always.</summary>
		public Func<RecordedRequest,FakeRawAnswer?>? FuncRaw { get; set; }

		///<summary>The version of a body: as the API's, the same for the same body.</summary>
		private static string MakeETag(string body) {
			return "\""+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(body))).Substring(0,16)+"\"";
		}

		///<summary>The save's answer with the member Screen; a 204 becomes a 200 that has nothing else.</summary>
		private void AddScreen(RecordedRequest recordedRequest,ref (int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer) {
			string header=recordedRequest.GetHeader("Openpms-Screen");
			if(FuncScreen==null || header=="" || answer.status<200 || answer.status>=300) {
				return;
			}
			string? screen=FuncScreen(header,recordedRequest,answer.body);
			if(screen==null) {
				return;
			}
			System.Text.Json.Nodes.JsonObject jsonObject=answer.body=="" ? new System.Text.Json.Nodes.JsonObject() : System.Text.Json.Nodes.JsonNode.Parse(answer.body)!.AsObject();
			jsonObject["Screen"]=System.Text.Json.Nodes.JsonNode.Parse(screen);
			answer=(answer.status==204 ? 200 : answer.status,jsonObject.ToJsonString(),answer.eTag,"application/json",answer.isReplayed,false);
		}

		public static byte[] Compress(byte[] arrayBytes) {
			using MemoryStream memoryStream=new MemoryStream();
			using(GZipStream gZipStream=new GZipStream(memoryStream,CompressionLevel.Fastest,leaveOpen:true)) {
				gZipStream.Write(arrayBytes,0,arrayBytes.Length);
			}
			return memoryStream.ToArray();
		}

		private static async Task AnswerRaw(HttpContext httpContext,RecordedRequest recordedRequest,FakeRawAnswer fakeRawAnswer) {
			httpContext.Response.StatusCode=recordedRequest.StatusAnswer=fakeRawAnswer.Status;
			foreach(KeyValuePair<string,string> keyValuePair in fakeRawAnswer.DictHeaders) {
				httpContext.Response.Headers[keyValuePair.Key]=keyValuePair.Value;
			}
			if(fakeRawAnswer.IsConnectionClosedAfter) {
				Microsoft.AspNetCore.Connections.Features.IConnectionLifetimeFeature connectionLifetimeFeature
					=httpContext.Features.Get<Microsoft.AspNetCore.Connections.Features.IConnectionLifetimeFeature>()!;
				httpContext.Response.OnCompleted(() => {
					_=Task.Delay(50).ContinueWith(x => connectionLifetimeFeature.Abort(),TaskScheduler.Default);
					return Task.CompletedTask;
				});
			}
			if(fakeRawAnswer.Body.Length>0) {
				httpContext.Response.ContentType=fakeRawAnswer.ContentType;
				recordedRequest.CountBytesAnswered=fakeRawAnswer.Body.Length;
				await httpContext.Response.Body.WriteAsync(fakeRawAnswer.Body);
			}
		}
		#endregion What an answer says of itself (READS-G, G2)

		///<summary>The UserNum the session's token belongs to (the createAuthSession request's), for the communication part's permission checks.
		///</summary>
		public long GetUserNumOfSession(long sessionNum) {
			lock(_lock) {
				return _dictSessionUsers.TryGetValue(sessionNum,out long userNum) ? userNum : 0;
			}
		}
		///<summary>API-2: the workflow part (FakeWorkflowApi).</summary>
		public FakeWorkflowApi Workflow { get; }=new FakeWorkflowApi();
		///<summary>MAINT-API-1: the Equipment Maintenance part (FakeMaintenanceApi; served when a test adds FakeMaintenanceApi.MakePart).</summary>
		public FakeMaintenanceApi Maintenance { get; }=new FakeMaintenanceApi();
		///<summary>API-2: parts added to the capabilities (the workflow part, FakeWorkflowApi.MakePart).</summary>
		public List<SystemPart> ListPartsExtra { get; }=new List<SystemPart>();
		///<summary>API-SET-1: the settings catalog (FakeSettingsApi), served unless a test turns it off; maintenance's work days are kept by
		///FakeMaintenanceApi (Weekdays, WeekdaysVersion).</summary>
		public FakeSettingsApi Settings { get; }=new FakeSettingsApi();
		///<summary>API-SET-2: the forms due rules (FakeFormsRulesApi), served unless a test turns them off.</summary>
		public FakeFormsRulesApi FormsRules { get; }=new FakeFormsRulesApi();
		///<summary>API-SET-3: the online scheduling booking rule sets this server serves, or null (none).</summary>
		public FakeSchedulingRulesApi? SchedulingRules { get; set; }
		///<summary>PREDET-2: the predeterminations this server serves, or null (none).</summary>
		public FakePredeterminationsApi? Predeterminations { get; set; }
		///<summary>PAYER-FREQ: the payer's history before a visit (FakePayerHistoryApi), served for /workflow/frequencychecks when a test gives it.</summary>
		public FakePayerHistoryApi? PayerHistory { get; set; }
		///<summary>OS-BILLING: the billing runs, the dynamic payment plans' charges and the card processors' credentials this server serves, or null
		///(none).</summary>
		public FakeBillingChargesApi? Billing { get; set; }
		///<summary>API-EVENTS: the event stream (GET /events) this server serves, or null (none: 404).</summary>
		public FakeEventsApi? Events { get; set; }
		///<summary>SP-RECALL: the recalls area (FakeRecallsApi), served when a test adds FakeRecallsApi.MakePart to ListPartsExtra.</summary>
		public FakeRecallsApi Recalls { get; }=new FakeRecallsApi();
		///<summary>OS-VENDOR: the program links (/programlinks, /carecredit, /paysimple, /transworld) this server serves, or null (none).</summary>
		public FakeProgramLinksApi? ProgramLinks { get; set; }
		///<summary>SP-STMT: the statements area and aging this server serves, or null (none).</summary>
		public FakeStatementsApi? Statements { get; set; }
		///<summary>CH-AUTO-3: the procedures' attachments (/procedurelogs/{ProcNum}/Attachments) this server serves, or null (none).</summary>
		public FakeProcedureAttachmentsApi? ProcedureAttachments { get; set; }
		///<summary>CLAIMS-MOVE: the claims area this server serves (listed with ClaimsArea), or null (none).</summary>
		public FakeClaimsApi? Claims { get; set; }
		///<summary>API-READS, L1: what getReferenceData answers (FakeReferenceDataApi), or null (it is not served).</summary>
		public FakeReferenceDataApi? ReferenceLists { get; set; }
		///<summary>READS-L5: getProgramStatus, with the certificate alone, when a test gave the server one.</summary>
		public SystemProgramStatus? ProgramStatus { get; set; }
		///<summary>READS-L5: what each heartbeat of a computer answers, when a test gave the server one (else FakeSetupListsApi).</summary>
		public ComputerHeartbeat? Heartbeat { get; set; }
		///<summary>API-ROWS: the plain resources this server serves, any described tables (FakeRowsApi), or null (none).</summary>
		public FakeRowsApi? Rows { get; set; }
		///<summary>MA-ROUTE-1: the setup lists that are more than plain rows (FakeSetupListsApi), or null (none).</summary>
		public FakeSetupListsApi? SetupLists { get; set; }

		///<summary>MA-ROUTE-2: the setup lists that are more than a plain row (FakeSetupWholesApi), or null (none).</summary>
		public FakeSetupWholesApi? SetupWholes { get; set; }
		///<summary>SCRIBE-1: the speech part (dictation jobs, the transcription computer, the devices) this server serves, or null (none).</summary>
		public FakeSpeechApi? Speech { get; set; }

		public FakeApiServer(X509Certificate2 x509Certificate2Server,X509Certificate2 x509Certificate2Ca) {
			_x509Certificate2Ca=x509Certificate2Ca;
			Settings.Bind(ApiSettingsParts.Maintenance,
				() => new System.Text.Json.Nodes.JsonObject { [ApiMaintenance.KeyWorkDays]=ApiMaintenance.ToWeekdayNames(Maintenance.Weekdays) },
				jsonObjectChanges => Maintenance.SaveWeekdaysFromSettings(ApiMaintenance.ToWeekdays(jsonObjectChanges[ApiMaintenance.KeyWorkDays])),
				() => Maintenance.WeekdaysVersion);
			WebApplicationBuilder webApplicationBuilder=WebApplication.CreateBuilder(Array.Empty<string>());
			webApplicationBuilder.Logging.ClearProviders();
			webApplicationBuilder.WebHost.ConfigureKestrel(kestrelServerOptions => {
				kestrelServerOptions.AddServerHeader=false;
				kestrelServerOptions.Limits.MaxRequestLineSize=64*1024;//1,000 keys of 19 digits in one GET
				kestrelServerOptions.Listen(IPAddress.Loopback,0,listenOptions => {
					listenOptions.Protocols=Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
					listenOptions.UseHttps(new HttpsConnectionAdapterOptions {
						ServerCertificate=x509Certificate2Server,
						SslProtocols=SslProtocols.Tls13,
						ClientCertificateMode=ClientCertificateMode.RequireCertificate,
						CheckCertificateRevocation=false,
						ClientCertificateValidation=(x509Certificate2,x509Chain,sslPolicyErrors) => !IsClientCertificateRefused && IsClientTrusted(x509Certificate2),
					});
				});
			});
			_webApplication=webApplicationBuilder.Build();
			_webApplication.Run(HandleOrTellAsync);
			//On the pool: a test that made a window left its thread a context whose continuations wait for this very thread.
			System.Threading.Tasks.Task.Run(() => _webApplication.StartAsync()).GetAwaiter().GetResult();
			string url=_webApplication.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
			Address="127.0.0.1:"+new Uri(url).Port;
		}

		public List<RecordedRequest> GetRequests() {
			lock(_lock) {
				return _listRequests.ToList();
			}
		}

		public void ClearRequests() {
			ClickLog.Mark();
			lock(_lock) {
				_listRequests.Clear();
			}
		}

		///<summary>Every access token issued so far answers 401 from now on; the refresh tokens still work (an access token the server no longer knows).</summary>
		public void RejectCurrentAccessTokens() {
			lock(_lock) {
				_dictAccessTokens.Clear();
			}
		}

		///<summary>Ends every session, as an administrator's revocation or the idle time-out would: access and refresh tokens answer 401.</summary>
		public void EndAllSessions() {
			EndAllSessions("");
		}

		///<summary>API-SESSION-END: ends every session, each with endedReason ("" for none), which a refused refresh tells.</summary>
		public void EndAllSessions(string endedReason) {
			lock(_lock) {
				foreach(long sessionNum in _dictAccessTokens.Values.Concat(_dictRefreshTokens.Values)) {
					_hashSetSessionsEnded.Add(sessionNum);
					if(endedReason!="" && !_dictEndedReasons.ContainsKey(sessionNum)) {
						_dictEndedReasons[sessionNum]=endedReason;
					}
				}
			}
		}

		private bool IsClientTrusted(X509Certificate2 x509Certificate2) {
			using X509Chain x509Chain=new X509Chain();
			x509Chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
			x509Chain.ChainPolicy.CustomTrustStore.Add(_x509Certificate2Ca);
			x509Chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
			return x509Chain.Build(x509Certificate2);
		}

		///<summary>The header of an answer 500 that this server's own fault made, with what went wrong.</summary>
		public const string HEADER_FAULT="Fake-Api-Fault";

		///<summary>A fault of this server itself says what it was, instead of an empty 500 that looks like a fault of the program.</summary>
		private async Task HandleOrTellAsync(HttpContext httpContext) {
			try {
				await HandleAsync(httpContext);
			}
			catch(Exception ex) when(!httpContext.Response.HasStarted && !httpContext.RequestAborted.IsCancellationRequested) {
				string fault=ex.ToString();
				httpContext.Response.Clear();
				httpContext.Response.StatusCode=ex is BadHttpRequestException badHttpRequestException ? badHttpRequestException.StatusCode : 500;
				httpContext.Response.Headers[HEADER_FAULT]=new string(fault.Substring(0,Math.Min(fault.Length,6000)).Select(x => x<' ' || x>'~' ? ' ' : x).ToArray());
			}
		}

		private async Task HandleAsync(HttpContext httpContext) {
			RecordedRequest recordedRequest=new RecordedRequest { DateTimeReceived=DateTime.Now };
			recordedRequest.Method=httpContext.Request.Method;
			recordedRequest.PathAndQuery=httpContext.Request.Path+httpContext.Request.QueryString;
			recordedRequest.Host=httpContext.Request.Host.Value??"";
			foreach(KeyValuePair<string,Microsoft.Extensions.Primitives.StringValues> keyValuePair in httpContext.Request.Headers) {
				recordedRequest.DictHeaders[keyValuePair.Key]=keyValuePair.Value.ToString();
			}
			using(MemoryStream memoryStreamBody=new MemoryStream()) {
				await httpContext.Request.Body.CopyToAsync(memoryStreamBody);
				recordedRequest.BodyBytes=memoryStreamBody.ToArray();
			}
			recordedRequest.Body=Encoding.UTF8.GetString(recordedRequest.BodyBytes);
			ClickLog.Wait();
			if(AnswerDelayMs>0) {
				await Task.Delay(AnswerDelayMs);
			}
			X509Certificate2? x509Certificate2Client=await httpContext.Connection.GetClientCertificateAsync();
			recordedRequest.ClientThumbprint=x509Certificate2Client?.Thumbprint??"";
			recordedRequest.ConnectionId=httpContext.Connection.Id;
			lock(_lock) {
				_listRequests.Add(recordedRequest);
			}
			//API-EVENTS: the event stream stays open, written as the test sends events (FakeEventsApi); a request without a valid token answers 401 below.
			FakeEventsApi? fakeEventsApi=Events;
			if(fakeEventsApi!=null && recordedRequest.Method=="GET" && recordedRequest.PathAndQuery.Split('?')[0]=="/api/v1/events"
				&& GetSessionOfToken(recordedRequest)!=0)
			{
				await fakeEventsApi.StreamAsync(httpContext,recordedRequest);
				return;
			}
			FakeRawAnswer? fakeRawAnswer=FuncRaw?.Invoke(recordedRequest);
			if(fakeRawAnswer?.IsAnswerLost==true) {
				httpContext.Abort();
				return;
			}
			if(fakeRawAnswer!=null) {
				await AnswerRaw(httpContext,recordedRequest,fakeRawAnswer);
				return;
			}
			(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer=AnswerOnce(recordedRequest);
			if(answer.isAbort) {
				httpContext.Abort();
				return;
			}
			AddScreen(recordedRequest,ref answer);
			bool isJson=answer.contentType.StartsWith("application/json",StringComparison.Ordinal);
			if(IsConditional && answer.status==200 && recordedRequest.Method=="GET" && isJson) {
				answer.eTag=answer.eTag=="" ? MakeETag(answer.body) : answer.eTag;
				if(recordedRequest.GetHeader("If-None-Match")==answer.eTag) {
					answer.status=304;
					answer.body="";
				}
			}
			httpContext.Response.StatusCode=recordedRequest.StatusAnswer=answer.status;
			if(AsOf!="" && GetSessionOfToken(recordedRequest)!=0) {
				httpContext.Response.Headers["Openpms-As-Of"]=AsOf;
			}
			if(ServerTiming!="") {
				httpContext.Response.Headers["Server-Timing"]=ServerTiming;
			}
			if(answer.eTag!="") {
				httpContext.Response.Headers["ETag"]=answer.eTag;
			}
			if(answer.isReplayed) {
				httpContext.Response.Headers["Idempotent-Replayed"]="true";
			}
			foreach(KeyValuePair<string,string> keyValuePair in recordedRequest.DictHeadersAnswer) {
				httpContext.Response.Headers[keyValuePair.Key]=keyValuePair.Value;
			}
			if(answer.status==429 && FrontDesk.RetryAfterSeconds>0) {
				httpContext.Response.Headers["Retry-After"]=FrontDesk.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
			}
			if(answer.body!="") {
				httpContext.Response.ContentType=answer.contentType;
				if(answer.contentType.StartsWith("audio/",StringComparison.Ordinal) || answer.contentType.StartsWith("image/",StringComparison.Ordinal)
					|| answer.contentType.StartsWith("application/pdf",StringComparison.Ordinal))
				{
					//CRM-1 and CRM-2: a media answer's bytes travel through the answer tuple as Base64 (CH-MAIL: a PDF too).
					byte[] arrayBytes=Convert.FromBase64String(answer.body);
					await httpContext.Response.Body.WriteAsync(arrayBytes,0,arrayBytes.Length);
				}
				else {
					byte[] arrayBody=Encoding.UTF8.GetBytes(answer.body);
					if(IsCompressing && isJson && arrayBody.Length>1024 && recordedRequest.GetHeader("Accept-Encoding").Contains("gzip",StringComparison.Ordinal)
						&& !recordedRequest.PathAndQuery.StartsWith("/api/v1/auth/",StringComparison.Ordinal))
					{
						httpContext.Response.Headers["Content-Encoding"]="gzip";
						arrayBody=Compress(arrayBody);
					}
					recordedRequest.CountBytesAnswered=arrayBody.Length;
					recordedRequest.MsAnswer=(DateTime.Now-recordedRequest.DateTimeReceived).TotalMilliseconds;
					await httpContext.Response.Body.WriteAsync(arrayBody);
				}
			}
		}

		///<summary>With IsReplaying: the next saves that are carried out and whose answer never arrives.</summary>
		public int CountAnswersToLose { get; set; }
		///<summary>As the service: the same Idempotency-Key again is answered as the first time, and refused with another content. For the parts that don't look at it themselves.</summary>
		public bool IsReplaying { get; set; }
		private readonly Dictionary<string,(string request,(int,string,string,string,bool,bool) answer)> _dictAnswersByKey=new Dictionary<string,(string,(int,string,string,string,bool,bool))>(StringComparer.Ordinal);

		private (int,string,string,string,bool,bool) AnswerOnce(RecordedRequest recordedRequest) {
			if(!IsReplaying || recordedRequest.Method=="GET") {
				return Answer(recordedRequest);
			}
			string key=recordedRequest.GetHeader("Idempotency-Key");
			string request=recordedRequest.Method+" "+recordedRequest.PathAndQuery+"\n"+recordedRequest.Body;
			(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer;
			if(key!="" && _dictAnswersByKey.TryGetValue(key,out (string request,(int,string,string,string,bool,bool) answer) kept)) {
				answer=kept.request==request ? kept.answer : Problem(422,"idempotency_mismatch","This Idempotency-Key was used for another request.");
				answer.isReplayed=kept.request==request;
			}
			else {
				answer=Answer(recordedRequest);
				if(key!="" && answer.status>=200 && answer.status<300) {
					_dictAnswersByKey[key]=(request,answer);
				}
			}
			if(CountAnswersToLose>0) {
				CountAnswersToLose--;
				answer.isAbort=true;
			}
			return answer;
		}

		private (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest) {
			string path=recordedRequest.PathAndQuery.Split('?')[0];
			string method=recordedRequest.Method;
			if(!path.StartsWith("/api/v1/",StringComparison.Ordinal)) {
				return Problem(404,"not_found","No such path.");
			}
			path=path.Substring("/api/v1".Length);
			if(method=="GET" && path=="/health" && HealthRefuseCode!="") {
				return Problem(403,HealthRefuseCode,"This client is not trusted.");
			}
			if(method=="GET" && path=="/health") {
				SystemHealth systemHealth=new SystemHealth { Status=IsHealthDown ? "Degraded" : "Ok",ServerDateTime=DateTimeOffset.UtcNow };
				systemHealth.Dependencies.Add(new SystemHealthDependenciesItem { Name="database",Status=IsHealthDown ? "Down" : "Ok" });
				systemHealth.Dependencies.Add(new SystemHealthDependenciesItem { Name="fileStore",Status="Ok" });
				return Json(IsHealthDown ? 503 : 200,systemHealth);
			}
			if(method=="POST" && path=="/auth/sessions") {
				return CreateSession(recordedRequest);
			}
			if(method=="POST" && path=="/auth/sessions/Refresh") {
				return RefreshSession(recordedRequest);
			}
			if(method=="GET" && path=="/capabilities" && CapabilitiesWithoutToken!=null && recordedRequest.GetHeader("Authorization")=="") {
				return Json(200,CapabilitiesWithoutToken);
			}
			if(method=="GET" && path=="/programstatus" && ProgramStatus!=null) {
				//As the service: what is not stored is null and not left out.
				return (200,JsonSerializer.Serialize(ProgramStatus,new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never }),"","application/json; charset=utf-8",false,false);
			}
			if(method=="POST" && path=="/computers/Heartbeat" && Heartbeat!=null) {
				return Json(200,Heartbeat);
			}
			//Everything else needs a valid access token, but what a computer says and asks with its certificate alone: its heartbeat, the published release, and one that it refused.
			long sessionNum=GetSessionOfToken(recordedRequest);
			if(sessionNum==0 && !(new[] { "POST /computers/Heartbeat","GET /programrelease","POST /programrelease/Refusals" }.Contains(method+" "+path) && recordedRequest.GetHeader("Authorization")=="")) {
				return Problem(401,"unauthorized","No valid token.");
			}
			if(method=="POST" && path=="/auth/sessions/SignOut") {
				lock(_lock) {
					_hashSetSessionsEnded.Add(sessionNum);
					CountSignOuts++;
				}
				return (204,"","","",false,false);
			}
			if(method=="DELETE" && path.StartsWith("/auth/sessions/",StringComparison.Ordinal)) {
				long sessionNumRevoked=long.Parse(path.Substring("/auth/sessions/".Length),System.Globalization.CultureInfo.InvariantCulture);
				lock(_lock) {
					_hashSetSessionsEnded.Add(sessionNumRevoked);
					CountRevokes++;
				}
				return (204,"","","",false,false);
			}
			if(method=="GET" && path=="/capabilities") {
				return Json(200,MakeCapabilitiesServed());
			}
			//MA-ROUTE-1: what a test gave the server of the other setup lists (FakeSetupListsApi), before the plain resources beside them.
			if(SetupLists!=null && SetupLists.IsPath(path)) {
				return SetupLists.Answer(recordedRequest,method,path);
			}
			//MA-ROUTE-2: the setup lists saved whole, before the plain resources, whose Reorder it answers too.
			if(SetupWholes!=null && SetupWholes.IsPath(path)) {
				return SetupWholes.Answer(recordedRequest,method,path);
			}
			//API-READS, L1: the lists that the program keeps in memory, when a test gave the server them (FakeReferenceDataApi).
			if(ReferenceLists!=null && path=="/referencedata" && method=="GET") {
				return ReferenceLists.Answer(recordedRequest);
			}
			string bodyGone="";
			//PLAIN-READS: a table of which the test gave no rows and no answer of its own is answered from the scratch database that the program is connected to (FakeDatabaseRows).
			if(method=="GET" && Rows?.HasRowsAt(path)!=true && Claims?.HasAnswerAt(method,path)!=true) {
				System.Text.Json.Nodes.JsonObject? jsonObjectOfDatabase=FakeDatabaseRows.AnswerFromProgramDatabase(path,recordedRequest.PathAndQuery.Split('?').Skip(1).SelectMany(x => x.Split('&'))
					.Select(x => x.Split('=')).Where(x => x.Length==2).ToDictionary(x => Uri.UnescapeDataString(x[0]),x => Uri.UnescapeDataString(x[1]),StringComparer.Ordinal));
				if(jsonObjectOfDatabase!=null && jsonObjectOfDatabase["code"]==null) {
					return (200,jsonObjectOfDatabase.ToJsonString(),"","application/json",false,false);
				}
				bodyGone=jsonObjectOfDatabase?.ToJsonString()??"";//the test's own stand-in for the area may have it all the same: the rest of this method is asked first
			}
			//API-ROWS: the plain resources, when a test gave the server some (FakeRowsApi).
			if(Rows!=null && Rows.IsPath(path)) {
				return Rows.Answer(recordedRequest,method,path);
			}
			//API-SET-1: the settings catalog and the speech review assistants (FakeSettingsApi).
			if(path.StartsWith("/settings/",StringComparison.Ordinal) || path=="/speech/reviewassistants") {
				return Settings.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//SCRIBE-1: the rest of the speech part, when a test gave the server it (FakeSpeechApi).
			if(Speech!=null && path.StartsWith("/speech/",StringComparison.Ordinal)) {
				return Speech.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//API-SET-2: the forms due rules (FakeFormsRulesApi).
			if(path.StartsWith("/forms/rules",StringComparison.Ordinal)) {
				return FormsRules.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//CH-AUTO-3: the procedures' attachments, when a test gave the server them (FakeProcedureAttachmentsApi).
			if(ProcedureAttachments!=null && path.StartsWith("/procedurelogs/",StringComparison.Ordinal)) {
				return ProcedureAttachments.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//PAYER-FREQ: the payer's history, when a test gave the server it (FakePayerHistoryApi), before the rest of /workflow/.
			if(PayerHistory!=null && path.StartsWith("/workflow/frequencychecks",StringComparison.Ordinal)) {
				return PayerHistory.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//PREDET-2: the predeterminations, when a test gave the server them (FakePredeterminationsApi), before the rest of /workflow/.
			if(Predeterminations!=null && path.StartsWith("/workflow/predeterminations",StringComparison.Ordinal)) {
				return Predeterminations.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//OS-BILLING: the billing runs (and their Stop), payment plans and program links, when a test gave the server them (FakeBillingChargesApi).
			if(Billing!=null && Billing.IsMine(path)) {
				return Billing.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//SP-STMT: the statements area and aging, when a test gave the server them (FakeStatementsApi), before the rest of /workflow/.
			if(Statements!=null && FakeStatementsApi.IsPath(path)) {
				return Statements.Answer(recordedRequest,method,path);
			}
			//CLAIMS-MOVE: the claims area, when a test gave the server it (FakeClaimsApi).
			if(Claims!=null && FakeClaimsApi.IsPath(path)) {
				string queryClaims=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')) : "";
				FakeAnswer fakeAnswer=Claims.Answer(method,path,recordedRequest.Body,recordedRequest.GetHeader("If-Match"),queryClaims,
					recordedRequest.GetHeader("Idempotency-Key"));
				return (fakeAnswer.Status,fakeAnswer.Body,fakeAnswer.ETag,fakeAnswer.ContentType,false,fakeAnswer.IsAbort);
			}
			if(path.StartsWith("/workflow/",StringComparison.Ordinal)) {
				string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')) : "";
				FakeAnswer fakeAnswer=Workflow.Answer(method,path,query,recordedRequest.Body,recordedRequest.GetHeader("If-Match"));
				return (fakeAnswer.Status,fakeAnswer.Body,fakeAnswer.ETag,fakeAnswer.ContentType,false,false);
			}
			if(path.StartsWith("/maint",StringComparison.Ordinal)) {
				string queryMaint=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')) : "";
				FakeAnswer fakeAnswer=Maintenance.Answer(method,path,queryMaint,recordedRequest.Body,recordedRequest.GetHeader("If-Match"));
				return (fakeAnswer.Status,fakeAnswer.Body,fakeAnswer.ETag,fakeAnswer.ContentType,false,false);
			}
			if(path.StartsWith("/recalls",StringComparison.Ordinal) || path.StartsWith("/recalltypes",StringComparison.Ordinal)) {
				FakeAnswer fakeAnswer=Recalls.Answer(method,path,recordedRequest.Body,recordedRequest.GetHeader("If-Match"));
				return (fakeAnswer.Status,fakeAnswer.Body,fakeAnswer.ETag,fakeAnswer.ContentType,false,false);
			}
			if(path.StartsWith("/frontdesk/",StringComparison.Ordinal)) {
				long userNum;
				lock(_lock) {
					_dictSessionUsers.TryGetValue(sessionNum,out userNum);
				}
				return FrontDesk.Answer(recordedRequest,method,path,userNum);
			}
			if(path.StartsWith("/test/",StringComparison.Ordinal)) {
				return AnswerTest(recordedRequest,method,path);
			}
			//CH-API: the clearinghouse part, when a test gave the server one (FakeClearinghouseApi).
			if(Clearinghouse!=null && path.StartsWith("/clearinghouse/",StringComparison.Ordinal)) {
				return Clearinghouse.Answer(recordedRequest,method,path);
			}
			//API-SET-3: the online scheduling rule sets, when a test gave the server them (FakeSchedulingRulesApi).
			if(SchedulingRules!=null && path.StartsWith("/scheduling/rules",StringComparison.Ordinal)) {
				return SchedulingRules.Answer(recordedRequest,method,path,GetUserNumOfSession(sessionNum));
			}
			//SREL-1: the scheduling releases part, when a test gave the server one (FakeSchedulingApi).
			if(Scheduling!=null && path.StartsWith("/scheduling/",StringComparison.Ordinal)) {
				return Scheduling.Answer(recordedRequest,method,path);
			}
			//OS-EMAIL and OS-OPTOUT: the e-mail area and the chart's opt-outs, when a test gave the server them (FakeEmailApi).
			if(Email!=null && (path.StartsWith("/email",StringComparison.Ordinal)
				|| (path.StartsWith("/patients/",StringComparison.Ordinal) && path.EndsWith("/CommOptOuts",StringComparison.Ordinal))))
			{
				return Email.Answer(recordedRequest,method,path);
			}
			//OS-VENDOR: the program links, when a test gave the server them (FakeProgramLinksApi).
			if(ProgramLinks!=null && (path.StartsWith("/programlinks",StringComparison.Ordinal) || path.StartsWith("/carecredit/",StringComparison.Ordinal)
				|| path.StartsWith("/paysimple/",StringComparison.Ordinal) || path.StartsWith("/transworld/",StringComparison.Ordinal)))
			{
				return ProgramLinks.Answer(recordedRequest,method,path);
			}
			//CRM-1: the communication part, when a test gave the server one (FakeCommApi).
			if(Comm!=null && path.StartsWith("/comm/",StringComparison.Ordinal)) {
				return Comm.Answer(recordedRequest,method,path,sessionNum);
			}
			return bodyGone!="" ? (404,bodyGone,"","application/problem+json",false,false) : Problem(404,"not_found","No such path.");
		}

		private SystemCapabilities MakeCapabilitiesServed() {
			SystemCapabilities systemCapabilities=MakeCapabilities();
			systemCapabilities.TimeZone=TimeZone??"";
			Comm?.AddToCapabilities(systemCapabilities);
			if(Clearinghouse!=null) {
				systemCapabilities.Parts.Add(Clearinghouse.MakeServedPart());
			}
			if(Email!=null) {
				systemCapabilities.Parts.Add(FakeEmailApi.MakePart());
			}
			if(Scheduling!=null) {
				systemCapabilities.Parts.Add(Scheduling.MakeServedPart());
			}
			if(FrontDesk.IsServed) {
				systemCapabilities.Parts.Add(FakeFrontDesk.MakePart());
			}
			lock(_lock) {
				systemCapabilities.Parts.AddRange(ListPartsExtra);
			}
			Settings.AddToCapabilities(systemCapabilities);
			FormsRules.AddToCapabilities(systemCapabilities);
			SchedulingRules?.AddToCapabilities(systemCapabilities);
			Predeterminations?.AddToCapabilities(systemCapabilities);
			PayerHistory?.AddToCapabilities(systemCapabilities);
			ProcedureAttachments?.AddToCapabilities(systemCapabilities);
			Billing?.AddToCapabilities(systemCapabilities);
			ProgramLinks?.AddToCapabilities(systemCapabilities);
			if(Statements!=null) {
				systemCapabilities.Parts.Add(FakeStatementsApi.MakePart());
				systemCapabilities.Parts.Add(FakeStatementsApi.MakeMergePart());
			}
			if(Claims!=null) {
				systemCapabilities.Parts.Add(FakeClaimsApi.MakePart());
			}
			Speech?.AddToCapabilities(systemCapabilities);
			return systemCapabilities;
		}

		public static SystemCapabilities MakeCapabilities() {
			SystemCapabilities systemCapabilities=new SystemCapabilities {
				Implementation="Example API",
				Version="0.1-test",
				ApiVersion="1.0",
				TimeZone="America/Los_Angeles",
				SchemaVersion="26.2",
			};
			SystemPart systemPartSystem=new SystemPart { Name="system",Enabled=true };
			systemPartSystem.Resources.Add(new SystemPartResourcesItem { Path="/health",Since="1.0",Operations=new List<string> { "getHealth" } });
			systemPartSystem.Resources.Add(new SystemPartResourcesItem { Path="/capabilities",Since="1.0",Operations=new List<string> { "getCapabilities" } });
			SystemPart systemPartAuth=new SystemPart { Name="auth",Enabled=true };
			systemPartAuth.Resources.Add(new SystemPartResourcesItem { Path="/auth/sessions",Since="1.0",
				Operations=new List<string> { "createAuthSession","refreshAuthSession","signOutAuthSession","revokeAuthSession" } });
			SystemPart systemPartCore=new SystemPart { Name="core",Enabled=false };
			systemPartCore.Resources.Add(new SystemPartResourcesItem { Path="/appointments",Since="1.0",Operations=new List<string> { "getAppointment" } });
			systemCapabilities.Parts.Add(systemPartSystem);
			systemCapabilities.Parts.Add(systemPartAuth);
			systemCapabilities.Parts.Add(systemPartCore);
			return systemCapabilities;
		}

		private (int,string,string,string,bool,bool) CreateSession(RecordedRequest recordedRequest) {
			if(CreateDelayMs>0) {
				Thread.Sleep(CreateDelayMs);
			}
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			lock(_lock) {
				if(idempotencyKey!="" && _dictIdempotent.TryGetValue("sessions:"+idempotencyKey,out (int status,string body,string eTag) replay)) {
					return (replay.status,replay.body,replay.eTag,"application/json",true,false);
				}
			}
			if(LockedSeconds>0) {
				recordedRequest.DictHeadersAnswer["Retry-After"]=LockedSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
				return Problem(423,"locked_out","The user is locked out.");
			}
			if(RefuseSessionsCode!="") {
				return Problem(403,RefuseSessionsCode,"This client may not open staff sessions.");
			}
			CreateAuthSessionRequest? createAuthSessionRequest=JsonSerializer.Deserialize<CreateAuthSessionRequest>(recordedRequest.Body,ApiJson.Options);
			if(createAuthSessionRequest==null || createAuthSessionRequest.Method!="Client" || createAuthSessionRequest.UserNum==null) {
				return Problem(400,"validation_failed","Method Client and a UserNum are required.");
			}
			lock(_lock) {
				_sessionNumLast++;
				_dictSessionUsers[_sessionNumLast]=createAuthSessionRequest.UserNum.Value;
				AuthSessionIssued authSessionIssued=Issue(_sessionNumLast,createAuthSessionRequest.UserNum.Value);
				if(createAuthSessionRequest.WithCapabilities==true && IsCapabilitiesIssued) {
					authSessionIssued.Capabilities=MakeCapabilitiesServed();
				}
				string body=JsonSerializer.Serialize(authSessionIssued,ApiJson.Options);
				if(idempotencyKey!="") {
					_dictIdempotent["sessions:"+idempotencyKey]=(201,body,"\"s1\"");
				}
				return (201,body,"\"s1\"","application/json",false,false);
			}
		}

		private AuthSessionIssued Issue(long sessionNum,long userNum) {
			string accessToken="at-"+Guid.NewGuid().ToString("N");
			string refreshToken="rt-"+Guid.NewGuid().ToString("N");
			_dictAccessTokens[accessToken]=sessionNum;
			_dictRefreshTokens[refreshToken]=sessionNum;
			DateTimeOffset now=DateTimeOffset.UtcNow;
			if(!_dictSessionExpires.TryGetValue(sessionNum,out DateTimeOffset dateTimeExpires)) {
				dateTimeExpires=now.AddHours(12);
				_dictSessionExpires[sessionNum]=dateTimeExpires;
			}
			return new AuthSessionIssued {
				SessionNum=sessionNum,
				Kind="Staff",
				ClientNum=1,
				UserNum=userNum,
				DateTimeStart=now,
				ExpiresAt=dateTimeExpires,
				IdleTimeout=SessionIdleTimeout,
				State="Active",
				AccessToken=accessToken,
				AccessTokenExpiresAt=now+AccessTokenLifetime,
				TokenType="Bearer",
				RefreshToken=refreshToken,
			};
		}

		private (int,string,string,string,bool,bool) RefreshSession(RecordedRequest recordedRequest) {
			if(RefreshDelayMs>0) {
				Thread.Sleep(RefreshDelayMs);
			}
			RefreshAuthSessionRequest? refreshAuthSessionRequest=JsonSerializer.Deserialize<RefreshAuthSessionRequest>(recordedRequest.Body,ApiJson.Options);
			string refreshToken=refreshAuthSessionRequest?.RefreshToken??"";
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			lock(_lock) {
				CountRefreshes++;
				if(idempotencyKey!="" && _dictIdempotent.TryGetValue("refresh:"+idempotencyKey,out (int status,string body,string eTag) replay)) {
					return (replay.status,replay.body,replay.eTag,"application/json",true,false);
				}
				if(_hashSetRefreshUsed.Contains(refreshToken) && _dictRefreshTokens.TryGetValue(refreshToken,out long sessionNumReused)) {
					//A refresh token used twice ends the whole session (the specification's refreshAuthSession).
					_hashSetSessionsEnded.Add(sessionNumReused);
					return Problem(401,"refresh_reused","The refresh token was already used.");
				}
				if(!_dictRefreshTokens.TryGetValue(refreshToken,out long sessionNum) || _hashSetSessionsEnded.Contains(sessionNum)) {
					return RefuseRefresh(sessionNum);
				}
				_hashSetRefreshUsed.Add(refreshToken);
				AuthSessionIssued authSessionIssued=Issue(sessionNum,1);
				string body=JsonSerializer.Serialize(authSessionIssued,ApiJson.Options);
				if(idempotencyKey!="") {
					_dictIdempotent["refresh:"+idempotencyKey]=(200,body,"");
				}
				return (200,body,"","application/json",false,false);
			}
		}

		///<summary>API-SESSION-END: a refused refresh, as AuthRefreshRefused (specification b258ec8): RefreshRefusalCode when set; session_ended with
		///the session's EndedReason when it ended with one; else session_ended alone. Under _lock.</summary>
		private (int,string,string,string,bool,bool) RefuseRefresh(long sessionNum) {
			if(RefreshRefusalCode!="") {
				return Problem(401,RefreshRefusalCode,"The refresh token was refused.");
			}
			if(!_dictEndedReasons.TryGetValue(sessionNum,out string? endedReason)) {
				return Problem(401,"session_ended","The session has ended.");
			}
			AuthRefreshRefused authRefreshRefused=new AuthRefreshRefused { Type="https://api.example.com/problems/session_ended",
				Title="The session has ended; sign in again",Status=401,Code="session_ended",Instance="req-401",EndedReason=endedReason };
			return (401,JsonSerializer.Serialize(authRefreshRefused,ApiJson.Options),"","application/problem+json",false,false);
		}

		///<summary>The session of the request's bearer token, or 0 when it has none, an unknown one, a rejected one or one of an ended session.</summary>
		private long GetSessionOfToken(RecordedRequest recordedRequest) {
			string authorization=recordedRequest.GetHeader("Authorization");
			if(!authorization.StartsWith("Bearer ",StringComparison.Ordinal)) {
				return 0;
			}
			string token=authorization.Substring("Bearer ".Length);
			lock(_lock) {
				if(!_dictAccessTokens.TryGetValue(token,out long sessionNum) || _hashSetSessionsEnded.Contains(sessionNum)) {
					return 0;
				}
				return sessionNum;
			}
		}

		private (int,string,string,string,bool,bool) AnswerTest(RecordedRequest recordedRequest,string method,string path) {
			if(path=="/test/forbidden") {
				return Problem(403,"not_granted","Not permitted.");
			}
			if(path=="/test/problem") {
				return ProblemWithInstance(422,"plan_changed","The plan changed.","req-7f3a9c");
			}
			if(path=="/test/notjson") {
				return (200,"<html></html>","","text/html",false,false);
			}
			if(method=="POST" && path=="/test/items") {
				string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
				lock(_lock) {
					if(idempotencyKey!="" && _dictIdempotent.TryGetValue("items:"+idempotencyKey,out (int status,string body,string eTag) replay)) {
						return (replay.status,replay.body,replay.eTag,"application/json",true,false);
					}
					CountItemsCreated++;
					long itemNum=CountItemsCreated;
					_dictItemVersions[itemNum]=1;
					string body=JsonSerializer.Serialize(new TestItem { ItemNum=itemNum,Name="Example item" },ApiJson.Options);
					_dictIdempotent["items:"+idempotencyKey]=(201,body,"\"v1\"");
					if(IsNextCreateAnswerLost) {
						IsNextCreateAnswerLost=false;
						return (0,"","","",false,true);
					}
					return (201,body,"\"v1\"","application/json",false,false);
				}
			}
			if(path.StartsWith("/test/items/",StringComparison.Ordinal)) {
				long itemNum=long.Parse(path.Substring("/test/items/".Length),System.Globalization.CultureInfo.InvariantCulture);
				lock(_lock) {
					if(!_dictItemVersions.TryGetValue(itemNum,out int version)) {
						_dictItemVersions[itemNum]=version=1;
					}
					string eTag="\"v"+version+"\"";
					if(method=="GET") {
						return (200,JsonSerializer.Serialize(new TestItem { ItemNum=itemNum,Name="Example item" },ApiJson.Options),eTag,"application/json",false,false);
					}
					if(method=="DELETE") {
						return (204,"","","",false,false);
					}
					if(method=="PUT") {
						if(recordedRequest.GetHeader("If-Match")!=eTag) {
							return ProblemWithInstance(412,"precondition_failed","The item changed since it was read.","req-412");
						}
						version++;
						_dictItemVersions[itemNum]=version;
						return (200,recordedRequest.Body,"\"v"+version+"\"","application/json",false,false);
					}
				}
			}
			return Problem(404,"not_found","No such test path.");
		}

		public string GetItemETag(long itemNum) {
			lock(_lock) {
				return "\"v"+(_dictItemVersions.TryGetValue(itemNum,out int version) ? version : 1)+"\"";
			}
		}

		///<summary>All items at their first version again.</summary>
		public void ResetItems() {
			lock(_lock) {
				_dictItemVersions.Clear();
			}
		}

		///<summary>Changes the item behind the program's back, as another computer would.</summary>
		public void ChangeItemElsewhere(long itemNum) {
			lock(_lock) {
				_dictItemVersions[itemNum]=(_dictItemVersions.TryGetValue(itemNum,out int version) ? version : 1)+1;
			}
		}

		internal static (int,string,string,string,bool,bool) Json(int status,object value) {
			return (status,JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options),"","application/json; charset=utf-8",false,false);
		}

		internal static (int,string,string,string,bool,bool) Problem(int status,string code,string title) {
			return ProblemWithInstance(status,code,title,"req-"+status);
		}

		///<summary>What a test does in the program while a request is on its way, on the server's thread, which is one of the pool's. Security.CurUser is the thread's own where one was ever set there, so a
		///test long before could leave its user on it, and the program would refuse to save as somebody else: from here on it is the program's.</summary>
		internal static void RunInTheProgram(Action? action) {
			if(action==null) {
				return;
			}
			ForgetUserOfThread();
			action();
		}

		///<summary>Security.CurUser is the program's on this thread again.</summary>
		internal static void ForgetUserOfThread() {
			typeof(OpenPmsDentalBusiness.Security).GetField("_curUserT",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.SetValue(null,null);
		}

		///<summary>For a refusal whose detail staff are to see.</summary>
		internal static (int,string,string,string,bool,bool) ProblemWithDetail(int status,string code,string title,string detail) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-"+status,Detail=detail };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}

		private static (int,string,string,string,bool,bool) ProblemWithInstance(int status,string code,string title,string instance) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance=instance,
				Detail="Synthetic detail that must never reach the log." };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}

		///<summary>Stops the server, as an API that goes away.</summary>
		public void Stop() {
			if(_isStopped) {
				return;
			}
			_isStopped=true;
			Events?.EndAll();//API-EVENTS: the open streams end, so stopping does not wait for them
			System.Threading.Tasks.Task.Run(() => _webApplication.StopAsync()).GetAwaiter().GetResult();//on the pool, as the start
		}

		public void Dispose() {
			Stop();
			((IDisposable)_webApplication).Dispose();
		}
	}

	///<summary>The test resource's object.</summary>
	public sealed class TestItem {
		[System.Text.Json.Serialization.JsonPropertyName("ItemNum")]
		public long ItemNum { get; set; }
		[System.Text.Json.Serialization.JsonPropertyName("Name")]
		public string Name { get; set; }="";
	}

	///<summary>The test resource's operations, as the generated table would describe them.</summary>
	public static class TestOperations {
		public static readonly ApiOperation GetItem=new ApiOperation("getTestItem","GET","/test/items/{ItemNum}","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(TestItem));
		public static readonly ApiOperation UpdateItem=new ApiOperation("updateTestItem","PUT","/test/items/{ItemNum}","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:true,permission:"",typeRequest:typeof(TestItem),typeResponse:typeof(TestItem));
		public static readonly ApiOperation CreateItem=new ApiOperation("createTestItem","POST","/test/items","1.0",needsToken:true,
			takesIdempotencyKey:true,requiresIfMatch:false,permission:"",typeRequest:typeof(TestItem),typeResponse:typeof(TestItem));
		///<summary>CreateItem, as one that is never sent a second time by itself.</summary>
		public static readonly ApiOperation CreateItemOnce=new ApiOperation("createTestItemOnce","POST","/test/items","1.0",needsToken:true,
			takesIdempotencyKey:true,requiresIfMatch:false,permission:"",typeRequest:typeof(TestItem),typeResponse:typeof(TestItem),isNeverRepeated:true);
		public static readonly ApiOperation GetForbidden=new ApiOperation("getTestForbidden","GET","/test/forbidden","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"Setup",typeRequest:null,typeResponse:typeof(TestItem));
		public static readonly ApiOperation GetProblem=new ApiOperation("getTestProblem","GET","/test/problem","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(TestItem));
		public static readonly ApiOperation GetNotJson=new ApiOperation("getTestNotJson","GET","/test/notjson","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(TestItem));
	}
}
