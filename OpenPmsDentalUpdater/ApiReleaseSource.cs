// UPDATE-API (docs/specs/update-through-api.md): the published release as the OpenPMS API answers it, for this computer's certificate alone (getPublishedRelease, downloadReleaseFiles,
// getProgramStatus), in the place of the database's rows. What is trusted does not change with it: the signature, the known-newer rule and every file's SHA-256 are the runner's checks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;
using DataConnectionBase;

namespace OpenPmsDentalUpdater {
	///<summary>Another release was published while this one was read: begin again.</summary>
	public class ReleaseReplacedException:Exception {
		public ReleaseReplacedException():base("Another release was published meanwhile.") {
		}
	}

	///<summary>The service asked to wait for longer than an update waits.</summary>
	public class ReleaseBusyException:Exception {
		public ReleaseBusyException(string code):base(code) {
		}
	}

	///<summary>Where an update is read from: one source for the whole of it, never a part from each.</summary>
	public static class UpdaterReleaseSources {
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsApiAskedOverride;

		///<summary>Off in this build: the release that changes over turns it on, together with the program's reading.</summary>
		public static bool IsApiAsked {
			get { return FuncIsApiAskedOverride?.Invoke()??false; }
		}

		///<summary>The API when it has a release to tell of, or says that there is none. When it has not the operation yet or cannot be reached: the database, where the settings name one. Null: neither.
		///Throws ReleaseBusyException when the service says to come back later: then no other source is asked.</summary>
		public static IUpdaterDatabase? Open(Func<IUpdaterDatabase?> funcOpenApi,Func<IUpdaterDatabase?> funcOpenDatabase) {
			return (IsApiAsked ? funcOpenApi() : null)??funcOpenDatabase();
		}

		///<summary>By the settings of the program folder.</summary>
		public static IUpdaterDatabase? Open(string folderProgram,Action<string> actionLog) {
			return Open(() => ApiReleaseSource.FromProgramFolder(folderProgram,actionLog),() => {
				MySqlUpdaterDatabase? mySqlUpdaterDatabase=MySqlUpdaterDatabase.FromProgramFolder(folderProgram,out string error);
				if(mySqlUpdaterDatabase==null) {
					actionLog("no database ("+error+")");
				}
				return mySqlUpdaterDatabase;
			});
		}
	}

	///<summary>One answer of getPublishedRelease, and its archives. Not for several threads at once.</summary>
	public sealed class ApiReleaseSource:IUpdaterDatabase,IDisposable {
		///<summary>What a client asks for at once (downloadReleaseFiles).</summary>
		public const int PART_BYTES=8*1024*1024;
		///<summary>The most that a server publishes as one archive (publishReleasePart).</summary>
		public const long MAX_ARCHIVE_BYTES=512L*1024*1024;
		///<summary>Far above a real answer, whose manifest has a few hundred bytes for each file.</summary>
		private const int MAX_ANSWER_BYTES=32*1024*1024;
		private const int TRIES_OF_A_PART=5;
		private static readonly TimeSpan _timeSpanAnswer=TimeSpan.FromSeconds(30);
		private static readonly TimeSpan _timeSpanPart=TimeSpan.FromMinutes(5);
		///<summary>All waits of one update together. Somebody sits before the computer.</summary>
		private static readonly TimeSpan _timeSpanWaitMax=TimeSpan.FromMinutes(5);
		private readonly HttpClient _httpClient;
		private readonly Action<TimeSpan> _actionWait;
		private readonly Action<string> _actionLog;
		private TimeSpan _timeSpanWaited;
		private string _eTag="";
		private JsonElement _release;
		private JsonElement? _status;

		private ApiReleaseSource(HttpClient httpClient,Action<TimeSpan> actionWait,Action<string> actionLog) {
			_httpClient=httpClient;
			_actionWait=actionWait;
			_actionLog=actionLog;
		}

