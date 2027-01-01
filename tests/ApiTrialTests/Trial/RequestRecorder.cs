// Stands between the program's API client and the network on the routed side. It checks the trial's mark on every answer, keeps the request IDs for the service's log, and
// sends each save of an action again (docs/specs/api-trial.md, 4.7): with the same Idempotency-Key, and with an ETag that has gone old.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests {
	///<summary>One request in time, in milliseconds since the moment that was asked from.</summary>
	public sealed class SentTime {
		public string Operation { get; set; }="";
		///<summary>0: no answer.</summary>
		public int Status { get; set; }
		public double MsStart { get; set; }
		public double MsEnd { get; set; }
		///<summary>The window's own thread sent it and took no click until the answer was there.</summary>
		public bool IsWindowWaiting { get; set; }
		///<summary>What the program asks for by itself, whatever is clicked.</summary>
		public bool IsByItself { get; set; }
		///<summary>Of one that the window waits for: the program's methods that asked, the innermost first.</summary>
		public string Way { get; set; }="";
		///<summary>Where the service's time went (its header Server-Timing), and the size of the answer as it was sent; -1: not told.</summary>
		public string ServerTiming { get; set; }="";
		public long Bytes { get; set; }=-1;
	}

	public sealed class RequestRecorder:DelegatingHandler {
		///<summary>On every answer of a service in trial, read from its database's mark; no other service has it.</summary>
		public const string HEADER_MARK="openpms-trial";
		///<summary>On every answer of a service in trial: how many other requests, and works that go on after an answer, have not ended.</summary>
		public const string HEADER_WAITING="openpms-trial-waiting";
		private const string HEADER_IDEMPOTENCY_KEY="Idempotency-Key";
		private const string HEADER_IF_MATCH="If-Match";
		private const string HEADER_ETAG="ETag";
		private const string HEADER_AUTHORIZATION="Authorization";
		public const string HEADER_REQUEST_ID="X-Request-Id";
		private const string HEADER_REPLAYED="Idempotent-Replayed";
		///<summary>Opens and closes the session of a person who signs: anybody may, and each is another one.</summary>
		private const string OPERATION_SIGN_OUT="signOutAuthSession";
		private static readonly string[] _arrayOperationsOfSessions=new[] { "createAuthSession",OPERATION_SIGN_OUT };
		private readonly string _mark;
		private readonly string _pathBase;
		private readonly object _lock=new object();
		private readonly List<Exchange> _listExchanges=new List<Exchange>();
		///<summary>Of the requests that another person signed: they are sent again before that person's session is closed (SendSignedAgain).</summary>
		private readonly List<string> _listProblemsSigned=new List<string>();
		private string _refusal="";
		private string _nameMeeting="";
		private bool _isFirstOfMeeting;
		private string[] _arrayMeetAt=new string[0];
		private int _waitAfterMeetingMs;
		private IEnumerable<string>? _authorizationLast;
		///<summary>False between two actions: a sign-in's requests are no action's.</summary>
		public bool IsRecording { get; set; }=true;
		///<summary>The requests that read are marked as a reread: somebody sees the same thing again, which is no opening (the specification's parameter Openpms-Background).</summary>
		public bool IsReread { get; set; }
		///<summary>While times are measured: of each request only its answer's headers are noted, so that the recorder adds nothing to the time. No refusals are tried and no answer is read here.</summary>
		public bool IsTimesOnly { get; set; }
		///<summary>What the program sends beside the save of an action, with the right it needs, which is not the action's: None for everybody. A chart that is opened gets the name of its
		///image folder, who signs now is logged for whoever has the window open (the specification: any staff user may call it), the user's own choice of a view is remembered, and the Images module takes up the files it finds in the
		///patient's folder when it opens. A patient field and an eForm's answers are saved for any staff user; to read them, and so to reach them, a module's permission is needed.
		///This computer's own row is made and kept by whatever reads it first, and the specification asks no right for it.</summary>
		private static readonly Dictionary<string,EnumPermType> _dictOperationsBeside=new Dictionary<string,EnumPermType>(StringComparer.Ordinal) {
			["ensurePatientImageFolder"]=EnumPermType.None,
			["logSignerChange"]=EnumPermType.None,
			["setUserApptView"]=EnumPermType.None,
			["updatePatField"]=EnumPermType.None,
			["deletePatField"]=EnumPermType.None,
			["importPatientForm"]=EnumPermType.None,
			["adoptPatientFiles"]=EnumPermType.ImagingModule,
			["createComputerPref"]=EnumPermType.None,
			["updateComputerPref"]=EnumPermType.None,
			["recordComputerHeartbeat"]=EnumPermType.None,
			["markTaskRead"]=EnumPermType.None,
			["createSigMessage"]=EnumPermType.None,
			["ackSigMessages"]=EnumPermType.None,
			["ensureProgramLinks"]=EnumPermType.None,
		};
		///<summary>What the specification says of an answer to a request that is sent again: this field then has a value of now.</summary>
		private static readonly Dictionary<string,string> _dictFieldsOfNow=new Dictionary<string,string>(StringComparer.Ordinal) {
			["uploadDocumentFile"]="DocNum",//the document that has the file already, when the call is a repeated one
			["fileCapture"]="IsRepeated",//the capture had been saved before
			["addCaptureOriginal"]="IsRepeated",//the original had been added before
		};
		///<summary>Answered with the claim or payment as it is read then, and marked as answered before; the window's own later saves have changed it since. So the answer must
		///be marked, and of the same ones (these fields).</summary>
		private static readonly Dictionary<string,string[]> _dictReadAgain=new Dictionary<string,string[]>(StringComparer.Ordinal) {
			["receiveClaimPayment"]=new[] { "ClaimNum" },
			["splitClaim"]=new[] { "Claim.ClaimNum","NewClaim.ClaimNum" },
			["splitEraClaim"]=new[] { "Claim.ClaimNum","NewClaim.ClaimNum" },
			["createClaimPaymentBatch"]=new[] { "ClaimPaymentNum" },
			["beginLegacyClaimSend"]=new[] { "LegacySendNum" },
		};
		///<summary>These keep the key themselves, with what they began, and the specification promises no mark.</summary>
		private static readonly string[] _arrayReadAgainUnmarked=new[] { "beginLegacyClaimSend" };
		///<summary>What makes one of the rows above, and what deletes it: sent again after the action itself has deleted the row, it finds none.</summary>
		private static readonly Dictionary<string,string> _dictDeletedBy=new Dictionary<string,string>(StringComparer.Ordinal) {
			["createClaimPaymentBatch"]="deleteClaimPayment",
		};

		private sealed class Exchange {
			public HttpMethod Method=HttpMethod.Get;
			public Uri Uri=new Uri("https://localhost/");
			public List<KeyValuePair<string,IEnumerable<string>>> ListHeaders=new List<KeyValuePair<string,IEnumerable<string>>>();
			public List<KeyValuePair<string,IEnumerable<string>>> ListContentHeaders=new List<KeyValuePair<string,IEnumerable<string>>>();
			public byte[]? ArrayBody;
			public HttpStatusCode Status;
			public string RequestId="";
			public string OperationId="";
			///<summary>Of a save: which part of the program sent it (WhoSends).</summary>
			public string Way="";
			public string Answer="";
			///<summary>As it came over the network, and as it is read: the same when it is not compressed.</summary>
			public long BytesSent;
			public long BytesRead;
			///<summary>Where the service's time went, as it says; "" when it does not, or when the answer came from memory (KeepAnswers).</summary>
			public string ServerTiming="";
			public bool IsKept;
			public string ETag="";
			///<summary>The answer says that the request was sent before.</summary>
			public bool IsReplayed;

			public bool IsSuccess => (int)Status>=200 && (int)Status<300;

			///<summary>Somebody else signs with it, whose own session it names.</summary>
			public bool IsSigned => ListHeaders.Any(x => IsSigner(x.Key));

			public bool Has(string header) {
				return ListHeaders.Any(x => string.Equals(x.Key,header,StringComparison.OrdinalIgnoreCase));
			}

			public static bool IsSigner(string header) {
				return string.Equals(header,ApiTransport.HeaderSigner,StringComparison.OrdinalIgnoreCase) || string.Equals(header,ApiTransport.HeaderSigner2,StringComparison.OrdinalIgnoreCase);
			}
		}

		///<summary>mark: database B's, which is another one than A's. pathBase: the path of the API before an operation's own, "/api/v1".</summary>
		public RequestRecorder(string mark,string pathBase,HttpMessageHandler httpMessageHandler):base(httpMessageHandler) {
			_mark=mark;
			_pathBase=pathBase;
		}

		#region What is sent
		protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
			Interlocked.Increment(ref _countSent);
			Interlocked.Increment(ref _countWaiting);
			SentNow sentNow=NoteSent(httpRequestMessage,isWaiting:SynchronizationContext.Current is System.Windows.Forms.WindowsFormsSynchronizationContext
				|| SynchronizationContext.Current is System.Windows.Threading.DispatcherSynchronizationContext);
			try {
				HttpResponseMessage httpResponseMessage=SendRecorded(httpRequestMessage,cancellationToken);
				sentNow.NoteAnswer(httpResponseMessage);
				return httpResponseMessage;
			}
			finally {
				Volatile.Write(ref sentNow.TimestampEnd,Stopwatch.GetTimestamp());
				Interlocked.Decrement(ref _countWaiting);
			}
		}

		private sealed class SentNow {
			public string Method="";
			public string Path="";
			public int Status;
			public long TimestampStart;
			public long TimestampEnd;
			public bool IsWaiting;
			public string Way="";
			public string ServerTiming="";
			public long Bytes=-1;

			public void NoteAnswer(HttpResponseMessage httpResponseMessage) {
				ServerTiming=GetHeader(httpResponseMessage,ApiAnswerSays.HEADER_SERVER_TIMING);
				Bytes=httpResponseMessage.Content.Headers.ContentLength??-1;
				Status=(int)httpResponseMessage.StatusCode;
			}
		}

		///<summary>What the program sends at intervals or once at its start for itself.</summary>
		private static readonly string[] _arrayOperationsByThemselves=new[] { "getProgramStatus","recordComputerHeartbeat","streamEvents" };
		///<summary>Of the way that stands in SentTime.Way.</summary>
		private const int FRAMES_TOLD=12;

		///<summary>Without the classes that every request goes through.</summary>
		private static string DescribeWay() {
			return string.Join(" < ",new StackTrace(false).GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType!=null).Select(x => {
				Type type=x!.DeclaringType!;
				while(type.DeclaringType!=null) {//a lambda: whose it is
					type=type.DeclaringType;
				}
				return (type.Namespace??"")+"|"+type.Name+"."+x.Name;
			}).Where(x => x.StartsWith("OpenPmsDental",StringComparison.Ordinal) && !x.StartsWith("OpenPmsDentalBusiness.Api|Api",StringComparison.Ordinal) && !x.Contains("|SetupListCalls.",StringComparison.Ordinal)
				&& !x.StartsWith("OpenPmsDentalBusiness.Api.Rows|ApiRow",StringComparison.Ordinal)).Take(FRAMES_TOLD).Select(x => x.Split('|')[1]));
		}

		private readonly List<SentNow> _listSentNow=new List<SentNow>();

		///<param name="isWaiting">The window's own thread sends it and stands still until the answer is there.</param>
		private SentNow NoteSent(HttpRequestMessage httpRequestMessage,bool isWaiting) {
			SentNow sentNow=new SentNow { Method=httpRequestMessage.Method.Method,Path=httpRequestMessage.RequestUri!.AbsolutePath,TimestampStart=Stopwatch.GetTimestamp(),IsWaiting=isWaiting,
				Way=isWaiting && IsTimesOnly ? DescribeWay() : "" };
			lock(_lock) {
				_listSentNow.Add(sentNow);
			}
			return sentNow;
		}

		///<summary>Each request that was sent since that moment (Stopwatch.GetTimestamp) and since Clear, whatever is recorded. One without an answer yet ends now.</summary>
		public List<SentTime> GetTimes(long timestampFrom) {
			List<SentNow> listSentNow;
			lock(_lock) {
				listSentNow=_listSentNow.Where(x => x.TimestampStart>=timestampFrom).ToList();
			}
			return listSentNow.Select(x => {
				string operationId=FindOperationId(x.Method,x.Path);
				long timestampEnd=Volatile.Read(ref x.TimestampEnd);
				return new SentTime { Operation=operationId=="" ? x.Method+" "+x.Path : operationId,Status=x.Status,IsWindowWaiting=x.IsWaiting,IsByItself=_arrayOperationsByThemselves.Contains(operationId),Way=x.Way,ServerTiming=x.ServerTiming,Bytes=x.Bytes,
					MsStart=Stopwatch.GetElapsedTime(timestampFrom,x.TimestampStart).TotalMilliseconds,
					MsEnd=Stopwatch.GetElapsedTime(timestampFrom,timestampEnd==0 ? Stopwatch.GetTimestamp() : timestampEnd).TotalMilliseconds };
			}).ToList();
		}

		private HttpResponseMessage SendRecorded(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
			if(IsTimesOnly) {
				return NoteTimes(httpRequestMessage,base.Send(httpRequestMessage,cancellationToken));
			}
			Exchange exchange=Read(httpRequestMessage);
			SendRefused(exchange);
			SendSignedAgain(exchange);
			WaitForTheOther(exchange);
			WaitBetween(exchange);
			HttpResponseMessage? httpResponseMessageUncut=SaveBreaker.CutWhenArmed(FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath),x => base.Send(httpRequestMessage,x),cancellationToken);
			try {
				HttpResponseMessage httpResponseMessage=Keep(exchange,httpResponseMessageUncut??GetKept(exchange)??SendTogether(exchange)??base.Send(httpRequestMessage,cancellationToken));
				SaveBreaker.NoteEnd(null);
				return httpResponseMessage;
			}
			catch(Exception ex) when(SaveBreaker.NoteEnd(ex)) {
				throw;
			}
		}

		private int _countSent;
		private int _countWaiting;
		///<summary>Since the start, whatever is recorded.</summary>
		public int CountSent => Volatile.Read(ref _countSent);
		///<summary>Whether an answer has still to come.</summary>
		public bool IsWaiting => Volatile.Read(ref _countWaiting)>0;

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
			Interlocked.Increment(ref _countSent);
			Interlocked.Increment(ref _countWaiting);
			SentNow sentNow=NoteSent(httpRequestMessage,isWaiting:false);
			try {
				HttpResponseMessage httpResponseMessage=await SendRecordedAsync(httpRequestMessage,cancellationToken).ConfigureAwait(false);
				sentNow.NoteAnswer(httpResponseMessage);
				return httpResponseMessage;
			}
			finally {
				Volatile.Write(ref sentNow.TimestampEnd,Stopwatch.GetTimestamp());
				Interlocked.Decrement(ref _countWaiting);
			}
		}

		private async Task<HttpResponseMessage> SendRecordedAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
			if(IsTimesOnly) {
				return NoteTimes(httpRequestMessage,await base.SendAsync(httpRequestMessage,cancellationToken).ConfigureAwait(false));
			}
			Exchange exchange=Read(httpRequestMessage);
			SendRefused(exchange);
			SendSignedAgain(exchange);
			WaitForTheOther(exchange);
			WaitBetween(exchange);
			HttpResponseMessage? httpResponseMessageUncut=SaveBreaker.CutWhenArmed(FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath),x => base.SendAsync(httpRequestMessage,x).GetAwaiter().GetResult(),cancellationToken);
			try {
				HttpResponseMessage httpResponseMessage=Keep(exchange,httpResponseMessageUncut??GetKept(exchange)??SendTogether(exchange)??await base.SendAsync(httpRequestMessage,cancellationToken).ConfigureAwait(false));
				SaveBreaker.NoteEnd(null);
				return httpResponseMessage;
			}
			catch(Exception ex) when(SaveBreaker.NoteEnd(ex)) {
				throw;
			}
		}

		///<summary>Two people at once (TrialRun.Rounds): the first save of each goes out in the same moment. name: the same for both; "" for as it comes. isFirst: which of the two this one is.</summary>
		///meetAt: at these operations only; none for any. After the name may stand "~" and how many milliseconds the first one goes later; below 0: the second one.
		public void MeetTheOther(string name,bool isFirst,params string[] meetAt) {
			string[] arrayParts=name.Split('~');
			_nameMeeting=arrayParts[0];
			_isFirstOfMeeting=isFirst;
			_arrayMeetAt=meetAt;
			int laterMs=arrayParts.Length>1 ? int.Parse(arrayParts[1],System.Globalization.CultureInfo.InvariantCulture) : 0;
			_waitAfterMeetingMs=Math.Max(0,isFirst ? laterMs : -laterMs);
		}

		///<summary>For a few seconds only: the other one may have been told in its window that it cannot save.</summary>
		private void WaitForTheOther(Exchange exchange) {
			if(_nameMeeting=="" || !exchange.Has(HEADER_IDEMPOTENCY_KEY) && !exchange.Has(HEADER_IF_MATCH)) {
				return;
			}
			string operationId=FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath);
			if(_dictOperationsBeside.ContainsKey(operationId) || _arrayOperationsOfSessions.Contains(operationId) || (_arrayMeetAt.Length>0 && !_arrayMeetAt.Contains(operationId))) {
				return;
			}
			using EventWaitHandle eventMine=new EventWaitHandle(false,EventResetMode.ManualReset,_nameMeeting+(_isFirstOfMeeting ? "-1" : "-2"));
			using EventWaitHandle eventOther=new EventWaitHandle(false,EventResetMode.ManualReset,_nameMeeting+(_isFirstOfMeeting ? "-2" : "-1"));
			_nameMeeting="";
			eventMine.Set();
			HasMet=eventOther.WaitOne(TimeSpan.FromSeconds(8));
			if(HasMet) {
				Thread.Sleep(20+_waitAfterMeetingMs);//the other one has not left its own wait yet, and closes the last handle with it
			}
		}

		private SaveBetweenTwo? _between;

		///<summary>TrialRace.SavedBefore. name: the same for both; "" for a side without a service, where nobody waits.</summary>
		public void SaveBetween(string name,bool isFirst,string operationIdSave,string operationIdBefore,int timesAsked) {
			_nameMeeting="";
			_between?.Dispose();
			_between=name=="" ? null : new SaveBetweenTwo(name,isFirst,operationIdSave,operationIdBefore,timesAsked);
		}

		private void WaitBetween(Exchange exchange) {
			_between?.Wait(FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath));
		}

		///<summary>"" when the first one's save stood where the pair wants it, else why it did not; also "" for every other action.</summary>
		public string EndBetween() {
			string notMet=_between?.NotMet??"";
			_between?.Dispose();
			_between=null;
			return notMet;
		}

		///<summary>Whether both sent their first save at the same moment.</summary>
		public bool HasMet { get; private set; }

		private Exchange Read(HttpRequestMessage httpRequestMessage) {
			lock(_lock) {
				if(_refusal!="") {
					throw new TrialRefusedException(_refusal);//nothing more is sent to it
				}
			}
			if(IsReread && httpRequestMessage.Method==HttpMethod.Get && !httpRequestMessage.Headers.Contains(ApiTransport.HeaderBackground)) {
				httpRequestMessage.Headers.TryAddWithoutValidation(ApiTransport.HeaderBackground,"reread");
			}
			Exchange exchange=new Exchange { Method=httpRequestMessage.Method,Uri=httpRequestMessage.RequestUri!,ListHeaders=httpRequestMessage.Headers.ToList() };
			if(IsRecording && exchange.Method!=HttpMethod.Get) {
				exchange.Way=WhoSends.GetWay(new System.Diagnostics.StackTrace(false));
			}
			if(exchange.Has(HEADER_AUTHORIZATION)) {
				_authorizationLast=exchange.ListHeaders.First(x => string.Equals(x.Key,HEADER_AUTHORIZATION,StringComparison.OrdinalIgnoreCase)).Value;
			}
			if(httpRequestMessage.Content!=null) {
				using MemoryStream memoryStream=new MemoryStream();
				using HttpContent httpContent=httpRequestMessage.Content;//the copy takes its place, and a file it is read from would stay open
				httpContent.CopyTo(memoryStream,null,CancellationToken.None);
				exchange.ArrayBody=memoryStream.ToArray();
				exchange.ListContentHeaders=httpContent.Headers.ToList();
				httpRequestMessage.Content=MakeContent(exchange.ArrayBody,exchange.ListContentHeaders);//a file's stream can be read only once
			}
			return exchange;
		}

		private HttpResponseMessage NoteTimes(HttpRequestMessage httpRequestMessage,HttpResponseMessage httpResponseMessage) {
			Exchange exchange=new Exchange { Method=httpRequestMessage.Method,Uri=httpRequestMessage.RequestUri!,Status=httpResponseMessage.StatusCode };
			CheckMark(exchange,httpResponseMessage);
			exchange.RequestId=GetHeader(httpResponseMessage,HEADER_REQUEST_ID);
			exchange.ServerTiming=GetHeader(httpResponseMessage,ApiAnswerSays.HEADER_SERVER_TIMING);
			lock(_lock) {
				_listExchanges.Add(exchange);
			}
			return httpResponseMessage;
		}

		private HttpResponseMessage Keep(Exchange exchange,HttpResponseMessage httpResponseMessage) {
			CheckMark(exchange,httpResponseMessage);
			exchange.OperationId=FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath);
			SetAnswer(exchange,httpResponseMessage);
			_between?.SetAnswered(exchange.OperationId,exchange.IsSuccess);
			if(exchange.Way!="") {
				WhoSends.Note(exchange.OperationId,(int)exchange.Status,exchange.ArrayBody,exchange.Way,SideHost.NameRunning);
			}
			lock(_lock) {
				if(IsRecording) {
					_listExchanges.Add(exchange);
				}
			}
			return httpResponseMessage;
		}

		///<summary>A service without the mark is no trial's, and one with another mark is on another database: this and every later request ends here.</summary>
		private void CheckMark(Exchange exchange,HttpResponseMessage httpResponseMessage) {
			string mark=GetHeader(httpResponseMessage,HEADER_MARK);
			if(mark==_mark) {
				return;
			}
			string fault=GetHeader(httpResponseMessage,FakeApiServer.HEADER_FAULT);
			int status=(int)httpResponseMessage.StatusCode;
			httpResponseMessage.Dispose();
			lock(_lock) {
				_refusal="The service at "+exchange.Uri.Authority+(mark=="" ? " is not a trial's: its answer to "+exchange.Method+" "+exchange.Uri.AbsolutePath+" ("+status.ToString(CultureInfo.InvariantCulture)
						+") has no "+HEADER_MARK+"."+(fault=="" ? "" : " The stand-in's own fault: "+fault)
					: " is on another database than the trial's: its mark is "+mark+", not "+_mark+".");
				throw new TrialRefusedException(_refusal);
			}
		}

		///<summary>The program may have caught the refusal as it catches any error; the trial ends all the same.</summary>
		public void ThrowIfRefused() {
			lock(_lock) {
				if(_refusal!="") {
					throw new TrialRefusedException(_refusal);
				}
			}
		}

		///<summary>What the service still does after its answers belongs to the action. Asks its health until nothing is left.</summary>
		public void WaitUntilIdle(Uri uriBase) {
			DateTime dateTimeLimit=DateTime.UtcNow.AddSeconds(30);
			while(true) {
				Exchange exchange=new Exchange { Uri=new Uri(uriBase,"health") };
				using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Get,exchange.Uri);
				using HttpResponseMessage httpResponseMessage=base.Send(httpRequestMessage,CancellationToken.None);
				CheckMark(exchange,httpResponseMessage);
				string waiting=GetHeader(httpResponseMessage,HEADER_WAITING);
				if(waiting=="0") {
					return;
				}
				if(DateTime.UtcNow>dateTimeLimit) {
					throw new TimeoutException("The service still works after half a minute: "+HEADER_WAITING+" is \""+waiting+"\".");
				}
				Thread.Sleep(50);
			}
		}

		private void SetAnswer(Exchange exchange,HttpResponseMessage httpResponseMessage) {
			exchange.Status=httpResponseMessage.StatusCode;
			exchange.RequestId=GetHeader(httpResponseMessage,HEADER_REQUEST_ID);
			exchange.ETag=GetHeader(httpResponseMessage,HEADER_ETAG);
			exchange.ServerTiming=exchange.IsKept ? "" : GetHeader(httpResponseMessage,ApiAnswerSays.HEADER_SERVER_TIMING);
			exchange.IsReplayed=GetHeader(httpResponseMessage,HEADER_REPLAYED)=="true";
			if(httpResponseMessage.Content.Headers.ContentType?.MediaType=="text/event-stream") {
				return;//it has no end
			}
			List<KeyValuePair<string,IEnumerable<string>>> listHeaders=httpResponseMessage.Content.Headers.ToList();
			using MemoryStream memoryStream=new MemoryStream();
			using(Stream stream=httpResponseMessage.Content.ReadAsStream()) {
				stream.CopyTo(memoryStream);
			}
			httpResponseMessage.Content=MakeContent(memoryStream.ToArray(),listHeaders);
			byte[] arrayAnswer=memoryStream.ToArray();
			exchange.BytesSent=arrayAnswer.Length;
			NoteKept(exchange,httpResponseMessage,arrayAnswer,listHeaders);
			if(httpResponseMessage.Content.Headers.ContentEncoding.Contains("gzip")) {
				using GZipStream gZipStream=new GZipStream(new MemoryStream(arrayAnswer),CompressionMode.Decompress);
				using MemoryStream memoryStreamRead=new MemoryStream();
				gZipStream.CopyTo(memoryStreamRead);
				arrayAnswer=memoryStreamRead.ToArray();
			}
			exchange.BytesRead=arrayAnswer.Length;
			//A file's bytes are no text.
			exchange.Answer=(httpResponseMessage.Content.Headers.ContentType?.MediaType??"").EndsWith("json",StringComparison.OrdinalIgnoreCase) ? Encoding.UTF8.GetString(arrayAnswer)
				: FileWatcher.Describe(arrayAnswer);
		}

		private static string GetHeader(HttpResponseMessage httpResponseMessage,string header) {
			return httpResponseMessage.Headers.TryGetValues(header,out IEnumerable<string>? values) ? string.Join(",",values) : "";
		}

		private static ByteArrayContent MakeContent(byte[] arrayBody,List<KeyValuePair<string,IEnumerable<string>>> listHeaders) {
			ByteArrayContent byteArrayContent=new ByteArrayContent(arrayBody);
			foreach(KeyValuePair<string,IEnumerable<string>> pair in listHeaders.Where(x => x.Key!="Content-Length")) {
				byteArrayContent.Headers.TryAddWithoutValidation(pair.Key,pair.Value);
			}
			return byteArrayContent;
		}
		#endregion What is sent

		#region Answers from memory
		private bool _isKeepingAnswers;
		private readonly Dictionary<string,(HttpStatusCode status,List<KeyValuePair<string,IEnumerable<string>>> listHeaders,byte[] arrayAnswer,List<KeyValuePair<string,IEnumerable<string>>> listContentHeaders)>
			_dictKept=new Dictionary<string,(HttpStatusCode,List<KeyValuePair<string,IEnumerable<string>>>,byte[],List<KeyValuePair<string,IEnumerable<string>>>)>(StringComparer.Ordinal);

		///<summary>The same reading request again is answered from memory, without the service: what is left of its time is the program's (Reads/CallParts.cs). False again: nothing is kept.</summary>
		public bool KeepAnswers {
			get {
				return _isKeepingAnswers;
			}
			set {
				lock(_lock) {
					_isKeepingAnswers=value;
					_dictKept.Clear();
				}
			}
		}

		private HttpResponseMessage? GetKept(Exchange exchange) {
			lock(_lock) {
				if(!_isKeepingAnswers || exchange.Method!=HttpMethod.Get || !_dictKept.TryGetValue(exchange.Uri.AbsoluteUri,out var kept)) {
					return null;
				}
				exchange.IsKept=true;
				HttpResponseMessage httpResponseMessage=new HttpResponseMessage(kept.status) { Content=MakeContent(kept.arrayAnswer,kept.listContentHeaders) };
				kept.listHeaders.ForEach(x => httpResponseMessage.Headers.TryAddWithoutValidation(x.Key,x.Value));
				return httpResponseMessage;
			}
		}

		private void NoteKept(Exchange exchange,HttpResponseMessage httpResponseMessage,byte[] arrayAnswer,List<KeyValuePair<string,IEnumerable<string>>> listContentHeaders) {
			lock(_lock) {
				if(_isKeepingAnswers && !exchange.IsKept && exchange.Method==HttpMethod.Get && httpResponseMessage.IsSuccessStatusCode) {
					_dictKept[exchange.Uri.AbsoluteUri]=(httpResponseMessage.StatusCode,httpResponseMessage.Headers.ToList(),arrayAnswer,listContentHeaders);
				}
			}
		}
		#endregion Answers from memory

		#region What was sent
		public void Clear() {
			lock(_lock) {
				_listProblemsSigned.Clear();
				_listExchanges.Clear();
				_listSentNow.Clear();
			}
		}

		public List<string> GetRequests() {
			lock(_lock) {
				return _listExchanges.Select(x => Describe(x)).ToList();
			}
		}

		///<summary>Each answered request since Clear: its operation, its request ID and where the service's time went.</summary>
		public List<(string operationId,string requestId,string timing)> GetServerTimings() {
			lock(_lock) {
				return _listExchanges.Select(x => (x.OperationId!="" ? x.OperationId : FindOperationId(x.Method.Method,x.Uri.AbsolutePath),x.RequestId,x.ServerTiming)).ToList();
			}
		}

		///<summary>Of the requests since Clear, the one with the longest answer, as it was sent; null when there was none.</summary>
		public Reads.SentRequest? GetLargestSent() {
			lock(_lock) {
				Exchange? exchange=_listExchanges.OrderByDescending(x => x.BytesRead).FirstOrDefault();
				return exchange==null ? null : new Reads.SentRequest { Uri=exchange.Uri,Method=exchange.Method,ArrayBody=exchange.ArrayBody,ListHeaders=exchange.ListHeaders.Select(x => KeyValuePair.Create(x.Key,
					string.Join(", ",x.Value))).ToList(),ContentType=string.Join(", ",exchange.ListContentHeaders.Where(x => x.Key=="Content-Type").SelectMany(x => x.Value)) };
			}
		}

		///<summary>Of all answers since Clear: over the network, and as they are read.</summary>
		public (long sent,long read) GetAnswerBytes() {
			lock(_lock) {
				return (_listExchanges.Sum(x => x.BytesSent),_listExchanges.Sum(x => x.BytesRead));
			}
		}

		public List<string> GetOperationIds() {
			lock(_lock) {
				return _listExchanges.Where(x => x.IsSuccess && x.OperationId!="").Select(x => x.OperationId).Distinct().ToList();
			}
		}

		public bool HasSaved() {
			return GetSaves().Count>0;
		}

		private static string Describe(Exchange exchange) {
			return (exchange.OperationId=="" ? exchange.Method.Method+" "+exchange.Uri.AbsolutePath : exchange.OperationId)+" "+((int)exchange.Status)+" "+exchange.RequestId
				+(exchange.IsSuccess || exchange.Answer=="" ? "" : ", "+(exchange.Answer.Length>500 ? exchange.Answer.Substring(0,500)+"..." : exchange.Answer).ReplaceLineEndings(" "))//the data is made up
				+(exchange.Status==HttpStatusCode.NotFound ? " "+exchange.Uri.AbsolutePath : "");//which one isn't there
		}

		internal static ApiOperation? FindOperation(string operationId) {
			return _arrayOperations.FirstOrDefault(x => x.OperationId==operationId);
		}

		///<summary>With those of the tables whose rows are saved one by one, which ApiOperations does not list.</summary>
		internal static readonly ApiOperation[] _arrayOperations=ApiOperations.All.Concat(ApiRowTables.All.SelectMany(x => new[] { x.Get,x.Create,x.Update,x.Delete,x.GetAll,x.ReplaceAll }).Where(x => x!=null)
			.Select(x => x!)).ToArray();

		private string FindOperationId(string method,string path) {
			path=path.StartsWith(_pathBase,StringComparison.Ordinal) ? path.Substring(_pathBase.Length) : path;
			//The template with the fewest placeholders: /patients/merge before /patients/{PatNum}
			return _arrayOperations.Where(x => x.Method==method && IsOfTemplate(path,x.PathTemplate)).OrderBy(x => x.PathTemplate.Count(y => y=='{')).FirstOrDefault()?.OperationId??"";
		}

		private static bool IsOfTemplate(string path,string template) {
			return Regex.IsMatch(path,"^"+Regex.Replace(Regex.Escape(template),@"\\\{[^}]+}","[^/]+")+"$",RegexOptions.CultureInvariant);
		}
		#endregion What was sent

		#region Sent by somebody who may not do it
		private readonly object _lockRefusals=new object();
		private bool _isTrying;
		///<summary>Set for a run of refusals only (RefusalRun): each save goes out as somebody else's first.</summary>
		public RefusalTries? Refusals { get; set; }

		///<summary>A new request with the body and the ETag of the one that is about to go out, in the session of the other user, who signs alone.</summary>
		private void SendRefused(Exchange exchange) {
			RefusalTries? refusalTries=Refusals;
			if(refusalTries==null || !IsRecording || exchange.Method==HttpMethod.Get) {
				return;
			}
			lock(_lockRefusals) {
				string operationId=FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath);
				if(_isTrying || operationId=="refreshAuthSession" || _arrayOperationsOfSessions.Contains(operationId) || !refusalTries.IsToBeTried(operationId,exchange.ArrayBody)) {
					return;
				}
				_isTrying=true;//a session that is refreshed for it sends too
				try {
					WaitUntilIdle(refusalTries.UriBase);
					string permission=FindOperation(operationId)?.Permission??"";
					RefusalTry TryWith(string rights) {
						string authorization=refusalTries.Begin(rights);
						Exchange exchangeRefused=SendAgain(exchange,Guid.NewGuid().ToString("N"),new[] { authorization });
						WaitUntilIdle(refusalTries.UriBase);
						RefusalTry refusalTry=RefusalTry.Make(operationId=="" ? exchange.Method.Method+" "+exchange.Uri.AbsolutePath : operationId,exchange.ArrayBody,(int)exchangeRefused.Status,exchangeRefused.RequestId,
							exchangeRefused.Answer);
						refusalTry.Rights=refusalTries.AreRightsSet ? rights : "";
						refusalTries.Add(refusalTry);
						return refusalTry;
					}
					RefusalTry refusalTryFirst=TryWith(RefusalRights.AllBut(permission));
					if(refusalTries.AreRightsSet && permission=="" && !refusalTries.IsOver && refusalTryFirst.Status==403 && refusalTryFirst.Permissions.Count>0) {
						TryWith(RefusalRights.AllBut(string.Join(",",refusalTryFirst.Permissions)));//what is in the body asks for these: whether another right lets them in
					}
				}
				finally {
					_isTrying=false;
				}
			}
		}

		///<summary>A request that no action sends, in the session of the one who may not do it. eTag and jsonBody: "" for none.</summary>
		public void SendRefused(ApiOperation apiOperation,string path,string eTag,string jsonBody,string rights,bool mustBeDone=false) {
			RefusalTries refusalTries=Refusals??throw new InvalidOperationException("Refusals is not set.");
			Exchange exchange=new Exchange { Method=new HttpMethod(apiOperation.Method),Uri=new Uri(refusalTries.UriBase,_pathBase+path),OperationId=apiOperation.OperationId };
			WaitUntilIdle(refusalTries.UriBase);
			exchange.ListHeaders.Add(MakeHeader(HEADER_AUTHORIZATION,refusalTries.Begin(rights)));
			if(apiOperation.TakesIdempotencyKey) {
				exchange.ListHeaders.Add(MakeHeader(HEADER_IDEMPOTENCY_KEY,Guid.NewGuid().ToString("N")));
			}
			if(apiOperation.RequiresIfMatch) {
				exchange.ListHeaders.Add(MakeHeader(HEADER_IF_MATCH,eTag=="" ? "\"none\"" : eTag));
			}
			if(jsonBody!="") {
				exchange.ArrayBody=Encoding.UTF8.GetBytes(jsonBody);
				exchange.ListContentHeaders.Add(MakeHeader("Content-Type","application/json"));
			}
			Exchange exchangeRefused=SendAgain(exchange,"");
			WaitUntilIdle(refusalTries.UriBase);
			RefusalTry refusalTry=RefusalTry.Make(apiOperation.OperationId,exchange.ArrayBody,(int)exchangeRefused.Status,exchangeRefused.RequestId,exchangeRefused.Answer);
			refusalTry.Rights=refusalTries.AreRightsSet ? rights : "";
			refusalTry.MustBeDone=mustBeDone;
			refusalTries.Add(refusalTry);
		}

		///<summary>What has to be there before a request by hand; must be done.</summary>
		public string SendFirst(ApiOperation apiOperation,string path,string jsonBody,string accessToken,Uri uriBase) {
			Exchange exchange=new Exchange { Method=new HttpMethod(apiOperation.Method),Uri=new Uri(uriBase,_pathBase+path),OperationId=apiOperation.OperationId };
			exchange.ListHeaders.Add(MakeHeader(HEADER_AUTHORIZATION,"Bearer "+accessToken));
			if(apiOperation.TakesIdempotencyKey) {
				exchange.ListHeaders.Add(MakeHeader(HEADER_IDEMPOTENCY_KEY,Guid.NewGuid().ToString("N")));
			}
			if(jsonBody!="") {
				exchange.ArrayBody=Encoding.UTF8.GetBytes(jsonBody);
				exchange.ListContentHeaders.Add(MakeHeader("Content-Type","application/json"));
			}
			Exchange exchangeAnswer=SendAgain(exchange,"");
			return exchangeAnswer.IsSuccess ? exchangeAnswer.Answer : throw new InvalidOperationException("Before it, "+apiOperation.OperationId+" was answered with "+(int)exchangeAnswer.Status+" "+exchangeAnswer.RequestId+": "+exchangeAnswer.Answer);
		}

		///<summary>What somebody who may read it gets, with its ETag; two empty texts when it is not there.</summary>
		public (string Answer,string ETag) ReadFor(string path,string accessToken,Uri uriBase) {
			Exchange exchange=new Exchange { Uri=new Uri(uriBase,_pathBase+path) };
			exchange.ListHeaders.Add(MakeHeader(HEADER_AUTHORIZATION,"Bearer "+accessToken));
			Exchange exchangeAnswer=SendAgain(exchange,"");
			return exchangeAnswer.IsSuccess ? (exchangeAnswer.Answer,exchangeAnswer.ETag) : ("","");
		}

		private static KeyValuePair<string,IEnumerable<string>> MakeHeader(string name,string value) {
			return new KeyValuePair<string,IEnumerable<string>>(name,new[] { value });
		}
		#endregion Sent by somebody who may not do it

		#region Sent several times at once
		///<summary>So many people save the same record at the same moment.</summary>
		private const int COUNT_TOGETHER=4;
		private readonly object _lockTogether=new object();
		///<summary>Set for a run of saves at once only (TogetherRun): each save that names an ETag goes out several times, and what is found is added here.</summary>
		public List<TogetherTry>? Together { get; set; }

		///<summary>The same request several times, each with a key of its own, as from as many computers that read the same row. The program gets the answer of the one that was taken, or the first. Null for
		///a request that is sent as always.</summary>
		private HttpResponseMessage? SendTogether(Exchange exchange) {
			List<TogetherTry>? listTogether=Together;
			if(listTogether==null || !IsRecording || exchange.Method==HttpMethod.Get || !exchange.Has(HEADER_IF_MATCH)) {
				return null;
			}
			lock(_lockTogether) {
				HttpResponseMessage[] arrayResponses=new HttpResponseMessage[COUNT_TOGETHER];
				Exception? exception=null;
				using(Barrier barrier=new Barrier(COUNT_TOGETHER)) {
					Thread[] arrayThreads=Enumerable.Range(0,COUNT_TOGETHER).Select(i => new Thread(() => {
						using HttpRequestMessage httpRequestMessage=MakeRequest(exchange,i==0 ? "" : Guid.NewGuid().ToString("N"));
						barrier.SignalAndWait();
						try {
							arrayResponses[i]=base.Send(httpRequestMessage,CancellationToken.None);
						}
						catch(Exception ex) {//thrown below, on the program's own thread
							exception=ex;
						}
					}) { IsBackground=true }).ToArray();
					Array.ForEach(arrayThreads,x => x.Start());
					Array.ForEach(arrayThreads,x => x.Join());
				}
				if(exception!=null) {
					Array.ForEach(arrayResponses,x => x?.Dispose());
					throw new HttpRequestException("One of the requests sent at once got no answer: "+exception.Message,exception);
				}
				TogetherTry togetherTry=new TogetherTry { OperationId=FindOperationId(exchange.Method.Method,exchange.Uri.AbsolutePath),ETagSent=GetETagSent(exchange) };
				foreach(HttpResponseMessage httpResponseMessage in arrayResponses) {
					Exchange exchangeOne=new Exchange { Method=exchange.Method,Uri=exchange.Uri };
					CheckMark(exchangeOne,httpResponseMessage);
					SetAnswer(exchangeOne,httpResponseMessage);
					togetherTry.Statuses.Add((int)exchangeOne.Status);
					togetherTry.RequestIds.Add(exchangeOne.RequestId);
					if(exchangeOne.IsSuccess) {
						togetherTry.ETagsBack.Add(exchangeOne.ETag);
					}
					else {
						togetherTry.Codes.Add(RefusalTry.Make("",null,(int)exchangeOne.Status,"",exchangeOne.Answer).Code);
					}
				}
				if(togetherTry.IsTakenBySeveral) {
					using HttpRequestMessage httpRequestMessageLater=MakeRequest(exchange,Guid.NewGuid().ToString("N"));
					using HttpResponseMessage httpResponseMessageLater=base.Send(httpRequestMessageLater,CancellationToken.None);
					togetherTry.IsTakenLater=httpResponseMessageLater.IsSuccessStatusCode;
				}
				listTogether.Add(togetherTry);
				HttpResponseMessage httpResponseMessageTaken=arrayResponses.FirstOrDefault(x => x.IsSuccessStatusCode)??arrayResponses[0];
				foreach(HttpResponseMessage httpResponseMessage in arrayResponses.Where(x => x!=httpResponseMessageTaken)) {
					httpResponseMessage.Dispose();
				}
				return httpResponseMessageTaken;
			}
		}
		#endregion Sent several times at once

		#region Sent again
		///<summary>The operations whose description in the specification says that the same request sent again is not answered from its Idempotency-Key, with its words.</summary>
		private static readonly Dictionary<string,string> _dictNotKept=new Dictionary<string,string>(StringComparer.Ordinal) {
			["showSupplierPassword"]="is not kept for its `Idempotency-Key` either: the same request sent again is another look, with its own entry",
		};

		///<summary>Every save again with the same Idempotency-Key: it must give the same answer. (That it changes no row, the trial sees in the database.)</summary>
		public List<string> SendAgain() {
			List<string> listProblems;
			lock(_lock) {
				listProblems=_listProblemsSigned.ToList();
			}
			listProblems.AddRange(SendAgain(GetSaves().Where(x => !x.IsSigned)));
			return listProblems;
		}

		///<summary>A request that another person signed is taken only while that person's session is open, and the program closes it with the window. So it is sent again just before that.</summary>
		private void SendSignedAgain(Exchange exchangeNext) {
			if(!IsRecording || FindOperationId(exchangeNext.Method.Method,exchangeNext.Uri.AbsolutePath)!=OPERATION_SIGN_OUT) {
				return;
			}
			List<string> listProblems=SendAgain(GetSaves().Where(x => x.IsSigned));
			lock(_lock) {
				_listProblemsSigned.AddRange(listProblems);
			}
		}

		private List<string> SendAgain(IEnumerable<Exchange> exchanges) {
			List<string> listProblems=new List<string>();
			foreach(Exchange exchange in exchanges.Where(x => x.Has(HEADER_IDEMPOTENCY_KEY) && !_dictNotKept.ContainsKey(x.OperationId) && !IsDiscardedSince(x))) {
				Exchange exchangeAgain=SendAgain(exchange,"");
				if(exchangeAgain.Status==HttpStatusCode.NotFound && IsDeletedSince(exchange)) {
					continue;
				}
				if(exchangeAgain.Status!=exchange.Status || GetAnswerToCompare(exchangeAgain)!=GetAnswerToCompare(exchange)
					|| (exchange.IsSuccess && _dictReadAgain.ContainsKey(exchange.OperationId) && !_arrayReadAgainUnmarked.Contains(exchange.OperationId) && !exchangeAgain.IsReplayed))
				{
					listProblems.Add(Describe(exchange)+" sent again with the same key gave another answer: "+Describe(exchangeAgain)
						+(exchange.Uri.AbsolutePath.Contains("/auth/",StringComparison.Ordinal) ? "" : DescribeDifference(GetAnswerToCompare(exchange),GetAnswerToCompare(exchangeAgain))));//a session's answer has its token
				}
			}
			return listProblems;
		}

		///<summary>The action took the file back that it had given: given again, it is a new one.</summary>
		private bool IsDiscardedSince(Exchange exchange) {
			if(exchange.OperationId!="uploadDocumentFile" || !exchange.IsSuccess) {
				return false;
			}
			string fileKey=(string?)(JsonNode.Parse(exchange.Answer) as JsonObject)?["FileKey"]??"";
			return fileKey!="" && GetSaves().Any(x => x.OperationId=="discardDocumentFile" && x.IsSuccess && x.ArrayBody!=null
				&& Encoding.UTF8.GetString(x.ArrayBody).Contains(fileKey,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>The action deleted what this request had made, and was answered that it is done.</summary>
		private bool IsDeletedSince(Exchange exchange) {
			if(!exchange.IsSuccess || !_dictDeletedBy.TryGetValue(exchange.OperationId,out string? operationDelete)) {
				return false;
			}
			string? key=(JsonNode.Parse(exchange.Answer) as JsonObject)?[_dictReadAgain[exchange.OperationId][0]]?.ToJsonString();
			return key!=null && GetSaves().Any(x => x.OperationId==operationDelete && x.IsSuccess && x.Uri.AbsolutePath.EndsWith("/"+key,StringComparison.Ordinal));
		}

		///<summary>The first place where the two differ, with a little before it: the rows are made up.</summary>
		private static string DescribeDifference(string answer,string answerAgain) {
			int index=answer.Zip(answerAgain,(x,y) => x==y).TakeWhile(x => x).Count();
			if(index==answer.Length && index==answerAgain.Length) {
				return "";
			}
			string Get(string text) => text.Substring(Math.Max(0,Math.Min(index-60,text.Length)),Math.Min(140,text.Length-Math.Max(0,Math.Min(index-60,text.Length))));
			return " | "+Get(answer)+" | "+Get(answerAgain);
		}

		private static string GetAnswerToCompare(Exchange exchange) {
			if(exchange.IsSuccess && _dictReadAgain.TryGetValue(exchange.OperationId,out string[]? arrayKeys)) {
				JsonNode? jsonNode=JsonNode.Parse(exchange.Answer);
				return string.Join(", ",arrayKeys.Select(x => x+" "+x.Split('.').Aggregate(jsonNode,(node,name) => (node as JsonObject)?[name])?.ToJsonString()));
			}
			if(exchange.IsSuccess && exchange.Answer.StartsWith('{') && exchange.Answer.Contains("\"Screen\":{",StringComparison.Ordinal) && JsonNode.Parse(exchange.Answer) is JsonObject jsonObjectWithScreen) {
				jsonObjectWithScreen.Remove("Screen");//the window that the save's answer brings beside it is read anew each time
				return jsonObjectWithScreen.ToJsonString();
			}
			if(!exchange.IsSuccess || !_dictFieldsOfNow.TryGetValue(exchange.OperationId,out string? field) || !(JsonNode.Parse(exchange.Answer) is JsonObject jsonObject)) {
				return exchange.Answer;
			}
			jsonObject.Remove(field);
			return jsonObject.ToJsonString();
		}

		///<summary>These name the record they belong to by its ETag and leave its row as it is, so the ETag is still the right one afterwards: the small picture of a document or a mount.</summary>
		private static readonly HashSet<string> _hashSetBesideRow=new HashSet<string>(StringComparer.Ordinal) { "saveDocumentThumbnail","saveMountThumbnail" };

		///<summary>Every save again as a new one, but with the ETag from before the action. The row has changed since, so it must be refused: 412, or 409 where the save compares field by field, or
		///404 when the action deleted the row. An account's own content sent once more is no change (IsAccountAsStored), and a file's save with its own FileKey may be answered as the first time. A delete of a row that is gone may also be refused for its right (403), which who made the row did not need while it was there. A delete without a key is the same request once more, which may be answered as the first one was; that it changes no row, the trial sees.</summary>
		public List<string> SendStale() {
			List<string> listProblems=new List<string>();
			foreach(Exchange exchange in GetSaves().Where(x => x.Has(HEADER_IF_MATCH) && !IsUnchanged(x) && !_hashSetBesideRow.Contains(x.OperationId))) {
				bool isAccountAsStored=IsAccountAsStored(exchange);
				Exchange exchangeAgain=SendAgain(exchange,Guid.NewGuid().ToString("N"));
				if(exchangeAgain.Status!=HttpStatusCode.PreconditionFailed && exchangeAgain.Status!=HttpStatusCode.Conflict && exchangeAgain.Status!=HttpStatusCode.NotFound
					&& !(isAccountAsStored && exchangeAgain.Status==HttpStatusCode.OK) && !IsFileAnsweredAsBefore(exchange,exchangeAgain) && !IsStockAlone(exchange)
					&& !(exchange.Method==HttpMethod.Delete && exchange.IsSuccess && exchangeAgain.Status==HttpStatusCode.Forbidden)
					&& !(exchange.Method==HttpMethod.Delete && !exchange.Has(HEADER_IDEMPOTENCY_KEY) && exchangeAgain.Status==exchange.Status)) {
					listProblems.Add(Describe(exchange)+" sent again with the ETag from before was not refused: "+Describe(exchangeAgain));
				}
			}
			return listProblems;
		}

		///<summary>A save that changed nothing leaves the ETag as it was, and what was read before it may be saved again. Read again as the program read it.</summary>
		private bool IsUnchanged(Exchange exchange) {
			string eTagSent=GetETagSent(exchange);
			Exchange? exchangeRead=FindRead(eTagSent);
			return (exchangeRead==null ? exchange.ETag : SendAgain(exchangeRead,"").ETag)==eTagSent;
		}

		///<summary>A supply's version leaves out what is on hand, so that a delivery does not refuse an open window: a save of the stock alone leaves it as it was (decided 2026-12-29: docs/port-notes/
		///MA-ROUTE-ACCT.md, row 44). No other save may leave its version as it was and be taken again.</summary>
		private static bool IsStockAlone(Exchange exchange) {
			return exchange.OperationId=="saveSupply" && exchange.IsSuccess && exchange.ETag!="" && GetVersionPart(exchange.ETag)==GetVersionPart(GetETagSent(exchange));
		}

		///<summary>An answer that is read has the ETag "version.answer": a save compares the first part only.</summary>
		private static string GetVersionPart(string eTag) {
			return Regex.Replace(eTag,"^\"(?<version>[^\"]*?)(\\.[0-9a-f]{24})?\"$","${version}",RegexOptions.CultureInvariant);
		}

		///<summary>A file's save has a key of its own that is kept for good, so that the same call finishes one that stopped: its answer is the first one's, whatever the ETag (that no row and no
		///file changes, the trial sees). Another content under the same key must be refused.</summary>
		private bool IsFileAnsweredAsBefore(Exchange exchange,Exchange exchangeAgain) {
			if(exchangeAgain.Status!=exchange.Status || GetAnswerToCompare(exchangeAgain)!=GetAnswerToCompare(exchange) || exchange.ArrayBody==null) {
				return false;
			}
			byte[]? arrayBodyOther=MakeBodyWithOtherFile(exchange.ArrayBody);
			return arrayBodyOther!=null && (int)SendAgain(exchange,Guid.NewGuid().ToString("N"),arrayBody:arrayBodyOther).Status is int status && status>=400 && status<500;
		}

		///<summary>The parts of a file's save with the last byte of the file changed, and its Sha256 with it. null when it is no such body.</summary>
		private static byte[]? MakeBodyWithOtherFile(byte[] arrayBody) {
			string body=Encoding.Latin1.GetString(arrayBody);//a character for each byte
			Match matchSha256=Regex.Match(body,"\"Sha256\":\\s*\"([0-9a-f]{64})\"",RegexOptions.CultureInvariant);
			Match matchFile=Regex.Match(body,"\r\nContent-Disposition: form-data; name=\"?File\"?.*?\r\n\r\n",RegexOptions.CultureInvariant | RegexOptions.Singleline);
			int indexEnd=body.LastIndexOf("\r\n--",StringComparison.Ordinal);
			if(!body.Contains("\"FileKey\":",StringComparison.Ordinal) || !matchSha256.Success || !matchFile.Success || indexEnd<=matchFile.Index+matchFile.Length) {
				return null;
			}
			int indexFile=matchFile.Index+matchFile.Length;
			string GetSha256(byte[] array) => Convert.ToHexString(SHA256.HashData(array.AsSpan(indexFile,indexEnd-indexFile))).ToLowerInvariant();
			if(GetSha256(arrayBody)!=matchSha256.Groups[1].Value) {
				return null;
			}
			byte[] arrayBodyOther=(byte[])arrayBody.Clone();
			arrayBodyOther[indexEnd-1]^=1;
			Encoding.Latin1.GetBytes(GetSha256(arrayBodyOther)).CopyTo(arrayBodyOther,matchSha256.Groups[1].Index);
			return arrayBodyOther;
		}

		///<summary>The one save of a record that an old ETag may repeat: an account's, with its Description among the fields and nothing in it that differs from what is stored. It finishes the texts of the
		///transactions when the first one was cut short. Read before it is sent again, for afterwards what was sent is what is stored in any case.</summary>
		private bool IsAccountAsStored(Exchange exchange) {
			Exchange? exchangeRead=exchange.OperationId=="updateAccount" ? FindRead(GetETagSent(exchange)) : null;
			if(exchangeRead==null || exchange.ArrayBody==null || !(JsonNode.Parse(exchange.ArrayBody) is JsonObject jsonObjectSent) || !jsonObjectSent.ContainsKey("Description")) {
				return false;
			}
			Exchange exchangeNow=SendAgain(exchangeRead,"");
			return exchangeNow.IsSuccess && JsonNode.Parse(exchangeNow.Answer) is JsonObject jsonObjectNow
				&& jsonObjectSent.All(x => jsonObjectNow.ContainsKey(x.Key) && JsonNode.DeepEquals(x.Value,jsonObjectNow[x.Key]));
		}

		private static string GetETagSent(Exchange exchange) {
			return string.Join(",",exchange.ListHeaders.First(x => string.Equals(x.Key,HEADER_IF_MATCH,StringComparison.OrdinalIgnoreCase)).Value);
		}

		private Exchange? FindRead(string eTag) {
			lock(_lock) {
				return _listExchanges.LastOrDefault(x => x.Method==HttpMethod.Get && x.ETag==eTag);
			}
		}

		///<summary>"" when the action did not read it with a request of its own.</summary>
		private string ReadETagNow(Exchange exchange,Func<string>? funcGetReader) {
			Exchange? exchangeRead=exchange.Has(HEADER_IF_MATCH) ? FindRead(GetETagSent(exchange)) : null;
			return exchangeRead==null ? "" : ReadETagNowOf(exchangeRead,funcGetReader);
		}

		///<summary>Read in the last session opened (the action's own has ended), or by the reader when that session may not even read it.</summary>
		private string ReadETagNowOf(Exchange exchangeRead,Func<string>? funcGetReader) {
			string eTagNow=SendAgain(exchangeRead,"",_authorizationLast).ETag;
			return eTagNow!="" || funcGetReader==null ? eTagNow : SendAgain(exchangeRead,"",new[] { "Bearer "+funcGetReader() }).ETag;
		}

		///<summary>Every save again as a new one, in the session of somebody who may not do it (the last session opened). The window would not have let them begin, so the service must
		///refuse it. funcGetReader: the access token of somebody who may read everything, for what this session may not read; asked for only then.
		///funcIsAllowed: whether this user has a right. isRefusedByDateOnly: they have the action's right, but not for its date: a deletion without a key that is asked once more is then
		///answered as the first one was, whoever asks, for the record is gone and nobody can say its date any more. The run of the area as this user tries it on a record that is there.</summary>
		public List<string> SendWithoutPermission(Func<string>? funcGetReader=null,Func<EnumPermType,bool>? funcIsAllowed=null,IReadOnlyCollection<string>? collectionOpen=null
			,bool isRefusedByDateOnly=false)
		{
			List<string> listProblems=new List<string>();
			bool IsTheirs(string operationId) {
				return (collectionOpen!=null && collectionOpen.Contains(operationId)) || _dictOperationsBeside.TryGetValue(operationId,out EnumPermType permType) && (permType==EnumPermType.None || (funcIsAllowed!=null && funcIsAllowed(permType)));
			}
			foreach(Exchange exchange in GetSaves().Where(x => !IsTheirs(x.OperationId))) {
				Exchange exchangeAgain=SendAgain(exchange,exchange.Has(HEADER_IDEMPOTENCY_KEY) ? Guid.NewGuid().ToString("N") : "",_authorizationLast);
				if(exchangeAgain.Status==HttpStatusCode.PreconditionFailed) {
					//A right that ends with a date hangs on the row, so its ETag is looked at first. With the ETag of now, the right alone can refuse it.
					string eTagNow=ReadETagNow(exchange,funcGetReader);
					byte[]? arrayBodyNow=MakeBodyNow(exchange,funcGetReader);
					if(eTagNow=="" && arrayBodyNow==null) {
						listProblems.Add(Describe(exchange)+" could not be tried by a user without the permission, for want of the ETag of now: "+Describe(exchangeAgain));
						continue;
					}
					exchangeAgain=SendAgain(exchange,exchange.Has(HEADER_IDEMPOTENCY_KEY) ? Guid.NewGuid().ToString("N") : "",_authorizationLast,eTagNow,arrayBodyNow);
				}
				if(isRefusedByDateOnly && exchange.Method==HttpMethod.Delete && !exchange.Has(HEADER_IDEMPOTENCY_KEY) && exchangeAgain.Status==exchange.Status) {
					continue;//that it changes no row, the trial sees
				}
				if(isRefusedByDateOnly && exchange.Method==HttpMethod.Delete && exchangeAgain.Status==HttpStatusCode.NotFound) {
					continue;//the row is gone, and its date with it
				}
				if(exchangeAgain.Status!=HttpStatusCode.Forbidden) {
					listProblems.Add(Describe(exchange)+" sent by a user without the permission was not refused with 403: "+Describe(exchangeAgain));
				}
			}
			return listProblems;
		}

		///<summary>A save of several rows names each row's ETag in its body: those of the rows that the action read, as they are now. Null when there is none.</summary>
		private byte[]? MakeBodyNow(Exchange exchange,Func<string>? funcGetReader) {
			if(exchange.ArrayBody==null) {
				return null;
			}
			JsonNode? jsonNodeBody;
			try {
				jsonNodeBody=JsonNode.Parse(exchange.ArrayBody);
			}
			catch(JsonException) {
				return null;//a file
			}
			List<Exchange> listReads;
			lock(_lock) {
				listReads=_listExchanges.Where(x => x.Method==HttpMethod.Get && x.IsSuccess && x.ETag!="").ToList();
			}
			bool isChanged=false;
			void Replace(JsonNode? jsonNode) {
				if(jsonNode is JsonObject || jsonNode is JsonArray) {
					(jsonNode is JsonObject jsonObject ? jsonObject.Select(x => x.Value) : (JsonArray)jsonNode).ToList().ForEach(Replace);
					return;
				}
				if(!(jsonNode is JsonValue) || jsonNode.GetValueKind()!=JsonValueKind.String) {
					return;
				}
				string value=jsonNode.GetValue<string>();
				Exchange? exchangeRead=value=="" ? null : listReads.FirstOrDefault(x => x.ETag==value);
				string eTagNow=exchangeRead==null ? "" : ReadETagNowOf(exchangeRead,funcGetReader);
				if(eTagNow!="" && eTagNow!=value) {
					jsonNode.ReplaceWith(eTagNow);
					isChanged=true;
				}
			}
			Replace(jsonNodeBody);
			return isChanged ? Encoding.UTF8.GetBytes(jsonNodeBody!.ToJsonString()) : null;
		}

		private List<Exchange> GetSaves() {
			lock(_lock) {
				return _listExchanges.Where(x => x.Method!=HttpMethod.Get && x.IsSuccess && !_arrayOperationsOfSessions.Contains(x.OperationId)).ToList();
			}
		}

		///<summary>idempotencyKeyNew: "" keeps the first one's. authorization: another session's, who then signs alone, null for the first one's. eTag: "" sends the first one's. arrayBody: null sends the first one's. Not added to the action's requests.</summary>
		private Exchange SendAgain(Exchange exchange,string idempotencyKeyNew,IEnumerable<string>? authorization=null,string eTag="",byte[]? arrayBody=null) {
			using HttpRequestMessage httpRequestMessage=MakeRequest(exchange,idempotencyKeyNew,authorization,eTag,arrayBody);
			Exchange exchangeAgain=new Exchange { Method=exchange.Method,Uri=exchange.Uri,OperationId=exchange.OperationId };
			using HttpResponseMessage httpResponseMessage=base.Send(httpRequestMessage,CancellationToken.None);
			CheckMark(exchangeAgain,httpResponseMessage);
			SetAnswer(exchangeAgain,httpResponseMessage);
			return exchangeAgain;
		}

		private static HttpRequestMessage MakeRequest(Exchange exchange,string idempotencyKeyNew,IEnumerable<string>? authorization=null,string eTag="",byte[]? arrayBody=null) {
			HttpRequestMessage httpRequestMessage=new HttpRequestMessage(exchange.Method,exchange.Uri);
			foreach(KeyValuePair<string,IEnumerable<string>> pair in exchange.ListHeaders) {
				if(authorization!=null && Exchange.IsSigner(pair.Key)) {
					continue;
				}
				bool isNewKey=idempotencyKeyNew!="" && string.Equals(pair.Key,HEADER_IDEMPOTENCY_KEY,StringComparison.OrdinalIgnoreCase);
				bool isOtherSession=authorization!=null && string.Equals(pair.Key,HEADER_AUTHORIZATION,StringComparison.OrdinalIgnoreCase);
				bool isOtherETag=eTag!="" && string.Equals(pair.Key,HEADER_IF_MATCH,StringComparison.OrdinalIgnoreCase);
				httpRequestMessage.Headers.TryAddWithoutValidation(pair.Key,isOtherETag ? new[] { eTag } : isNewKey ? new[] { idempotencyKeyNew } : isOtherSession ? authorization! : pair.Value);
			}
			if(exchange.ArrayBody!=null) {
				httpRequestMessage.Content=MakeContent(arrayBody??exchange.ArrayBody,exchange.ListContentHeaders);
			}
			return httpRequestMessage;
		}
		#endregion Sent again
	}
}
