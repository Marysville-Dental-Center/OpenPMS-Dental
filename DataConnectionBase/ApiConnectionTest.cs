// The connection settings tool's Test of the OpenPMS API connection: no signed-in user, so it checks the connection itself. Package API-0b
// (docs/specs/openpms-api-mode.md, section 3.9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;

namespace DataConnectionBase {
	///<summary>What Test found: whether the API answered as healthy, and the lines to show (every text from the server bounded and without control
	///characters).</summary>
	public sealed class ApiConnectionTestResult {
		public bool IsOk;
		public List<string> ListLines=new List<string>();
		///<summary>AskProgramStatus only: what the server says of the practice; null without an answer.</summary>
		public ApiProgramStatusSaid ProgramStatus;

		public string GetText() {
			return string.Join(Environment.NewLine,ListLines);
		}
	}

	///<summary>The part of getProgramStatus that says whether a server serves a practice. "" for what it has not stored.</summary>
	public sealed class ApiProgramStatusSaid {
		public string SchemaLevel="";
		///<summary>The release that is published in the practice's database.</summary>
		public string ReleaseVersion="";
		///<summary>An update is running on this computer.</summary>
		public string UpdateComputerName="";
		public bool IsUpdateFailed;
	}

	///<summary>Test of the connection settings tool's OpenPMS API section (3.9), before anyone signs in to the program: the address rules
	///(ApiConnectionConfig), this computer's client certificate and the office CA (ApiTls), TLS 1.3 with both certificates on a client of its own
	///(disposed after), and GET /health (a 503 with the health answer says which part the API needs is down). It never opens a session. Synchronous:
	///the window runs it on a background thread.</summary>
	public static class ApiConnectionTest {
		public static readonly TimeSpan DefaultTimeout=TimeSpan.FromSeconds(20);
		///<summary>The largest health answer read; a larger one is refused as a whole.</summary>
		public const int MaxAnswerBytes=64*1024;
		///<summary>The largest answer of getProgramStatus read: it carries the published release's list of files.</summary>
		private const int MaxStatusBytes=4*1024*1024;
		///<summary>The most dependencies a 503 lists.</summary>
		private const int MaxDependenciesShown=10;

		///<summary>Test with this computer's settings: the client certificate by thumbprint (ClientCertThumbprint) in LocalMachine\My and the office CA
		///file (SslCa). Never throws for what the settings or the server do: every failure is a line of the result.</summary>
		public static ApiConnectionTestResult TestThisComputer(string addressText,string thumbprint,string officeCaPath) {
			ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
			string problem=ApiConnectionConfig.GetAddressProblem(addressText,out _,out _);
			if(problem!="") {
				apiConnectionTestResult.ListLines.Add(problem);
				return apiConnectionTestResult;
			}
			X509Certificate2 x509Certificate2Client=ApiTls.FindClientCertificate(thumbprint,out problem);
			if(x509Certificate2Client==null) {
				apiConnectionTestResult.ListLines.Add(problem);
				return apiConnectionTestResult;
			}
			using(x509Certificate2Client) {
				X509Certificate2Collection x509Certificate2CollectionCa=ApiTls.LoadOfficeCa(officeCaPath,out problem);
				if(x509Certificate2CollectionCa==null) {
					apiConnectionTestResult.ListLines.Add(problem);
					return apiConnectionTestResult;
				}
				ApiConnectionTestResult apiConnectionTestResultTest=Test(addressText,x509Certificate2Client,x509Certificate2CollectionCa,TimeProvider.System,
					DefaultTimeout);
				if(string.IsNullOrWhiteSpace(officeCaPath)) {
					//CA-GPO: say where the office CA came from, as the settings window does.
					apiConnectionTestResultTest.ListLines.Insert(0,"The office CA is from Group Policy: "
						+OfficeCaGroupPolicy.Describe(x509Certificate2CollectionCa.Cast<X509Certificate2>().ToList())+".");
				}
				return apiConnectionTestResultTest;
			}
		}