		///<summary>Null when the settings name no server, or the service has nothing to say to this computer (see TryOpen).</summary>
		public static ApiReleaseSource? FromProgramFolder(string folderProgram,Action<string> actionLog) {
			try {
				string pathConfig=DbConnectionConfig.GetConfigPath(folderProgram);
				string address=ApiConnectionConfig.ReadAddressFromFile(pathConfig);
				DbConnectionConfig? dbConnectionConfig=DbConnectionConfig.ReadFile(pathConfig);
				if(string.IsNullOrWhiteSpace(address) || dbConnectionConfig==null) {
					return null;
				}
				string problem=ApiConnectionConfig.GetAddressProblem(address,out string host,out int port);
				X509Certificate2? x509Certificate2Client=problem=="" ? ApiTls.FindClientCertificate(dbConnectionConfig.ClientCertThumbprint,out problem) : null;
				X509Certificate2Collection? x509Certificate2CollectionCa=x509Certificate2Client==null ? null : ApiTls.LoadOfficeCa(dbConnectionConfig.SslCa,out problem);
				ApiServerCertificateCheck? apiServerCertificateCheck=x509Certificate2CollectionCa==null ? null
					: ApiServerCertificateCheck.Create(x509Certificate2CollectionCa,TimeProvider.System,out problem);
				if(apiServerCertificateCheck==null) {
					actionLog("the OpenPMS API is not asked: "+problem);
					return null;
				}
				return TryOpen(ApiTls.CreateHttpClient(ApiConnectionConfig.GetBaseUri(host,port),x509Certificate2Client,apiServerCertificateCheck,null),Thread.Sleep,actionLog);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is System.Xml.XmlException || ex is InvalidOperationException
				|| ex is System.Security.Cryptography.CryptographicException)
			{
				actionLog("the OpenPMS API is not asked: the settings could not be read ("+ex.GetType().Name+")");
				return null;
			}
		}

		///<summary>Asks for the published release. Null, and httpClient is closed, when this service cannot be the source: it cannot be reached, does not know the operation, has no place for
		///releases, or does not know this computer. Throws ReleaseBusyException when it has a release that is not ready.</summary>
		public static ApiReleaseSource? TryOpen(HttpClient httpClient,Action<TimeSpan> actionWait,Action<string> actionLog) {
			ApiReleaseSource apiReleaseSource=new ApiReleaseSource(httpClient,actionWait,actionLog);
			bool isOpen=false;
			try {
				isOpen=apiReleaseSource.Ask();
				return isOpen ? apiReleaseSource : null;
			}
			catch(Exception ex) when(IsConnectionLost(ex) || ex is JsonException) {
				actionLog("the OpenPMS API did not say which release is published ("+ex.GetType().Name+")");
				return null;
			}
			finally {
				if(!isOpen) {
					apiReleaseSource.Dispose();
				}
			}
		}

		public void Dispose() {
			_httpClient.Dispose();
		}

		private bool Ask() {
			while(true) {
				using HttpResponseMessage httpResponseMessage=Send("programrelease",_timeSpanAnswer,null,out CancellationTokenSource cancellationTokenSource);
				using(cancellationTokenSource) {
					if(httpResponseMessage.StatusCode==HttpStatusCode.OK) {
						_release=ReadJson(httpResponseMessage,cancellationTokenSource.Token);
						if(_release.ValueKind!=JsonValueKind.Object) {
							throw new JsonException("no object");
						}
						_eTag=httpResponseMessage.Headers.ETag?.ToString()??"";
						return true;
					}
					string code=ReadCode(httpResponseMessage,cancellationTokenSource.Token);
					if(!IsWaitCode(httpResponseMessage,code)) {
						_actionLog("the OpenPMS API is no source for updates: status "+(int)httpResponseMessage.StatusCode+" "+code);
						return false;
					}
					Wait(httpResponseMessage,code);
				}
			}
		}

		#region The rows
		public string? GetPartBase64(ForkReleasePartTypeNumber partType) {
			switch(partType) {
				case ForkReleasePartTypeNumber.ProgramManifest:
					return GetText(_release,"Manifest");
				case ForkReleasePartTypeNumber.ProgramManifestSignature:
					return GetText(_release,"Signature");
				case ForkReleasePartTypeNumber.RuntimeManifest:
					return GetText(_release,"RuntimeManifest");
				case ForkReleasePartTypeNumber.ReleaseKey:
					return GetText(_release,"ReleaseKey");
				default:
					return null;
			}
		}

		///<summary>The archive in its parts, in order. Whether it is the one that the signed manifest names is checked by who asked.</summary>
		public List<string> GetSegmentsBase64(ForkReleasePartTypeNumber partType) {
			if(!_release.TryGetProperty(partType==ForkReleasePartTypeNumber.RuntimeSegment ? "Runtime" : "Program",out JsonElement archive) || archive.ValueKind!=JsonValueKind.Object) {
				return new List<string>();
			}
			string sha256=GetText(archive,"Sha256")??"";
			long size=archive.TryGetProperty("Size",out JsonElement elementSize) && elementSize.TryGetInt64(out long sizeSaid) ? sizeSaid : 0;
			if(sha256.Length!=64 || size<1 || size>MAX_ARCHIVE_BYTES || !IsHex(sha256)) {
				throw new InvalidDataException("The archive is not described as one.");
			}
			List<string> listParts=new List<string>();
			string eTag="";
			for(long offset=0;offset<size;) {
				byte[] arrayPart=GetPart(sha256,size,offset,ref eTag);
				listParts.Add(Convert.ToBase64String(arrayPart));
				offset+=arrayPart.Length;
			}
			return listParts;
		}

