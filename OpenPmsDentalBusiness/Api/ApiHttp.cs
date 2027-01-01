// The HttpClient of the OpenPMS API connection, and the log. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3, 3.4 and 3.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Xml;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Makes the HttpClient of 3.3: a SocketsHttpHandler with TLS 1.3 only, the client certificate presented, the server's certificate checked by
	///ApiServerCertificateValidator for the configured host, no proxy, no redirects, no cookies, no decompression, 10 seconds to connect, connections
	///reused. The client's own timeout is infinite: each call has its own (ApiCall.Timeout).</summary>
	public static class ApiHttp {
		public static readonly TimeSpan ConnectTimeout=ApiTls.ConnectTimeout;

		///<summary>API-0b: the handler is ApiTls.CreateHandler (DataConnectionBase), which the connection settings tool's Test uses too.</summary>
		public static HttpClient CreateHttpClient(ApiAddress apiAddress,X509Certificate2 x509Certificate2Client,
			ApiServerCertificateValidator apiServerCertificateValidator,Action<string>? actionLog=null)
		{
			return ApiTls.CreateHttpClient(apiAddress.BaseUri,x509Certificate2Client,apiServerCertificateValidator.CertificateCheck,actionLog??ApiLog.Write);
		}

		///<summary>This computer's client certificate (thumbprint) and office CA (path; "" for Group Policy's root certificates): those a connection to the database has set (DataConnection), else those of
		///the settings file at pathConfig, as the start without a database (StartWithoutDatabase) sets none. Both "" when the file has none. Throws ApiConfigurationException when it cannot be read.</summary>
		public static void ReadCertificateSettings(string pathConfig,string thumbprintOfConnection,string officeCaPathOfConnection,out string thumbprint,out string officeCaPath) {
			thumbprint=thumbprintOfConnection;
			officeCaPath=officeCaPathOfConnection;
			if(thumbprint!="" || officeCaPath!="") {
				return;
			}
			try {
				DbConnectionConfig? dbConnectionConfig=DbConnectionConfig.ReadFile(pathConfig);
				thumbprint=dbConnectionConfig?.ClientCertThumbprint??"";
				officeCaPath=dbConnectionConfig?.SslCa??"";
			}
			catch(Exception ex) when(ex is XmlException || ex is IOException || ex is UnauthorizedAccessException) {
				throw new ApiConfigurationException("This computer's connection settings ("+ProgramNames.ConfigFileName+") cannot be read: "+ex.Message);
			}
		}

		///<summary>A transport for address with this computer's client certificate and office CA (ReadCertificateSettings). Throws ApiConfigurationException when either is missing. apiFailFast: told of every call's
		///answer or its absence (PERF-FIX). apiServerClock: told of the time that each answer says.</summary>
		public static ApiTransport CreateTransportForThisComputer(ApiAddress apiAddress,TimeProvider timeProvider,ApiFailFast? apiFailFast=null,ApiServerClock? apiServerClock=null) {
			ReadCertificateSettings(DbConnectionConfig.GetConfigPath(System.Windows.Forms.Application.StartupPath),DataConnectionBase.DataConnection.ClientCertificateThumbprint,
				DataConnectionBase.DataConnection.OfficeCaPath,out string thumbprint,out string officeCaPath);
			X509Certificate2Collection x509Certificate2CollectionCa=ApiServerCertificateValidator.LoadOfficeCa(officeCaPath);
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(x509Certificate2CollectionCa,timeProvider);
			X509Certificate2 x509Certificate2Client=ApiClientCertificate.FindInLocalMachine(thumbprint);
			HttpClient httpClient=CreateHttpClient(apiAddress,x509Certificate2Client,apiServerCertificateValidator);
			return new ApiTransport(apiAddress,httpClient,apiServerCertificateValidator,null,true,timeProvider,apiFailFast,apiServerClock);
		}
	}

	///<summary>The API connection's log: the program's log folder OpenPmsApi. Lines name operations, statuses, codes and request IDs, never a token, a
	///body or patient data.</summary>
	public static class ApiLog {
		public const string SubDirectory="OpenPmsApi";

		public static void Write(string line) {
			CrashReport.NoteApiLine(line);
			ODException.SwallowAnyException(() => Logger.WriteLine(line,SubDirectory));
		}
	}
}
