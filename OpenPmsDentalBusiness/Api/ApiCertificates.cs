// The certificates of the OpenPMS API connection: the database's shared client certificate, and the check of the server's certificate against the
// office CA. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.4 and 3.11). Since API-0b the logic is in DataConnectionBase (ApiTls,
// ApiServerCertificateCheck), which the connection settings tool's Test uses too (section 3.9); these give it the program's exceptions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The client certificate the API connection presents: the one every workstation already holds for the database (owner, 2026-11-29: "All
	///work stations share the same cert. Same as for db cert"), found by the same thumbprint (DataConnection.ClientCertificateThumbprint,
	///FreeDentalConfig.xml ClientCertThumbprint) in Local Computer, Personal.</summary>
	public static class ApiClientCertificate {
		///<summary>The certificate with thumbprint in LocalMachine\My, with its private key (ApiTls.FindClientCertificate). Throws
		///ApiConfigurationException when no thumbprint is set, no such certificate is there, it has no private key this program can use, or the store
		///cannot be read.</summary>
		public static X509Certificate2 FindInLocalMachine(string? thumbprint) {
			X509Certificate2? x509Certificate2=ApiTls.FindClientCertificate(thumbprint,out string problem);
			if(x509Certificate2==null) {
				throw new ApiConfigurationException(problem+(DbConnectionConfig.NormalizeThumbprint(thumbprint)=="" ? " Set it up with the connection settings tool." : ""));
			}
			return x509Certificate2;
		}
	}

	///<summary>Checks the API server's certificate (3.4) with ApiServerCertificateCheck: the chain built with the office CA as its only trust anchor,
	///valid now, for server authentication, naming the host the program connects to; no switch that accepts any certificate.</summary>
	public sealed class ApiServerCertificateValidator {
		private readonly ApiServerCertificateCheck _apiServerCertificateCheck;

		///<summary>x509Certificate2CollectionOfficeCa: the office CA file's certificates (LoadOfficeCa). Its self-signed ones are the trust anchors, any
		///others intermediates. Throws ApiConfigurationException when it holds no CA root.</summary>
		public ApiServerCertificateValidator(X509Certificate2Collection x509Certificate2CollectionOfficeCa,TimeProvider timeProvider) {
			_apiServerCertificateCheck=ApiServerCertificateCheck.Create(x509Certificate2CollectionOfficeCa,timeProvider,out string problem)
				??throw new ApiConfigurationException(problem);
		}

		///<summary>The check itself, for the handler (ApiTls.CreateHandler) and the failure texts (ApiTls.DescribeConnectionFailure).</summary>
		public ApiServerCertificateCheck CertificateCheck {
			get {
				return _apiServerCertificateCheck;
			}
		}

		///<summary>Why the last handshake's certificate was refused ("" when none was).</summary>
		public string RefusalLast {
			get {
				return _apiServerCertificateCheck.RefusalLast;
			}
		}

		///<summary>The office CA certificates in the PEM file at path (DataConnection.OfficeCaPath; ApiTls.LoadOfficeCa). Throws
		///ApiConfigurationException when no path is set, the file is missing, too large, unreadable, or holds no certificate.</summary>
		public static X509Certificate2Collection LoadOfficeCa(string? path) {
			X509Certificate2Collection? x509Certificate2Collection=ApiTls.LoadOfficeCa(path,out string problem);
			if(x509Certificate2Collection==null) {
				throw new ApiConfigurationException(problem+(string.IsNullOrWhiteSpace(path) ? " Set it up with the connection settings tool." : ""));
			}
			return x509Certificate2Collection;
		}

		///<summary>The handshake's callback: true when the certificate passes Check; otherwise the reason is kept in RefusalLast.</summary>
		public bool Validate(string host,X509Certificate? x509Certificate,X509Chain? x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			return _apiServerCertificateCheck.Validate(host,x509Certificate!,x509ChainPresented!,sslPolicyErrors);
		}

		///<summary>Why the server's certificate is refused for host, or "" when it passes.</summary>
		public string Check(string host,X509Certificate? x509Certificate,X509Chain? x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			return _apiServerCertificateCheck.Check(host,x509Certificate!,x509ChainPresented!,sslPolicyErrors);
		}
	}
}
