// The TLS side of the OpenPMS API connection, shared by the program (OpenPmsDentalBusiness/Api) and the connection settings tool's Test: this
// computer's client certificate and its SHA-256 fingerprint, the office CA, the check of the server's certificate, the HTTP handler of 3.3, why a
// connection failed, and the server's texts made safe to show. In DataConnectionBase because the connection settings tool references only CodeBase
// and DataConnectionBase. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3, 3.4 and 3.11), moved here by API-0b (section 3.9).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DataConnectionBase {
	///<summary>This computer's side of the API connection's TLS (3.4): the client certificate the database connection uses (owner, 2026-11-29: "All work
	///stations share the same cert. Same as for db cert"), the office CA file, the HTTP handler, and the texts of a failure. Nothing here keeps state.
	///</summary>
	public static class ApiTls {
		public static readonly TimeSpan ConnectTimeout=TimeSpan.FromSeconds(10);
		///<summary>READS-G, G2 (docs/specs/api-reads.md, 5.2): a connection is kept while the program is in use, so that the first click after a pause pays no new handshake (22 to 29 ms). Unused for
		///this long, it is closed.</summary>
		public static readonly TimeSpan ConnectionIdleTimeout=TimeSpan.FromHours(1);
		///<summary>No connection is older than a session can be: a new one checks the server's certificate again.</summary>
		public static readonly TimeSpan ConnectionLifetime=TimeSpan.FromHours(12);
		///<summary>Windows asks an unused connection after this many seconds whether the server is still there, and again every KeepAliveIntervalSeconds, KeepAliveRetries times. So one that died while the
		///network was away is gone after some 40 seconds, and a later click does not wait for its time limit on it.</summary>
		public const int KeepAliveSeconds=30;
		public const int KeepAliveIntervalSeconds=3;
		public const int KeepAliveRetries=3;
		///<summary>The largest office CA file read (PEM).</summary>
		public const int MaxCaFileBytes=1024*1024;
		///<summary>The problem code of a 403 that says the API has not registered this computer's certificate as a workstation client (3.3).</summary>
		public const string CodeClientNotTrusted="client_not_trusted_for_users";
		///<summary>API-PIN2 (3.12): the problem code of a 403 that says no client is registered by this computer's certificate at all (no certificate
		///registers itself).</summary>
		public const string CodeClientUnregistered="client_unregistered";

		///<summary>Whether a 401 or 403 code says the API has not registered this computer's certificate (as a workstation client, or at all).</summary>
		public static bool IsCertificateNotRegistered(string code) {
			return code==CodeClientNotTrusted || code==CodeClientUnregistered;
		}

		#region The client certificate
		///<summary>The certificate with thumbprint in LocalMachine\My, with its private key; null with the reason in problem when no thumbprint is set,
		///no such certificate is there, it has no private key, or the store cannot be read. The caller disposes it.</summary>
		public static X509Certificate2 FindClientCertificate(string thumbprint,out string problem) {
			problem="";
			string thumbprintNormal=DbConnectionConfig.NormalizeThumbprint(thumbprint);
			if(thumbprintNormal=="") {
				problem="This computer has no client certificate (ClientCertThumbprint). The OpenPMS API knows a computer by it.";
				return null;
			}
			X509Certificate2 x509Certificate2Found=null;
			try {
				using(X509Store x509Store=new X509Store(StoreName.My,StoreLocation.LocalMachine)) {
					x509Store.Open(OpenFlags.ReadOnly|OpenFlags.OpenExistingOnly);
					X509Certificate2Collection x509Certificate2Collection=x509Store.Certificates.Find(X509FindType.FindByThumbprint,thumbprintNormal,false);
					foreach(X509Certificate2 x509Certificate2 in x509Certificate2Collection) {
						if(x509Certificate2Found==null && x509Certificate2.HasPrivateKey) {
							x509Certificate2Found=x509Certificate2;
							continue;
						}
						x509Certificate2.Dispose();
					}
				}
			}
			catch(CryptographicException ex) {
				x509Certificate2Found?.Dispose();
				problem="This computer's certificate store cannot be read: "+ex.Message;
				return null;
			}
			if(x509Certificate2Found==null) {
				problem="The client certificate "+thumbprintNormal+" is not in this computer's certificate store (Local Computer, Personal) with its "
					+"private key.";
			}
			return x509Certificate2Found;
		}

		///<summary>The SHA-256 fingerprint of the certificate, which the API registers as the office's workstation client: lower-case hex.</summary>
		public static string GetSha256(X509Certificate2 x509Certificate2) {
			byte[] arrayHash;
			using(SHA256 sha256=SHA256.Create()) {
				arrayHash=sha256.ComputeHash(x509Certificate2.RawData);
			}
			StringBuilder stringBuilder=new StringBuilder(arrayHash.Length*2);
			foreach(byte b in arrayHash) {
				stringBuilder.Append(b.ToString("x2",CultureInfo.InvariantCulture));
			}
			return stringBuilder.ToString();
		}

		///<summary>The SHA-256 fingerprint of the certificate with thumbprint in LocalMachine\My, or "" with the reason in problem.</summary>
		public static string GetSha256(string thumbprint,out string problem) {
			X509Certificate2 x509Certificate2=FindClientCertificate(thumbprint,out problem);
			if(x509Certificate2==null) {
				return "";
			}
			using(x509Certificate2) {
				return GetSha256(x509Certificate2);
			}
		}

		///<summary>A fingerprint in groups of eight, so it wraps and can be read out.</summary>
		public static string GroupHex(string hex) {
			StringBuilder stringBuilder=new StringBuilder();
			string text=hex??"";
			for(int i=0;i<text.Length;i+=8) {
				if(i>0) {
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(text.Substring(i,Math.Min(8,text.Length-i)));
			}
			return stringBuilder.ToString();
		}
		#endregion The client certificate

		#region The office CA
		///<summary>The office CA certificates in the PEM file at path (DataConnection.OfficeCaPath), or with no path the root certificates Group
		///Policy gives this computer (CA-GPO); null with the reason in problem when the file is missing, too large, unreadable, or holds no
		///certificate, or there is no file and Group Policy gives no root.</summary>
		public static X509Certificate2Collection LoadOfficeCa(string path,out string problem) {
			problem="";
			if(string.IsNullOrWhiteSpace(path)) {
				List<X509Certificate2> listRoots=OfficeCaGroupPolicy.ReadRoots(out problem);
				if(problem!="") {
					problem="The office CA for the OpenPMS API: "+problem+".";
					return null;
				}
				if(listRoots.Count==0) {
					problem=OfficeCaGroupPolicy.MESSAGE_NONE;
					return null;
				}
				return new X509Certificate2Collection(listRoots.ToArray());
			}
			string pathTrimmed=path.Trim();
			try {
				FileInfo fileInfo=new FileInfo(pathTrimmed);
				if(!fileInfo.Exists) {
					problem="The office CA certificate file "+pathTrimmed+" does not exist.";
					return null;
				}
				if(fileInfo.Length>MaxCaFileBytes) {
					problem="The office CA certificate file "+pathTrimmed+" is larger than 1 MB.";
					return null;
				}
				X509Certificate2Collection x509Certificate2Collection=new X509Certificate2Collection();
				x509Certificate2Collection.ImportFromPemFile(pathTrimmed);
				if(x509Certificate2Collection.Count==0) {
					problem="The office CA certificate file "+pathTrimmed+" holds no certificate.";
					return null;
				}
				return x509Certificate2Collection;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException) {
				problem="The office CA certificate file "+pathTrimmed+" cannot be read: "+ex.Message;
				return null;
			}
		}
		#endregion The office CA

		#region HTTP
		///<summary>The handler of 3.3: TLS 1.3 only, the client certificate presented, the server's certificate checked by apiServerCertificateCheck for
		///host (whatever a request says: only the configured server is requested), no proxy, no redirects, no cookies, no decompression (ApiTransport
		///unpacks what it asked for), ConnectTimeout to connect, connections kept while the program is in use (ConnectionIdleTimeout). A refusal is passed to actionLog with its reason.</summary>
		public static SocketsHttpHandler CreateHandler(string host,X509Certificate2 x509Certificate2Client,ApiServerCertificateCheck apiServerCertificateCheck,
			Action<string> actionLog)
		{
			SocketsHttpHandler socketsHttpHandler=new SocketsHttpHandler();
			socketsHttpHandler.UseProxy=false;
			socketsHttpHandler.AllowAutoRedirect=false;
			socketsHttpHandler.UseCookies=false;
			socketsHttpHandler.AutomaticDecompression=DecompressionMethods.None;
			socketsHttpHandler.ConnectTimeout=ConnectTimeout;
			socketsHttpHandler.PooledConnectionLifetime=ConnectionLifetime;
			socketsHttpHandler.PooledConnectionIdleTimeout=ConnectionIdleTimeout;
			socketsHttpHandler.ConnectCallback=ConnectAsync;
			socketsHttpHandler.MaxResponseHeadersLength=64;//kilobytes
			SslClientAuthenticationOptions sslClientAuthenticationOptions=new SslClientAuthenticationOptions();
			sslClientAuthenticationOptions.EnabledSslProtocols=SslProtocols.Tls13;
			sslClientAuthenticationOptions.CertificateRevocationCheckMode=X509RevocationMode.NoCheck;
			sslClientAuthenticationOptions.ClientCertificates=new X509CertificateCollection { x509Certificate2Client };
			sslClientAuthenticationOptions.RemoteCertificateValidationCallback=(sender,x509Certificate,x509Chain,sslPolicyErrors) => {
				bool isValid=apiServerCertificateCheck.Validate(host,x509Certificate,x509Chain,sslPolicyErrors);
				if(!isValid && actionLog!=null) {
					actionLog("The OpenPMS API server's certificate was refused: "+apiServerCertificateCheck.RefusalLast);
				}
				return isValid;
			};
			socketsHttpHandler.SslOptions=sslClientAuthenticationOptions;
			return socketsHttpHandler;
		}

		///<summary>Connects as the handler itself does, and has Windows watch the connection while it is unused.</summary>
		private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext socketsHttpConnectionContext,CancellationToken cancellationToken) {
			Socket socket=new Socket(SocketType.Stream,ProtocolType.Tcp);
			try {
				socket.NoDelay=true;
				WatchWhileUnused(socket);
				await socket.ConnectAsync(socketsHttpConnectionContext.DnsEndPoint,cancellationToken).ConfigureAwait(false);
				return new NetworkStream(socket,ownsSocket:true);
			}
			catch {
				socket.Dispose();
				throw;
			}
		}

		///<summary>KeepAliveSeconds and what follows, for this connection.</summary>
		public static void WatchWhileUnused(Socket socket) {
			socket.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.KeepAlive,true);
			socket.SetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveTime,KeepAliveSeconds);
			socket.SetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveInterval,KeepAliveIntervalSeconds);
			socket.SetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveRetryCount,KeepAliveRetries);
		}

		///<summary>An HttpClient on CreateHandler for baseUri (https://host:port/api/v1/, ApiConnectionConfig.GetBaseUri), its own timeout infinite (each
		///call has its own).</summary>
		public static HttpClient CreateHttpClient(Uri baseUri,X509Certificate2 x509Certificate2Client,ApiServerCertificateCheck apiServerCertificateCheck,
			Action<string> actionLog)
		{
			HttpClient httpClient=new HttpClient(CreateHandler(baseUri.Host,x509Certificate2Client,apiServerCertificateCheck,actionLog),disposeHandler:true);
			httpClient.Timeout=System.Threading.Timeout.InfiniteTimeSpan;
			httpClient.BaseAddress=baseUri;
			httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OpenPmsDental");
			return httpClient;
		}

		///<summary>Why a request to the API at address got no answer, for the user: the server's certificate refused (with its reason), the secure
		///connection refused by the server or without TLS 1.3, the name not found, or not answering. reason is for the log only; isRetryable says the
		///connection failed before anything was sent or answered.</summary>
		public static string DescribeConnectionFailure(HttpRequestException httpRequestException,string address,ApiServerCertificateCheck apiServerCertificateCheck,
			out string reason,out bool isRetryable)
		{
			reason="";
			isRetryable=false;
			Exception exceptionInner=httpRequestException.InnerException;
			if(exceptionInner is AuthenticationException) {
				string refusal=apiServerCertificateCheck==null ? "" : apiServerCertificateCheck.RefusalLast;
				if(refusal!="") {
					reason=refusal;
					return "The OpenPMS API server's certificate was refused: "+refusal;
				}
				reason="tls: "+exceptionInner.Message;
				if(apiServerCertificateCheck!=null && apiServerCertificateCheck.CountChecks==0) {
					//The handshake ended before the server showed its certificate: no TLS 1.3 on one side.
					return "The secure connection to the OpenPMS API at "+address+" failed before the server showed its certificate: the server, or this "
						+"computer's Windows, does not offer TLS 1.3 (the OpenPMS API needs Windows 11 or Windows Server 2022 and later).";
				}
				return "The secure connection to the OpenPMS API at "+address+" failed: the server did not accept this computer's certificate, or it does "
					+"not offer TLS 1.3.";
			}
			SocketException socketException=FindInner<SocketException>(httpRequestException);
			if(socketException!=null && socketException.SocketErrorCode==SocketError.HostNotFound) {
				reason="dns";
				return "The name "+address+" of the OpenPMS API is not found on the network.";
			}
			isRetryable=true;
			return "The OpenPMS API at "+address+" is not answering.";
		}

		private static T FindInner<T>(Exception exception) where T:Exception {
			for(Exception exceptionInner=exception;exceptionInner!=null;exceptionInner=exceptionInner.InnerException) {
				T found=exceptionInner as T;
				if(found!=null) {
					return found;
				}
			}
			return null;
		}
		#endregion HTTP

		#region The server's texts
		///<summary>A text from the server for the user: control characters removed, at most maxLength characters.</summary>
		public static string CleanText(string text,int maxLength) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			string textClean=new string(text.Where(x => !char.IsControl(x)).ToArray()).Trim();
			if(textClean.Length>maxLength) {
				textClean=textClean.Substring(0,maxLength);
			}
			return textClean;
		}

		///<summary>A code or request ID from the server, kept only when it is short and of safe characters (it goes to the log); otherwise "". A code
		///allows a to z, 0 to 9 and _; a request ID also A to Z, -, . and :.</summary>
		public static string CleanCode(string text,int maxLength,bool isCode) {
			if(string.IsNullOrEmpty(text) || text.Length>maxLength) {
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
		#endregion The server's texts
	}

	///<summary>Checks the API server's certificate (3.4): the chain built with the office CA as its only trust anchor (the Windows root store plays no
	///part), valid now, for server authentication, naming the host the program connects to. Revocation is not checked, as for the database
	///connection. There is no switch that accepts any certificate. The office CA file's self-signed certificates are the trust anchors, any others
	///intermediates offered to the chain but never trusted alone.</summary>
	public sealed class ApiServerCertificateCheck {
		///<summary>Server authentication (RFC 5280).</summary>
		private const string OidServerAuthentication="1.3.6.1.5.5.7.3.1";
		private readonly X509Certificate2Collection _x509Certificate2CollectionAnchors=new X509Certificate2Collection();
		private readonly X509Certificate2Collection _x509Certificate2CollectionIntermediates=new X509Certificate2Collection();
		private readonly TimeProvider _timeProvider;
		///<summary>Why the last handshake's certificate was refused ("" when none was), so the caller can say why the connection failed.</summary>
		private volatile string _refusalLast="";
		private int _countChecks;

		private ApiServerCertificateCheck(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>The check for the office CA file's certificates (ApiTls.LoadOfficeCa), or null with the reason in problem when they hold no CA root.
		///</summary>
		public static ApiServerCertificateCheck Create(X509Certificate2Collection x509Certificate2CollectionOfficeCa,TimeProvider timeProvider,out string problem) {
			problem="";
			ApiServerCertificateCheck apiServerCertificateCheck=new ApiServerCertificateCheck(timeProvider??TimeProvider.System);
			foreach(X509Certificate2 x509Certificate2 in x509Certificate2CollectionOfficeCa) {
				if(x509Certificate2.SubjectName.RawData.AsSpan().SequenceEqual(x509Certificate2.IssuerName.RawData)) {
					apiServerCertificateCheck._x509Certificate2CollectionAnchors.Add(x509Certificate2);
				}
				else {
					apiServerCertificateCheck._x509Certificate2CollectionIntermediates.Add(x509Certificate2);
				}
			}
			if(apiServerCertificateCheck._x509Certificate2CollectionAnchors.Count==0) {
				problem="The office CA certificate file holds no CA root certificate to check the OpenPMS API server's certificate against.";
				return null;
			}
			return apiServerCertificateCheck;
		}

		public string RefusalLast {
			get {
				return _refusalLast;
			}
		}

		///<summary>How many server certificates the handshakes have shown so far: 0 after a failed handshake means it ended before the server showed one.
		///</summary>
		public int CountChecks {
			get {
				return System.Threading.Volatile.Read(ref _countChecks);
			}
		}

		///<summary>The handshake's callback: true when the certificate passes Check; otherwise the reason is kept in RefusalLast.</summary>
		public bool Validate(string host,X509Certificate x509Certificate,X509Chain x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			System.Threading.Interlocked.Increment(ref _countChecks);
			string refusal=Check(host,x509Certificate,x509ChainPresented,sslPolicyErrors);
			_refusalLast=refusal;
			return refusal=="";
		}

		///<summary>Why the server's certificate is refused for host, or "" when it passes. x509ChainPresented supplies the intermediates the server sent;
		///the chain is built again here with the office CA as the only anchor.</summary>
		public string Check(string host,X509Certificate x509Certificate,X509Chain x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			if(x509Certificate==null || (sslPolicyErrors&SslPolicyErrors.RemoteCertificateNotAvailable)!=0) {
				return "The server sent no certificate.";
			}
			//The handshake passes an X509Certificate2, which it owns; only a copy made here is disposed here.
			X509Certificate2 x509Certificate2Copy=null;
			X509Certificate2 x509Certificate2=x509Certificate as X509Certificate2;
			if(x509Certificate2==null) {
				x509Certificate2Copy=new X509Certificate2(x509Certificate);
				x509Certificate2=x509Certificate2Copy;
			}
			try {
				return CheckChain(host,x509Certificate2,x509ChainPresented,sslPolicyErrors);
			}
			finally {
				x509Certificate2Copy?.Dispose();
			}
		}

		private string CheckChain(string host,X509Certificate2 x509Certificate2,X509Chain x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			if((sslPolicyErrors&SslPolicyErrors.RemoteCertificateNameMismatch)!=0 || !x509Certificate2.MatchesHostname(host,true,false)) {
				return "The server's certificate does not name "+host+".";
			}
			using(X509Chain x509Chain=new X509Chain()) {
				x509Chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
				x509Chain.ChainPolicy.CustomTrustStore.AddRange(_x509Certificate2CollectionAnchors);
				x509Chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
				x509Chain.ChainPolicy.VerificationTime=_timeProvider.GetLocalNow().DateTime;
				x509Chain.ChainPolicy.ApplicationPolicy.Add(new Oid(OidServerAuthentication));
				x509Chain.ChainPolicy.DisableCertificateDownloads=true;
				x509Chain.ChainPolicy.ExtraStore.AddRange(_x509Certificate2CollectionIntermediates);
				if(x509ChainPresented!=null) {
					foreach(X509ChainElement x509ChainElement in x509ChainPresented.ChainElements) {
						if(x509ChainElement.Certificate.Thumbprint!=x509Certificate2.Thumbprint) {
							x509Chain.ChainPolicy.ExtraStore.Add(x509ChainElement.Certificate);
						}
					}
				}
				if(x509Chain.Build(x509Certificate2)) {
					return "";
				}
				List<string> listReasons=new List<string>();
				foreach(X509ChainStatus x509ChainStatus in x509Chain.ChainStatus) {
					string reason=GetReason(x509ChainStatus.Status);
					if(!listReasons.Contains(reason)) {
						listReasons.Add(reason);
					}
				}
				if(listReasons.Count==0) {
					listReasons.Add("its chain cannot be built");
				}
				return "The server's certificate "+string.Join(", and ",listReasons)+"."
					+(listReasons.Contains(REASON_DATES) ? " This computer's clock says "+x509Chain.ChainPolicy.VerificationTime.ToString("g")+": if that is wrong, set it right and try again." : "");
			}
		}

		private const string REASON_DATES="has expired or is not valid yet";

		private static string GetReason(X509ChainStatusFlags x509ChainStatusFlags) {
			if((x509ChainStatusFlags&(X509ChainStatusFlags.NotTimeValid|X509ChainStatusFlags.NotTimeNested))!=0) {
				return REASON_DATES;
			}
			if((x509ChainStatusFlags&(X509ChainStatusFlags.UntrustedRoot|X509ChainStatusFlags.PartialChain))!=0) {
				return "is not issued by the office CA";
			}
			if((x509ChainStatusFlags&(X509ChainStatusFlags.NotValidForUsage|X509ChainStatusFlags.InvalidExtension))!=0) {
				return "is not for server authentication";
			}
			if((x509ChainStatusFlags&X509ChainStatusFlags.NotSignatureValid)!=0) {
				return "has a signature that does not verify";
			}
			return "is refused ("+x509ChainStatusFlags+")";
		}
	}
}