		///<summary>Test with the certificates given (the tests make their own). Never throws for what the server does.</summary>
		public static ApiConnectionTestResult Test(string addressText,X509Certificate2 x509Certificate2Client,X509Certificate2Collection x509Certificate2CollectionCa,
			TimeProvider timeProvider,TimeSpan timeout)
		{
			return Ask(addressText,x509Certificate2Client,x509Certificate2CollectionCa,timeProvider,timeout,"health",MaxAnswerBytes,(apiConnectionTestResult,address,status,mediaType,arrayAnswer) => {
				apiConnectionTestResult.ListLines.Add("Connected to "+address+" over TLS 1.3: the server's certificate is from the office CA, and the "
					+"server accepted this computer's certificate.");
				ReadHealth(apiConnectionTestResult,address,status,mediaType,arrayAnswer);
			});
		}

		///<summary>PUBLIC-INSTALL (docs/specs/public-install.md, section 1): what the server says of the practice's program and database (getProgramStatus), which it answers to the certificate alone. IsOk and the
		///answer in ProgramStatus, or the reason in ListLines. Never throws for what the server does.</summary>
		public static ApiConnectionTestResult AskProgramStatus(string addressText,X509Certificate2 x509Certificate2Client,X509Certificate2Collection x509Certificate2CollectionCa,TimeProvider timeProvider,
			TimeSpan timeout)
		{
			return Ask(addressText,x509Certificate2Client,x509Certificate2CollectionCa,timeProvider,timeout,"programstatus",MaxStatusBytes,ReadProgramStatus);
		}

