// The HttpClient of the OpenPMS API connection, and the log. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3, 3.4 and 3.10).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Makes the HttpClient of 3.3: a SocketsHttpHandler with TLS 1.3 only, the client certificate presented, the server's certificate checked by
	///ApiServerCertificateValidator for the configured host, no proxy, no redirects, no cookies, no decompression, 10 seconds to connect, connections
	///reused. The client's own timeout is infinite: each call has its own (ApiCall.Timeout).</summary>
	public static class ApiHttp {
		public static readonly TimeSpan ConnectTimeout=TimeSpan.FromSeconds(10);

		public static HttpClient CreateHttpClient(ApiAddress apiAddress,X509Certificate2 x509Certificate2Client,
			ApiServerCertificateValidator apiServerCertificateValidator,Action<string>? actionLog=null)
		{
			Action<string> actionLogUsed=actionLog??ApiLog.Write;
			SocketsHttpHandler socketsHttpHandler=new SocketsHttpHandler();
			socketsHttpHandler.UseProxy=false;
			socketsHttpHandler.AllowAutoRedirect=false;
			socketsHttpHandler.UseCookies=false;
			socketsHttpHandler.AutomaticDecompression=DecompressionMethods.None;
			socketsHttpHandler.ConnectTimeout=ConnectTimeout;
			socketsHttpHandler.PooledConnectionLifetime=TimeSpan.FromMinutes(10);
			socketsHttpHandler.PooledConnectionIdleTimeout=TimeSpan.FromMinutes(2);
			socketsHttpHandler.MaxResponseHeadersLength=64;//kilobytes
			socketsHttpHandler.SslOptions=new SslClientAuthenticationOptions {
				EnabledSslProtocols=SslProtocols.Tls13,
				CertificateRevocationCheckMode=X509RevocationMode.NoCheck,
				ClientCertificates=new X509CertificateCollection { x509Certificate2Client },
				//The configured host, whatever the request says: the transport only requests the configured server (ApiAddress.IsOwnUri).
				RemoteCertificateValidationCallback=(object sender,X509Certificate? x509Certificate,X509Chain? x509Chain,SslPolicyErrors sslPolicyErrors) => {
					bool isValid=apiServerCertificateValidator.Validate(apiAddress.Host,x509Certificate,x509Chain,sslPolicyErrors);
					if(!isValid) {
						actionLogUsed("The OpenPMS API server's certificate was refused: "+apiServerCertificateValidator.RefusalLast);
					}
					return isValid;
				},
			};
			HttpClient httpClient=new HttpClient(socketsHttpHandler,disposeHandler:true);
			httpClient.Timeout=System.Threading.Timeout.InfiniteTimeSpan;
			httpClient.BaseAddress=apiAddress.BaseUri;
			httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OpenPmsDental");
			return httpClient;
		}

		///<summary>A transport for address with this computer's settings: the database's client certificate (DataConnection.ClientCertificateThumbprint)
		///and office CA (DataConnection.OfficeCaPath). Throws ApiConfigurationException when either is missing.</summary>
		public static ApiTransport CreateTransportForThisComputer(ApiAddress apiAddress,TimeProvider timeProvider) {
			X509Certificate2Collection x509Certificate2CollectionCa=ApiServerCertificateValidator.LoadOfficeCa(DataConnectionBase.DataConnection.OfficeCaPath);
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(x509Certificate2CollectionCa,timeProvider);
			X509Certificate2 x509Certificate2Client=ApiClientCertificate.FindInLocalMachine(DataConnectionBase.DataConnection.ClientCertificateThumbprint);
			HttpClient httpClient=CreateHttpClient(apiAddress,x509Certificate2Client,apiServerCertificateValidator);
			return new ApiTransport(apiAddress,httpClient,apiServerCertificateValidator);
		}
	}

	///<summary>The API connection's log: the program's log folder OpenPmsApi. Lines name operations, statuses, codes and request IDs, never a token, a
	///body or patient data.</summary>
	public static class ApiLog {
		public const string SubDirectory="OpenPmsApi";

		public static void Write(string line) {
			ODException.SwallowAnyException(() => Logger.WriteLine(line,SubDirectory));
		}
	}
}