		public string GetPref(string prefName) {
			if(_status==null) {
				using HttpResponseMessage httpResponseMessage=Send("programstatus",_timeSpanAnswer,null,out CancellationTokenSource cancellationTokenSource);
				using(cancellationTokenSource) {
					if(httpResponseMessage.StatusCode!=HttpStatusCode.OK) {
						throw new IOException("programstatus: "+(int)httpResponseMessage.StatusCode);
					}
					_status=ReadJson(httpResponseMessage,cancellationTokenSource.Token);
				}
			}
			switch(prefName) {
				case UpdateRunner.PREF_UPDATE_IN_PROGRESS:
					return GetText(_status.Value,"UpdateComputerName")??"";
				case UpdateRunner.PREF_UPDATE_SERVER_NAME:
					return GetText(_status.Value,"UpdateServerName")??"";
				default:
					return "";
			}
		}

		public bool IsStillPublished(string manifestBase64) {
			using HttpResponseMessage httpResponseMessage=Send("programrelease",_timeSpanAnswer,x => {
				if(_eTag!="") {
					x.Headers.TryAddWithoutValidation("If-None-Match",_eTag);
				}
			},out CancellationTokenSource cancellationTokenSource);
			using(cancellationTokenSource) {
				if(httpResponseMessage.StatusCode==HttpStatusCode.NotModified) {
					return true;
				}
				if(httpResponseMessage.StatusCode==HttpStatusCode.OK && GetText(ReadJson(httpResponseMessage,cancellationTokenSource.Token),"Manifest")==manifestBase64) {
					return true;//the same release; a new release key, for example, changes the answer too
				}
				throw new ReleaseReplacedException();
			}
		}
		#endregion The rows

		#region One part
		///<summary>From offset, at most PART_BYTES. Asked for again where it stopped when the connection breaks.</summary>
		private byte[] GetPart(string sha256,long size,long offset,ref string eTag) {
			long end=Math.Min(size,offset+PART_BYTES)-1;
			string ifRange=eTag;
			for(int attempt=1;;) {
				try {
					using HttpResponseMessage httpResponseMessage=Send("programrelease/Files?Sha256="+sha256,_timeSpanPart,x => {
						x.Headers.Range=new RangeHeaderValue(offset,end);
						if(ifRange!="") {
							x.Headers.TryAddWithoutValidation("If-Range",ifRange);
						}
					},out CancellationTokenSource cancellationTokenSource);
					using(cancellationTokenSource) {
						if(httpResponseMessage.StatusCode==HttpStatusCode.NotFound) {
							throw new ReleaseReplacedException();
						}
						if(httpResponseMessage.StatusCode==HttpStatusCode.PartialContent || (httpResponseMessage.StatusCode==HttpStatusCode.OK && offset==0 && end==size-1)) {
							ContentRangeHeaderValue? contentRange=httpResponseMessage.Content.Headers.ContentRange;
							if(httpResponseMessage.StatusCode==HttpStatusCode.PartialContent && (contentRange?.From!=offset || contentRange.To!=end || contentRange.Length!=size)) {
								throw new InvalidDataException("Another part than the one asked for.");
							}
							byte[] arrayPart=ReadBytes(httpResponseMessage,(int)(end-offset+1),cancellationTokenSource.Token);
							if(arrayPart.Length!=end-offset+1) {
								throw new IOException("The part broke off.");
							}
							eTag=httpResponseMessage.Headers.ETag?.ToString()??"";
							return arrayPart;
						}
						string code=ReadCode(httpResponseMessage,cancellationTokenSource.Token);
						if(!IsWaitCode(httpResponseMessage,code)) {
							throw new InvalidDataException("downloadReleaseFiles: "+(int)httpResponseMessage.StatusCode+" "+code);
						}
						Wait(httpResponseMessage,code);
					}
				}
				catch(Exception ex) when(attempt<TRIES_OF_A_PART && IsConnectionLost(ex)) {
					_actionLog("download: broke off at "+offset.ToString(CultureInfo.InvariantCulture)+", try "+attempt+" ("+ex.GetType().Name+")");
					Wait(TimeSpan.FromSeconds(Math.Pow(2,attempt-1)),"");
					attempt++;
				}
				catch(Exception ex) when(ex is OperationCanceledException || ex is HttpRequestException) {
					throw new IOException("The download broke off.",ex);
				}
			}
		}

