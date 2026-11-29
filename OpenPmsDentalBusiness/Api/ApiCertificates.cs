// The certificates of the OpenPMS API connection: the database's shared client certificate, and the check of the server's certificate against the
// office CA. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.4 and 3.11).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The client certificate the API connection presents: the one every workstation already holds for the database (owner, 2026-11-29: "All
	///work stations share the same cert. Same as for db cert"), found by the same thumbprint (DataConnection.ClientCertificateThumbprint,
	///FreeDentalConfig.xml ClientCertThumbprint) in Local Computer, Personal.</summary>
	public static class ApiClientCertificate {
		///<summary>The certificate with thumbprint in LocalMachine\My, with its private key. Throws ApiConfigurationException when no thumbprint is set,
		///no such certificate is there, or it has no private key this program can use.</summary>
		public static X509Certificate2 FindInLocalMachine(string? thumbprint) {
			string thumbprintNormal=DbConnectionConfig.NormalizeThumbprint(thumbprint);
			if(thumbprintNormal=="") {
				throw new ApiConfigurationException("This computer has no client certificate for the database (ClientCertThumbprint), and the OpenPMS API "
					+"uses the same one. Set it up with the connection settings tool.");
			}
			using X509Store x509Store=new X509Store(StoreName.My,StoreLocation.LocalMachine);
			x509Store.Open(OpenFlags.ReadOnly|OpenFlags.OpenExistingOnly);
			X509Certificate2Collection x509Certificate2Collection=x509Store.Certificates.Find(X509FindType.FindByThumbprint,thumbprintNormal,false);
			X509Certificate2? x509Certificate2Found=null;
			foreach(X509Certificate2 x509Certificate2 in x509Certificate2Collection) {
				if(x509Certificate2Found==null && x509Certificate2.HasPrivateKey) {
					x509Certificate2Found=x509Certificate2;
					continue;
				}
				x509Certificate2.Dispose();
			}
			if(x509Certificate2Found==null) {
				throw new ApiConfigurationException("The client certificate "+thumbprintNormal+" is not in this computer's certificate store (Local Computer, "
					+"Personal) with its private key.");
			}
			return x509Certificate2Found;
		}
	}

	///<summary>Checks the API server's certificate (3.4): the chain built with the office CA as its only trust anchor (the Windows root store plays no
	///part), valid now, for server authentication, naming the host the program connects to. Revocation is not checked, as for the database
	///connection. There is no switch that accepts any certificate.</summary>
	public sealed class ApiServerCertificateValidator {
		///<summary>Server authentication (RFC 5280).</summary>
		private const string OidServerAuthentication="1.3.6.1.5.5.7.3.1";
		///<summary>The largest office CA file read (PEM).</summary>
		private const int MaxCaFileBytes=1024*1024;
		private readonly X509Certificate2Collection _x509Certificate2CollectionAnchors=new X509Certificate2Collection();
		///<summary>The office CA file's certificates that are not self-signed: intermediates, offered to the chain but never trusted alone.</summary>
		private readonly X509Certificate2Collection _x509Certificate2CollectionIntermediates=new X509Certificate2Collection();
		private readonly TimeProvider _timeProvider;
		///<summary>Why the last handshake's certificate was refused ("" when none was), so the transport can say why the connection failed.</summary>
		private volatile string _refusalLast="";

		///<summary>x509Certificate2CollectionOfficeCa: the office CA file's certificates (LoadOfficeCa). Its self-signed ones are the trust anchors, any
		///others intermediates.</summary>
		public ApiServerCertificateValidator(X509Certificate2Collection x509Certificate2CollectionOfficeCa,TimeProvider timeProvider) {
			foreach(X509Certificate2 x509Certificate2 in x509Certificate2CollectionOfficeCa) {
				if(x509Certificate2.SubjectName.RawData.AsSpan().SequenceEqual(x509Certificate2.IssuerName.RawData)) {
					_x509Certificate2CollectionAnchors.Add(x509Certificate2);
				}
				else {
					_x509Certificate2CollectionIntermediates.Add(x509Certificate2);
				}
			}
			if(_x509Certificate2CollectionAnchors.Count==0) {
				throw new ApiConfigurationException("The office CA certificate file holds no CA root certificate to check the OpenPMS API server's certificate against.");
			}
			_timeProvider=timeProvider;
		}

		public string RefusalLast {
			get {
				return _refusalLast;
			}
		}

		///<summary>The office CA certificates in the PEM file at path (DataConnection.OfficeCaPath). Throws ApiConfigurationException when no path is
		///set, the file is missing, too large, or holds no certificate.</summary>
		public static X509Certificate2Collection LoadOfficeCa(string? path) {
			if(string.IsNullOrWhiteSpace(path)) {
				throw new ApiConfigurationException("This computer has no office CA certificate (SslCa), which the OpenPMS API server's certificate is "
					+"checked against. Set it up with the connection settings tool.");
			}
			string pathTrimmed=path!.Trim();
			try {
				FileInfo fileInfo=new FileInfo(pathTrimmed);
				if(!fileInfo.Exists) {
					throw new ApiConfigurationException("The office CA certificate file "+pathTrimmed+" does not exist.");
				}
				if(fileInfo.Length>MaxCaFileBytes) {
					throw new ApiConfigurationException("The office CA certificate file "+pathTrimmed+" is larger than 1 MB.");
				}
				X509Certificate2Collection x509Certificate2Collection=new X509Certificate2Collection();
				x509Certificate2Collection.ImportFromPemFile(pathTrimmed);
				if(x509Certificate2Collection.Count==0) {
					throw new ApiConfigurationException("The office CA certificate file "+pathTrimmed+" holds no certificate.");
				}
				return x509Certificate2Collection;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException) {
				throw new ApiConfigurationException("The office CA certificate file "+pathTrimmed+" cannot be read: "+ex.Message,ex);
			}
		}

		///<summary>The handshake's callback: true when the certificate passes Check; otherwise the reason is logged by the caller and kept in
		///RefusalLast.</summary>
		public bool Validate(string host,X509Certificate? x509Certificate,X509Chain? x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			string refusal=Check(host,x509Certificate,x509ChainPresented,sslPolicyErrors);
			_refusalLast=refusal;
			return refusal=="";
		}

		///<summary>Why the server's certificate is refused for host, or "" when it passes. x509ChainPresented supplies the intermediates the server sent;
		///the chain is built again here with the office CA as the only anchor.</summary>
		public string Check(string host,X509Certificate? x509Certificate,X509Chain? x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			if(x509Certificate==null || (sslPolicyErrors&SslPolicyErrors.RemoteCertificateNotAvailable)!=0) {
				return "The server sent no certificate.";
			}
			//The handshake passes an X509Certificate2, which it owns; only a copy made here is disposed here.
			X509Certificate2? x509Certificate2Copy=null;
			X509Certificate2 x509Certificate2=x509Certificate as X509Certificate2??(x509Certificate2Copy=new X509Certificate2(x509Certificate));
			try {
				return CheckChain(host,x509Certificate2,x509ChainPresented,sslPolicyErrors);
			}
			finally {
				x509Certificate2Copy?.Dispose();
			}
		}

		private string CheckChain(string host,X509Certificate2 x509Certificate2,X509Chain? x509ChainPresented,SslPolicyErrors sslPolicyErrors) {
			if((sslPolicyErrors&SslPolicyErrors.RemoteCertificateNameMismatch)!=0 || !x509Certificate2.MatchesHostname(host,allowWildcards:true,allowCommonName:false)) {
				return "The server's certificate does not name "+host+".";
			}
			using X509Chain x509Chain=new X509Chain();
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
			return "The server's certificate "+string.Join(", and ",listReasons)+".";
		}

		private static string GetReason(X509ChainStatusFlags x509ChainStatusFlags) {
			if((x509ChainStatusFlags&(X509ChainStatusFlags.NotTimeValid|X509ChainStatusFlags.NotTimeNested))!=0) {
				return "has expired or is not valid yet";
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