		///<summary>One GET with both certificates. actionRead(result, address, status, media type, answer; null when it was too large).</summary>
		private static ApiConnectionTestResult Ask(string addressText,X509Certificate2 x509Certificate2Client,X509Certificate2Collection x509Certificate2CollectionCa,TimeProvider timeProvider,TimeSpan timeout,
			string path,int maxBytes,Action<ApiConnectionTestResult,string,int,string,byte[]> actionRead)
		{
			ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
			string problem=ApiConnectionConfig.GetAddressProblem(addressText,out string host,out int port);
			if(problem!="") {
				apiConnectionTestResult.ListLines.Add(problem);
				return apiConnectionTestResult;
			}
			ApiServerCertificateCheck apiServerCertificateCheck=ApiServerCertificateCheck.Create(x509Certificate2CollectionCa,timeProvider,out problem);
			if(apiServerCertificateCheck==null) {
				apiConnectionTestResult.ListLines.Add(problem);
				return apiConnectionTestResult;
			}
			string address=ApiConnectionConfig.Format(host,port);
			using(HttpClient httpClient=ApiTls.CreateHttpClient(ApiConnectionConfig.GetBaseUri(host,port),x509Certificate2Client,apiServerCertificateCheck,null))
			using(CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(timeout))
			using(HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Get,path)) {
				httpRequestMessage.Version=System.Net.HttpVersion.Version11;
				httpRequestMessage.VersionPolicy=HttpVersionPolicy.RequestVersionExact;
				httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
				httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));
				HttpResponseMessage httpResponseMessage;
				try {
					httpResponseMessage=httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead,cancellationTokenSource.Token);
				}
				catch(HttpRequestException ex) {
					apiConnectionTestResult.ListLines.Add(DescribeFailure(ex,address,apiServerCertificateCheck));
					return apiConnectionTestResult;
				}
				catch(OperationCanceledException) {
					apiConnectionTestResult.ListLines.Add(GetLineTimedOut(address,timeout));
					return apiConnectionTestResult;
				}
				using(httpResponseMessage) {
					byte[] arrayAnswer;
					try {
						using(cancellationTokenSource.Token.Register(() => httpResponseMessage.Dispose())) {
							arrayAnswer=ReadBounded(httpResponseMessage,maxBytes,cancellationTokenSource.Token);
						}
					}
					catch(Exception ex) when(ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is HttpRequestException) {
						apiConnectionTestResult.ListLines.Add(cancellationTokenSource.IsCancellationRequested ? GetLineTimedOut(address,timeout)
							: "The OpenPMS API at "+address+" stopped while answering.");
						return apiConnectionTestResult;
					}
					actionRead(apiConnectionTestResult,address,(int)httpResponseMessage.StatusCode,httpResponseMessage.Content.Headers.ContentType?.MediaType??"",arrayAnswer);
				}
			}
			return apiConnectionTestResult;
		}

		private static string GetLineTimedOut(string address,TimeSpan timeout) {
			return "The OpenPMS API at "+address+" did not answer within "+(int)timeout.TotalSeconds+" seconds.";
		}

		///<summary>Why no answer came. TLS 1.3 checks the client's certificate after the client has accepted the server's, so a server that refuses this
		///computer's certificate ends a connection whose handshake looked done: an I/O failure after the server's certificate passed.</summary>
		private static string DescribeFailure(HttpRequestException httpRequestException,string address,ApiServerCertificateCheck apiServerCertificateCheck) {
			bool isAfterServerAccepted=apiServerCertificateCheck.CountChecks>0 && apiServerCertificateCheck.RefusalLast=="";
			if(isAfterServerAccepted && (httpRequestException.InnerException is IOException
				|| httpRequestException.InnerException is System.Security.Authentication.AuthenticationException))
			{
				return "The OpenPMS API at "+address+" ended the secure connection after its own certificate was accepted: it did not accept this "
					+"computer's certificate (not from the CA it trusts, or not registered as a workstation client).";
			}
			return ApiTls.DescribeConnectionFailure(httpRequestException,address,apiServerCertificateCheck,out _,out _);
		}

		private static byte[] ReadBounded(HttpResponseMessage httpResponseMessage,int maxBytes,CancellationToken cancellationToken) {
			long? lengthDeclared=httpResponseMessage.Content.Headers.ContentLength;
			if(lengthDeclared>maxBytes) {
				return null;
			}
			using(Stream stream=httpResponseMessage.Content.ReadAsStream(cancellationToken))
			using(MemoryStream memoryStream=new MemoryStream()) {
				byte[] arrayBuffer=new byte[8192];
				while(true) {
					int countRead=stream.Read(arrayBuffer,0,arrayBuffer.Length);
					if(countRead==0) {
						break;
					}
					if(memoryStream.Length+countRead>maxBytes) {
						return null;
					}
					memoryStream.Write(arrayBuffer,0,countRead);
				}
				return memoryStream.ToArray();
			}
		}

		///<summary>The health answer (200, or 503 with the health body), or what the status says. arrayAnswer is null when the answer was too large.
		///</summary>
		private static void ReadHealth(ApiConnectionTestResult apiConnectionTestResult,string address,int status,string mediaType,byte[] arrayAnswer) {
			bool isJson=string.Equals(mediaType,"application/json",StringComparison.OrdinalIgnoreCase)
				|| string.Equals(mediaType,"application/problem+json",StringComparison.OrdinalIgnoreCase);
			if(arrayAnswer==null) {
				apiConnectionTestResult.ListLines.Add("The server at "+address+" answered with more than "+MaxAnswerBytes/1024+" KB, which the OpenPMS API's "
					+"health answer never is.");
				return;
			}
			JsonDocument jsonDocument=null;
			if(isJson && arrayAnswer.Length>0) {
				try {
					jsonDocument=JsonDocument.Parse(arrayAnswer,new JsonDocumentOptions { MaxDepth=16 });
				}
				catch(JsonException) {
					jsonDocument=null;
				}
			}
			using(jsonDocument) {
				JsonElement jsonElementRoot=jsonDocument==null ? default(JsonElement) : jsonDocument.RootElement;
				bool isObject=jsonDocument!=null && jsonElementRoot.ValueKind==JsonValueKind.Object;
				if((status==200 || status==503) && isObject && jsonElementRoot.TryGetProperty("Status",out JsonElement jsonElementStatus)
					&& jsonElementStatus.ValueKind==JsonValueKind.String)
				{
					string statusHealth=ApiTls.CleanText(jsonElementStatus.GetString(),20);
					if(status==200) {
						apiConnectionTestResult.ListLines.Add("The OpenPMS API answers: its health is "+statusHealth+".");
						apiConnectionTestResult.IsOk=true;
						return;
					}
					List<string> listDown=GetDependenciesDown(jsonElementRoot);
					apiConnectionTestResult.ListLines.Add("The OpenPMS API answers, but its health is "+statusHealth+": "+(listDown.Count==0 ? "it names no part."
						: "a part it needs is not working: "+string.Join(", ",listDown)+"."));
					return;
				}
				string code="";
				string title="";
				if(isObject) {
					code=ApiTls.CleanCode(GetString(jsonElementRoot,"code"),80,true);
					title=ApiTls.CleanText(GetString(jsonElementRoot,"title"),300);
				}
				if((status==401 || status==403) && ApiTls.IsCertificateNotRegistered(code)) {
					apiConnectionTestResult.ListLines.Add("The OpenPMS API has not registered this computer's certificate as a workstation client. Register its "
						+"SHA-256 fingerprint (shown above) with the API.");
					return;
				}
				if(status==401 || status==403) {
					apiConnectionTestResult.ListLines.Add("The OpenPMS API refused this computer (status "+status+(code=="" ? "" : ", "+code)+")"
						+(title=="" ? "." : ": "+title));
					return;
				}
				if(status==404) {
					apiConnectionTestResult.ListLines.Add("The server at "+address+" answered, but has no OpenPMS API under /api/v1/ (status 404).");
					return;
				}
				if(status==200 || status==503) {
					apiConnectionTestResult.ListLines.Add("The server at "+address+" answered, but not with the OpenPMS API's health answer.");
					return;
				}
				apiConnectionTestResult.ListLines.Add("The OpenPMS API answered GET /health with status "+status+(title=="" ? "." : ": "+title));
			}
		}

		private static void ReadProgramStatus(ApiConnectionTestResult apiConnectionTestResult,string address,int status,string mediaType,byte[] arrayAnswer) {
			if(status==401 || status==403) {
				apiConnectionTestResult.ListLines.Add("The server at "+address+" does not know this computer: its certificate is not registered there.");
				return;
			}
			if(status==200 && arrayAnswer!=null) {
				try {
					using(JsonDocument jsonDocument=JsonDocument.Parse(arrayAnswer,new JsonDocumentOptions { MaxDepth=16 })) {
						JsonElement jsonElement=jsonDocument.RootElement;
						if(jsonElement.ValueKind==JsonValueKind.Object && jsonElement.TryGetProperty("SchemaLevel",out _)) {
							apiConnectionTestResult.ProgramStatus=new ApiProgramStatusSaid { SchemaLevel=ApiTls.CleanText(GetString(jsonElement,"SchemaLevel"),20),ReleaseVersion=ApiTls.CleanText(GetString(jsonElement,"ReleaseVersion"),20),
								UpdateComputerName=ApiTls.CleanText(GetString(jsonElement,"UpdateComputerName"),80),
								IsUpdateFailed=jsonElement.TryGetProperty("IsUpdateFailed",out JsonElement jsonElementFailed) && jsonElementFailed.ValueKind==JsonValueKind.True };
							apiConnectionTestResult.IsOk=true;
							return;
						}
					}
				}
				catch(JsonException) {
					//said below
				}
			}
			apiConnectionTestResult.ListLines.Add("What answers at "+address+" is not an OpenPMS API server for this version (status "+status+").");
		}

		private static List<string> GetDependenciesDown(JsonElement jsonElementRoot) {
			List<string> listDown=new List<string>();
			if(!jsonElementRoot.TryGetProperty("Dependencies",out JsonElement jsonElementDependencies) || jsonElementDependencies.ValueKind!=JsonValueKind.Array) {
				return listDown;
			}
			foreach(JsonElement jsonElementDependency in jsonElementDependencies.EnumerateArray()) {
				if(jsonElementDependency.ValueKind!=JsonValueKind.Object) {
					continue;
				}
				string statusDependency=ApiTls.CleanText(GetString(jsonElementDependency,"Status"),20);
				if(statusDependency=="Ok") {
					continue;
				}
				if(listDown.Count==MaxDependenciesShown) {
					listDown.Add("and more");
					break;
				}
				listDown.Add(ApiTls.CleanText(GetString(jsonElementDependency,"Name"),40)+" ("+(statusDependency=="" ? "?" : statusDependency)+")");
			}
			return listDown;
		}

		private static string GetString(JsonElement jsonElement,string name) {
			if(jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) && jsonElementValue.ValueKind==JsonValueKind.String) {
				return jsonElementValue.GetString();
			}
			return "";
		}
	}
}
