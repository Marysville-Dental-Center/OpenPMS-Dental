// API-0: the test certificates, made at run time: an office CA, the API server's certificate for 127.0.0.1, the workstations' client certificate, and
// the bad ones (another CA, expired, another host). Each is round-tripped through PFX, because Schannel refuses ephemeral keys. Fictional names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace OpenPmsApi.Tests {
	///<summary>One set of test certificates. Dispose removes their keys.</summary>
	public sealed class TestPki:IDisposable {
		public const string PfxPassword="test-only";
		public X509Certificate2 Ca { get; }
		public X509Certificate2 CaOther { get; }
		public X509Certificate2 Server { get; }
		public X509Certificate2 ServerOtherCa { get; }
		public X509Certificate2 ServerExpired { get; }
		public X509Certificate2 ServerOtherHost { get; }
		public X509Certificate2 Client { get; }
		///<summary>The client's certificate as a file (PfxPassword), for a process of its own (ApiTrialTests): the key of Client itself cannot be taken out again.</summary>
		public byte[] ClientPfx { get; }

		public TestPki() {
			Ca=MakeCa("CN=Example Office Test CA");
			CaOther=MakeCa("CN=Example Other Test CA");
			DateTimeOffset now=DateTimeOffset.UtcNow;
			Server=MakeLeaf(Ca,"CN=127.0.0.1",isServer:true,hostIp:IPAddress.Loopback,hostDns:null,now.AddDays(-1),now.AddDays(30));
			ServerOtherCa=MakeLeaf(CaOther,"CN=127.0.0.1",isServer:true,hostIp:IPAddress.Loopback,hostDns:null,now.AddDays(-1),now.AddDays(30));
			ServerExpired=MakeLeaf(Ca,"CN=127.0.0.1",isServer:true,hostIp:IPAddress.Loopback,hostDns:null,now.AddDays(-30),now.AddDays(-2));
			ServerOtherHost=MakeLeaf(Ca,"CN=other.example.com",isServer:true,hostIp:null,hostDns:"other.example.com",now.AddDays(-1),now.AddDays(30));
			ClientPfx=MakeLeafPfx(Ca,"CN=Example Workstations",isServer:false,hostIp:null,hostDns:null,now.AddDays(-1),now.AddDays(30));
			Client=Load(ClientPfx);
		}

		///<summary>The office CA as the program has it: a collection of the CA file's certificates, without keys.</summary>
		public X509Certificate2Collection GetOfficeCaCollection() {
			return new X509Certificate2Collection(X509CertificateLoader.LoadCertificate(Ca.RawData));
		}

		private static X509Certificate2 MakeCa(string subject) {
			using RSA rsa=RSA.Create(2048);
			CertificateRequest certificateRequest=new CertificateRequest(subject,rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
			certificateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
			certificateRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign|X509KeyUsageFlags.CrlSign,true));
			certificateRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(certificateRequest.PublicKey,false));
			using X509Certificate2 x509Certificate2=certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-60),DateTimeOffset.UtcNow.AddYears(1));
			return RoundTrip(x509Certificate2);
		}

		private static X509Certificate2 MakeLeaf(X509Certificate2 x509Certificate2Ca,string subject,bool isServer,IPAddress? hostIp,string? hostDns,
			DateTimeOffset notBefore,DateTimeOffset notAfter)
		{
			return Load(MakeLeafPfx(x509Certificate2Ca,subject,isServer,hostIp,hostDns,notBefore,notAfter));
		}

		private static byte[] MakeLeafPfx(X509Certificate2 x509Certificate2Ca,string subject,bool isServer,IPAddress? hostIp,string? hostDns,DateTimeOffset notBefore,DateTimeOffset notAfter) {
			using RSA rsa=RSA.Create(2048);
			CertificateRequest certificateRequest=new CertificateRequest(subject,rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
			certificateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
			certificateRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
			OidCollection oidCollection=new OidCollection();
			oidCollection.Add(new Oid(isServer ? "1.3.6.1.5.5.7.3.1" : "1.3.6.1.5.5.7.3.2"));
			certificateRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(oidCollection,false));
			SubjectAlternativeNameBuilder subjectAlternativeNameBuilder=new SubjectAlternativeNameBuilder();
			if(hostIp!=null) {
				subjectAlternativeNameBuilder.AddIpAddress(hostIp);
			}
			if(hostDns!=null) {
				subjectAlternativeNameBuilder.AddDnsName(hostDns);
			}
			if(hostIp!=null || hostDns!=null) {
				certificateRequest.CertificateExtensions.Add(subjectAlternativeNameBuilder.Build());
			}
			byte[] arraySerial=new byte[12];
			RandomNumberGenerator.Fill(arraySerial);
			arraySerial[0]&=0x7F;
			using X509Certificate2 x509Certificate2Public=certificateRequest.Create(x509Certificate2Ca,notBefore,notAfter,arraySerial);
			using X509Certificate2 x509Certificate2WithKey=x509Certificate2Public.CopyWithPrivateKey(rsa);
			return x509Certificate2WithKey.Export(X509ContentType.Pfx,PfxPassword);
		}

		private static X509Certificate2 RoundTrip(X509Certificate2 x509Certificate2) {
			return Load(x509Certificate2.Export(X509ContentType.Pfx,PfxPassword));
		}

		private static X509Certificate2 Load(byte[] arrayPfx) {
			return X509CertificateLoader.LoadPkcs12(arrayPfx,PfxPassword,X509KeyStorageFlags.UserKeySet|X509KeyStorageFlags.Exportable);//exportable for a test that starts the program as a process of its own (PerfTests)
		}

		public void Dispose() {
			foreach(X509Certificate2 x509Certificate2 in new[] { Ca,CaOther,Server,ServerOtherCa,ServerExpired,ServerOtherHost,Client }) {
				x509Certificate2.Dispose();
			}
		}
	}
}