		private static bool IsHex(string text) {
			foreach(char c in text) {
				if((c<'0' || c>'9') && (c<'a' || c>'f')) {
					return false;
				}
			}
			return true;
		}
		#endregion One part

		#region The connection
		private HttpResponseMessage Send(string path,TimeSpan timeSpan,Action<HttpRequestMessage>? actionHeaders,out CancellationTokenSource cancellationTokenSource) {
			cancellationTokenSource=new CancellationTokenSource(timeSpan);
			using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Get,path);
			httpRequestMessage.Version=HttpVersion.Version11;
			httpRequestMessage.VersionPolicy=HttpVersionPolicy.RequestVersionExact;
			httpRequestMessage.Headers.UserAgent.ParseAdd("OpenPmsDentalUpdater");
			actionHeaders?.Invoke(httpRequestMessage);
			try {
				return _httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSource.Token);
			}
			catch {
				cancellationTokenSource.Dispose();
				throw;
			}
		}

		private static bool IsConnectionLost(Exception ex) {
			return ex is HttpRequestException || ex is OperationCanceledException || (ex is IOException && !(ex is InvalidDataException));
		}

		private static bool IsWaitCode(HttpResponseMessage httpResponseMessage,string code) {
			return httpResponseMessage.StatusCode==HttpStatusCode.ServiceUnavailable && (code=="release_not_ready" || code=="busy");
		}

		private void Wait(HttpResponseMessage httpResponseMessage,string code) {
			TimeSpan timeSpan=httpResponseMessage.Headers.RetryAfter?.Delta??TimeSpan.FromSeconds(5);
			//A little longer by chance, so that the computers of a practice don't come back together.
			Wait(timeSpan+TimeSpan.FromMilliseconds(Random.Shared.Next(0,2000)),code);
		}

		private void Wait(TimeSpan timeSpan,string code) {
			_timeSpanWaited+=timeSpan;
			if(_timeSpanWaited>_timeSpanWaitMax) {
				throw new ReleaseBusyException(code);
			}
			_actionWait(timeSpan);
		}

		private static byte[] ReadBytes(HttpResponseMessage httpResponseMessage,int countMax,CancellationToken cancellationToken) {
			using Stream stream=httpResponseMessage.Content.ReadAsStream(cancellationToken);
			using CancellationTokenRegistration cancellationTokenRegistration=cancellationToken.Register(httpResponseMessage.Dispose);
			using MemoryStream memoryStream=new MemoryStream();
			byte[] arrayBuffer=new byte[81920];
			while(true) {
				int count;
				try {
					count=stream.Read(arrayBuffer,0,arrayBuffer.Length);
				}
				catch(ObjectDisposedException ex) {//the time was up
					throw new IOException("The answer took too long.",ex);
				}
				if(count==0) {
					return memoryStream.ToArray();
				}
				if(memoryStream.Length+count>countMax) {
					throw new InvalidDataException("The answer is longer than it may be.");
				}
				memoryStream.Write(arrayBuffer,0,count);
			}
		}

		private static JsonElement ReadJson(HttpResponseMessage httpResponseMessage,CancellationToken cancellationToken) {
			using JsonDocument jsonDocument=JsonDocument.Parse(ReadBytes(httpResponseMessage,MAX_ANSWER_BYTES,cancellationToken));
			return jsonDocument.RootElement.Clone();
		}

		///<summary>The code of a refusal, for the log and for the decision to wait: letters, digits and underscores only.</summary>
		private static string ReadCode(HttpResponseMessage httpResponseMessage,CancellationToken cancellationToken) {
			try {
				JsonElement jsonElement=ReadJson(httpResponseMessage,cancellationToken);
				return jsonElement.ValueKind==JsonValueKind.Object ? ApiTls.CleanCode(GetText(jsonElement,"code")??"",64,true) : "";
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidDataException) {
				return "";
			}
		}

		private static string? GetText(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement value) && value.ValueKind==JsonValueKind.String ? value.GetString() : null;
		}
		#endregion The connection
	}
}
