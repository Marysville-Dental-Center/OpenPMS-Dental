// READS-G10: where the time of one read goes. The same request on six ways, each on its own kept connection, from the whole read of the program down to a client inside the service's machine.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Runtime;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	///<summary>The header Server-Timing of an answer: where the service's time went, in milliseconds.</summary>
	public static class ServerTime {
		public static double GetMs(string header,string part) {
			Match match=Regex.Match(header,"(?:^|,) *"+Regex.Escape(part)+"(?:;[^,]*)?;dur=([0-9.]+)");
			return match.Success && double.TryParse(match.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double ms) ? ms : 0;
		}

		public static int GetCountStatements(string header) {
			Match match=Regex.Match(header,"(?:^|,) *db(?:;[^,]*)?;desc=\"?([0-9]+)");
			return match.Success ? int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture) : 0;
		}
	}

	///<summary>One way of asking, all its repeats.</summary>
	public sealed class CallPart {
		public string Way { get; set; }="";
		///<summary>Why it was not measured, "" when it was.</summary>
		public string Problem { get; set; }="";
		public double FirstMs { get; set; }
		///<summary>Of the first one, the service's own time: the rest is the program's first time (what it loads and compiles), the connection and the transfer.</summary>
		public double FirstServerMs { get; set; }
		///<summary>During the first one, the time that .NET compiled code, on all threads together, and how many methods; -1 where the request goes past the program.</summary>
		public double FirstCompileMs { get; set; }=-1;
		public long FirstCompiled { get; set; }
		public double MedianMs { get; set; }
		///<summary>Nine of ten are not slower.</summary>
		public double SlowMs { get; set; }
		///<summary>Until the answer's headers were there; 0 where that isn't seen.</summary>
		public double HeadersMs { get; set; }
		///<summary>The service's own, from Server-Timing: medians.</summary>
		public double ServerMs { get; set; }
		public double CallerMs { get; set; }
		public double WaitMs { get; set; }
		public double DbMs { get; set; }
		public int Statements { get; set; }
		///<summary>TLS handshakes for all repeats together; -1 where that isn't seen.</summary>
		public int Handshakes { get; set; }=-1;
		public long Bytes { get; set; }
		///<summary>Request IDs of the slowest and of the median one.</summary>
		public string RequestIds { get; set; }="";
	}

	///<summary>A request as the program sent it, to send it again.</summary>
	public sealed class SentRequest {
		public Uri Uri { get; set; }=new Uri("https://localhost/");
		public HttpMethod Method { get; set; }=HttpMethod.Get;
		public List<KeyValuePair<string,string>> ListHeaders { get; set; }=new List<KeyValuePair<string,string>>();
		public byte[]? ArrayBody { get; set; }
		public string ContentType { get; set; }="";

		public HttpRequestMessage ToMessage() {
			HttpRequestMessage httpRequestMessage=new HttpRequestMessage(Method,Uri) { Version=HttpVersion.Version11,VersionPolicy=HttpVersionPolicy.RequestVersionExact };
			ListHeaders.ForEach(x => httpRequestMessage.Headers.TryAddWithoutValidation(x.Key,x.Value));
			if(ArrayBody!=null) {
				httpRequestMessage.Content=new ByteArrayContent(ArrayBody);
				httpRequestMessage.Content.Headers.TryAddWithoutValidation("Content-Type",ContentType);
			}
			return httpRequestMessage;
		}
	}

	///<summary>In the process of the routed side, with a user signed in. It asks only what the read itself asks, and only the trial's own service, whose mark the recorder has seen.</summary>
	public sealed class CallParts {
		public const int COUNT_REPEATS=30;
		///<summary>Left out of the medians: the first ones open the connection and are compiled.</summary>
		public const int COUNT_WARM=3;
		public const string WAY_PROGRAM="the program's read, with the harness's recorder";
		public const string WAY_ANSWER_KEPT="the program's read, the answer from memory (our side alone)";
		public const string WAY_WITHOUT_RECORDER="the program's read, without the recorder";
		public const string WAY_HANDLER="the request alone, over the program's connection (ApiTls)";
		public const string WAY_BARE="the request alone, HttpClient as .NET makes it";
		public const string WAY_CURL_INSIDE="the request alone, curl inside the service's machine";
		private readonly TrialSettings _trialSettings;
		private readonly RequestRecorder _requestRecorder;

		public CallParts(TrialSettings trialSettings,RequestRecorder requestRecorder) {
			_trialSettings=trialSettings;
			_requestRecorder=requestRecorder;
		}

		///<param name="actionSignInAgain">Ends the session and opens another, over ApiConnection.TransportOverride of now.</param>
		public List<CallPart> Run(Func<object?> read,Action actionSignInAgain) {
			List<CallPart> listCallParts=new List<CallPart>();
			_requestRecorder.IsRecording=true;
			listCallParts.Add(MeasureRead(WAY_PROGRAM,read));
			_requestRecorder.Clear();
			read();
			SentRequest sentRequest=_requestRecorder.GetLargestSent()??throw new InvalidOperationException("The read asked the service nothing.");
			_requestRecorder.KeepAnswers=true;
			try {
				read();//keeps the answers
				listCallParts.Add(MeasureRead(WAY_ANSWER_KEPT,read));
			}
			finally {
				_requestRecorder.KeepAnswers=false;
				_requestRecorder.IsRecording=false;
			}
			listCallParts.AddRange(RunRequest(sentRequest));
			//Without the recorder the program needs a session of its own transport.
			ApiTransport? apiTransport=ApiConnection.TransportOverride;
			int countHandshakes=0;
			using(HttpClient httpClient=new HttpClient(MakeHandler(() => countHandshakes++)) { BaseAddress=_trialSettings.Address.BaseUri,Timeout=Timeout.InfiniteTimeSpan }) {
				httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OpenPmsDental");
				try {
					ApiConnection.TransportOverride=new ApiTransport(_trialSettings.Address,httpClient,null,Console.Error.WriteLine,false,TimeProvider.System,ApiConnection.FailFast);
					actionSignInAgain();
					CallPart callPart=MeasureRead(WAY_WITHOUT_RECORDER,read);
					callPart.Handshakes=countHandshakes;
					listCallParts.Insert(1,callPart);
				}
				finally {
					ApiConnection.EndSession();
					ApiConnection.TransportOverride=apiTransport;
					actionSignInAgain();
				}
			}
			return listCallParts;
		}

		///<summary>The service's health, which asks nobody who they are.</summary>
		public List<CallPart> RunHealth() {
			return RunRequest(new SentRequest { Uri=new Uri(_trialSettings.Address.BaseUri,"health") });
		}

		private List<CallPart> RunRequest(SentRequest sentRequest) {
			List<CallPart> listCallParts=new List<CallPart>();
			int countHandshakes=0;
			using(HttpClient httpClient=new HttpClient(MakeHandler(() => countHandshakes++))) {
				CallPart callPart=MeasureRequest(WAY_HANDLER,httpClient,sentRequest);
				callPart.Handshakes=countHandshakes;
				listCallParts.Add(callPart);
			}
			countHandshakes=0;
			using(HttpClient httpClient=new HttpClient(MakeBareHandler(() => countHandshakes++))) {
				CallPart callPart=MeasureRequest(WAY_BARE,httpClient,sentRequest);
				callPart.Handshakes=countHandshakes;
				listCallParts.Add(callPart);
			}
			Match match=Regex.Match(_trialSettings.PathClientCertificate,@"^\\\\wsl(?:\.localhost|\$)\\([^\\]+)\\home\\([^\\]+)\\");
			if(match.Success) {
				listCallParts.Add(MeasureCurl(WAY_CURL_INSIDE,Path.Combine(Environment.SystemDirectory,"wsl.exe"),new[] { "-d",match.Groups[1].Value,"-u",match.Groups[2].Value,"--","curl" },sentRequest,
					x => Regex.Replace(x,@"^\\\\[^\\]+\\[^\\]+","").Replace('\\','/'),"/dev/null"));
			}
			else {
				listCallParts.Add(new CallPart { Way=WAY_CURL_INSIDE,Problem="the kit's files are not in a machine of this computer" });
			}
			return listCallParts;
		}

		#region The ways
		private SocketsHttpHandler MakeHandler(Action actionHandshake) {
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(ApiServerCertificateValidator.LoadOfficeCa(_trialSettings.PathCertificateAuthority),TimeProvider.System);
			SocketsHttpHandler socketsHttpHandler=ApiTls.CreateHandler(_trialSettings.Address.Host,LoadClientCertificate(),apiServerCertificateValidator.CertificateCheck,Console.Error.WriteLine);
			RemoteCertificateValidationCallback remoteCertificateValidationCallback=socketsHttpHandler.SslOptions.RemoteCertificateValidationCallback!;
			socketsHttpHandler.SslOptions.RemoteCertificateValidationCallback=(sender,x509Certificate,x509Chain,sslPolicyErrors) => {
				actionHandshake();
				return remoteCertificateValidationCallback(sender,x509Certificate,x509Chain,sslPolicyErrors);
			};
			return socketsHttpHandler;
		}

		///<summary>Nothing set but what the service asks for: the certificates.</summary>
		private SocketsHttpHandler MakeBareHandler(Action actionHandshake) {
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(ApiServerCertificateValidator.LoadOfficeCa(_trialSettings.PathCertificateAuthority),TimeProvider.System);
			SocketsHttpHandler socketsHttpHandler=new SocketsHttpHandler { UseProxy=false };
			socketsHttpHandler.SslOptions.EnabledSslProtocols=SslProtocols.Tls13;
			socketsHttpHandler.SslOptions.ClientCertificates=new X509CertificateCollection { LoadClientCertificate() };
			socketsHttpHandler.SslOptions.RemoteCertificateValidationCallback=(sender,x509Certificate,x509Chain,sslPolicyErrors) => {
				actionHandshake();
				return apiServerCertificateValidator.CertificateCheck.Validate(_trialSettings.Address.Host,x509Certificate,x509Chain,sslPolicyErrors);
			};
			return socketsHttpHandler;
		}

		private X509Certificate2 LoadClientCertificate() {
			return X509CertificateLoader.LoadPkcs12FromFile(_trialSettings.PathClientCertificate,_trialSettings.PasswordClientCertificate);
		}

		private CallPart MeasureRead(string way,Func<object?> read) {
			List<double> listMs=new List<double>();
			List<(string requestId,string timing)> listServer=new List<(string,string)>();
			CallPart callPart=new CallPart { Way=way };
			for(int i=0;i<COUNT_WARM+COUNT_REPEATS;i++) {
				_requestRecorder.Clear();
				TimeSpan timeSpanCompiled=JitInfo.GetCompilationTime();
				long countCompiled=JitInfo.GetCompiledMethodCount();
				long ticks=Stopwatch.GetTimestamp();
				read();
				listMs.Add(Stopwatch.GetElapsedTime(ticks).TotalMilliseconds);
				if(i==0) {
					callPart.FirstCompileMs=(JitInfo.GetCompilationTime()-timeSpanCompiled).TotalMilliseconds;
					callPart.FirstCompiled=JitInfo.GetCompiledMethodCount()-countCompiled;
				}
				(string operation,string requestId,string timing) slowest=_requestRecorder.GetServerTimings().OrderByDescending(x => ServerTime.GetMs(x.timing,"total")).FirstOrDefault();
				listServer.Add((slowest.requestId??"",slowest.timing??""));
				callPart.Bytes=_requestRecorder.GetAnswerBytes().sent;
			}
			Fill(callPart,listMs,listServer);
			return callPart;
		}

		private static CallPart MeasureRequest(string way,HttpClient httpClient,SentRequest sentRequest) {
			List<double> listMs=new List<double>();
			List<double> listHeadersMs=new List<double>();
			List<(string requestId,string timing)> listServer=new List<(string,string)>();
			CallPart callPart=new CallPart { Way=way };
			byte[] arrayBuffer=new byte[81920];
			for(int i=0;i<COUNT_WARM+COUNT_REPEATS;i++) {
				using HttpRequestMessage httpRequestMessage=sentRequest.ToMessage();
				long ticks=Stopwatch.GetTimestamp();
				using HttpResponseMessage httpResponseMessage=httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead);
				listHeadersMs.Add(Stopwatch.GetElapsedTime(ticks).TotalMilliseconds);
				using Stream stream=httpResponseMessage.Content.ReadAsStream();
				callPart.Bytes=0;
				for(int count=stream.Read(arrayBuffer,0,arrayBuffer.Length);count>0;count=stream.Read(arrayBuffer,0,arrayBuffer.Length)) {
					callPart.Bytes+=count;
				}
				listMs.Add(Stopwatch.GetElapsedTime(ticks).TotalMilliseconds);
				if(!httpResponseMessage.IsSuccessStatusCode) {
					callPart.Problem="answered "+(int)httpResponseMessage.StatusCode;
					return callPart;
				}
				listServer.Add((GetHeader(httpResponseMessage,RequestRecorder.HEADER_REQUEST_ID),GetHeader(httpResponseMessage,ApiAnswerSays.HEADER_SERVER_TIMING)));
			}
			Fill(callPart,listMs,listServer);
			callPart.HeadersMs=ReadsHost.GetMedian(listHeadersMs.Skip(COUNT_WARM).ToList());
			return callPart;
		}

		private static string GetHeader(HttpResponseMessage httpResponseMessage,string name) {
			return httpResponseMessage.Headers.TryGetValues(name,out IEnumerable<string>? values) ? string.Join(",",values) : "";
		}

		///<summary>One curl for all repeats, so that it keeps its connection. What is secret goes to it over its input, never as an argument, and into no file.</summary>
		private CallPart MeasureCurl(string way,string program,string[] arrayArgs,SentRequest sentRequest,Func<string,string> funcPath,string nowhere) {
			CallPart callPart=new CallPart { Way=way };
			if(sentRequest.ArrayBody!=null) {
				callPart.Problem="a request with a body is not sent this way";
				return callPart;
			}
			StringBuilder stringBuilder=new StringBuilder("silent\nshow-error\nhttp1.1\ntlsv1.3\nnoproxy = \"*\"\ncert-type = \"P12\"\n");
			void Add(string name,string value) => stringBuilder.Append(name+" = \""+value+"\"\n");
			string Quote(string value) => value.Replace("\\","\\\\").Replace("\"","\\\"");
			Add("cert",funcPath(_trialSettings.PathClientCertificate));
			Add("pass",Quote(_trialSettings.PasswordClientCertificate));
			Add("cacert",funcPath(_trialSettings.PathCertificateAuthority));
			sentRequest.ListHeaders.ForEach(x => Add("header",Quote(x.Key+": "+x.Value)));
			Add("write-out","CALL|%{http_code}|%{num_connects}|%{time_starttransfer}|%{time_total}|%{size_download}|%header{"+RequestRecorder.HEADER_REQUEST_ID.ToLowerInvariant()+"}|%header{server-timing}\\n");
			for(int i=0;i<COUNT_WARM+COUNT_REPEATS;i++) {
				Add("url",Quote(sentRequest.Uri.AbsoluteUri));
				Add("output",nowhere);
			}
			ProcessStartInfo processStartInfo=new ProcessStartInfo(program) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true };
			arrayArgs.Concat(new[] { "-q","-K","-" }).ToList().ForEach(processStartInfo.ArgumentList.Add);
			using Process process=Process.Start(processStartInfo)!;
			StringBuilder stringBuilderError=new StringBuilder();
			process.ErrorDataReceived+=(sender,dataReceivedEventArgs) => {
				lock(stringBuilderError) {
					stringBuilderError.Append(dataReceivedEventArgs.Data+" ");
				}
			};
			process.BeginErrorReadLine();
			process.StandardInput.Write(stringBuilder.ToString());
			process.StandardInput.Close();
			List<string[]> listCalls=process.StandardOutput.ReadToEnd().Split('\n').Where(x => x.StartsWith("CALL|",StringComparison.Ordinal)).Select(x => x.TrimEnd('\r').Split('|',8)).ToList();
			process.WaitForExit();
			if(listCalls.Count!=COUNT_WARM+COUNT_REPEATS || listCalls.Any(x => x[1]!="200")) {
				lock(stringBuilderError) {
					string error=stringBuilderError.ToString().Trim();
					callPart.Problem="curl ended with "+process.ExitCode+" after "+listCalls.Count+" answers ("+string.Join(", ",listCalls.Select(x => x[1]).Distinct())+") "+error.Substring(0,Math.Min(200,error.Length));
				}
				return callPart;
			}
			static double ToMs(string seconds) => double.Parse(seconds,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture)*1000;
			Fill(callPart,listCalls.Select(x => ToMs(x[4])).ToList(),listCalls.Select(x => (x[6],x[7])).ToList());
			callPart.HeadersMs=ReadsHost.GetMedian(listCalls.Skip(COUNT_WARM).Select(x => ToMs(x[3])).ToList());
			callPart.Handshakes=listCalls.Sum(x => int.Parse(x[2],CultureInfo.InvariantCulture));
			callPart.Bytes=long.Parse(listCalls[0][5],CultureInfo.InvariantCulture);
			return callPart;
		}

		private static void Fill(CallPart callPart,List<double> listMs,List<(string requestId,string timing)> listServer) {
			List<double> listCounted=listMs.Skip(COUNT_WARM).ToList();
			callPart.FirstMs=listMs[0];
			callPart.FirstServerMs=ServerTime.GetMs(listServer[0].timing,"total");
			callPart.MedianMs=ReadsHost.GetMedian(listCounted);
			callPart.SlowMs=GetSlow(listCounted);
			List<(string requestId,string timing)> listServerCounted=listServer.Skip(COUNT_WARM).ToList();
			double GetPart(string part) => ReadsHost.GetMedian(listServerCounted.Select(x => ServerTime.GetMs(x.timing,part)).ToList());
			callPart.ServerMs=GetPart("total");
			callPart.CallerMs=GetPart("caller");
			callPart.WaitMs=GetPart("wait");
			callPart.DbMs=GetPart("db");
			callPart.Statements=listServerCounted.Max(x => ServerTime.GetCountStatements(x.timing));
			int[] arrayByTime=Enumerable.Range(0,listCounted.Count).OrderBy(x => listCounted[x]).ToArray();
			callPart.RequestIds=string.Join(", ",new[] { arrayByTime[arrayByTime.Length/2],arrayByTime[^1] }.Select(x => listServerCounted[x].requestId).Where(x => x!=""));
		}

		///<summary>Nine of ten are not slower.</summary>
		public static double GetSlow(List<double> listMs) {
			List<double> listSorted=listMs.OrderBy(x => x).ToList();
			return listSorted.Count==0 ? 0 : listSorted[(int)Math.Ceiling(listSorted.Count*0.9)-1];
		}
		#endregion The ways

		public static string Describe(string name,IEnumerable<CallPart> enumerableParts) {
			static string Tell(double ms) => ms.ToString("0.0",CultureInfo.InvariantCulture);
			return name+"\r\n"+string.Join("\r\n",new[] { "way\tfirst\tof it the service\tof it compiling (methods)\tmedian\tslowest tenth\tuntil the headers\tservice: total\tcaller\twait\tdb\tstatements\tnot the service\thandshakes\tKB\trequests (median, slowest)" }
				.Concat(enumerableParts.Select(x => x.Problem!="" ? x.Way+"\tnot measured: "+x.Problem : string.Join("\t",x.Way,Tell(x.FirstMs),x.FirstServerMs==0 ? "" : Tell(x.FirstServerMs),x.FirstCompileMs<0 ? "" : Tell(x.FirstCompileMs)+" ("+x.FirstCompiled+")",Tell(x.MedianMs),Tell(x.SlowMs),x.HeadersMs==0 ? "" : Tell(x.HeadersMs),
					string.Join("\t",x.ServerMs==0 ? new[] { "","","","","","" } : new[] { Tell(x.ServerMs),Tell(x.CallerMs),Tell(x.WaitMs),Tell(x.DbMs),x.Statements.ToString(CultureInfo.InvariantCulture),Tell(x.MedianMs-x.ServerMs) }),x.Handshakes<0 ? "" : x.Handshakes.ToString(CultureInfo.InvariantCulture),Tell(x.Bytes/1024.0),x.RequestIds))));
		}
	}
}
