// API-0b: the connection settings tool's Test of the OpenPMS API connection (DataConnectionBase.ApiConnectionTest, docs/specs/openpms-api-mode.md
// section 3.9) against the fake API: no signed-in user and no session, only the address, TLS 1.3 with both certificates and GET /health, with what
// failed in words. Fictional servers on the loopback; the certificates made by TestPki, never the computer's store.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ConnectionTestTests {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(15);

		private static ApiConnectionTestResult RunTest(string address,X509Certificate2Collection? x509Certificate2CollectionCa=null) {
			return ApiConnectionTest.Test(address,ApiTestKit.Pki.Client,x509Certificate2CollectionCa??ApiTestKit.Pki.GetOfficeCaCollection(),TimeProvider.System,
				_timeout);
		}

		[TestMethod]
		public void Healthy_BothCertificates_OnlyGetHealth_NoSession() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ApiConnectionTestResult apiConnectionTestResult=RunTest(fakeApiServer.Address);
			Assert.IsTrue(apiConnectionTestResult.IsOk,apiConnectionTestResult.GetText());
			CollectionAssert.AreEqual(new[] {
				"Connected to "+fakeApiServer.Address+" over TLS 1.3: the server's certificate is from the office CA, and the server accepted this computer's "
					+"certificate.",
				"The OpenPMS API answers: its health is Ok." },apiConnectionTestResult.ListLines);
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single();
			Assert.AreEqual("GET /api/v1/health",recordedRequest.Method+" "+recordedRequest.PathAndQuery,"Only GET /health: no session, no user.");
			Assert.AreEqual("",recordedRequest.GetHeader("Authorization"));
			Assert.AreEqual(ApiTestKit.Pki.Client.Thumbprint,recordedRequest.ClientThumbprint,"The workstations' client certificate was presented.");
		}

		[TestMethod]
		public void HealthDown_503_NamesThePartThatIsDown() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.IsHealthDown=true;
			ApiConnectionTestResult apiConnectionTestResult=RunTest(fakeApiServer.Address);
			Assert.IsFalse(apiConnectionTestResult.IsOk);
			Assert.AreEqual("The OpenPMS API answers, but its health is Degraded: a part it needs is not working: database (Down).",
				apiConnectionTestResult.ListLines.Last());
		}

		[TestMethod]
		public void ServerCertificate_Refused_SaysWhy_AndSendsNothing() {
			foreach((X509Certificate2 x509Certificate2,string reason) in new[] {
				(ApiTestKit.Pki.ServerOtherCa,"is not issued by the office CA"),
				(ApiTestKit.Pki.ServerExpired,"has expired or is not valid yet"),
				(ApiTestKit.Pki.ServerOtherHost,"does not name 127.0.0.1") })
			{
				using FakeApiServer fakeApiServer=ApiTestKit.StartServer(x509Certificate2);
				ApiConnectionTestResult apiConnectionTestResult=RunTest(fakeApiServer.Address);
				Assert.IsFalse(apiConnectionTestResult.IsOk,reason);
				string text=apiConnectionTestResult.GetText();
				StringAssert.Contains(text,"The OpenPMS API server's certificate was refused: ",reason);
				StringAssert.Contains(text,reason);
				Assert.AreEqual(0,fakeApiServer.GetRequests().Count,"Nothing was sent: "+reason);
			}
			//The office CA decides: with another CA as the office's, the right server is refused too.
			using FakeApiServer fakeApiServerRight=ApiTestKit.StartServer();
			X509Certificate2Collection x509Certificate2CollectionOther=new X509Certificate2Collection(X509CertificateLoader.LoadCertificate(ApiTestKit.Pki.CaOther.RawData));
			StringAssert.Contains(RunTest(fakeApiServerRight.Address,x509Certificate2CollectionOther).GetText(),"is not issued by the office CA");
		}

		[TestMethod]
		public void ClientCertificate_RefusedByTheServer_SaysSo() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.IsClientCertificateRefused=true;
			ApiConnectionTestResult apiConnectionTestResult=RunTest(fakeApiServer.Address);
			Assert.IsFalse(apiConnectionTestResult.IsOk);
			StringAssert.Contains(apiConnectionTestResult.GetText(),"did not accept this computer's certificate");
			Assert.AreEqual(0,fakeApiServer.GetRequests().Count);
		}

		[TestMethod]
		public void CertificateNotRegistered_403_SaysToRegisterTheFingerprint() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.HealthRefuseCode=ApiTls.CodeClientNotTrusted;
			ApiConnectionTestResult apiConnectionTestResult=RunTest(fakeApiServer.Address);
			Assert.IsFalse(apiConnectionTestResult.IsOk);
			StringAssert.Contains(apiConnectionTestResult.GetText(),"has not registered this computer's certificate as a workstation client");
			StringAssert.Contains(apiConnectionTestResult.GetText(),"SHA-256 fingerprint");
			fakeApiServer.HealthRefuseCode=ApiTls.CodeClientUnregistered;
			StringAssert.Contains(RunTest(fakeApiServer.Address).GetText(),"has not registered this computer's certificate","API-PIN2: client_unregistered.");
			fakeApiServer.HealthRefuseCode="other_reason";
			StringAssert.Contains(RunTest(fakeApiServer.Address).GetText(),"refused this computer (status 403, other_reason): This client is not trusted.");
		}

		[TestMethod]
		public void NotAnswering_SaysSo() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			string address=fakeApiServer.Address;
			fakeApiServer.Dispose();
			ApiConnectionTestResult apiConnectionTestResult=RunTest(address);
			Assert.IsFalse(apiConnectionTestResult.IsOk);
			Assert.AreEqual("The OpenPMS API at "+address+" is not answering.",apiConnectionTestResult.GetText());
		}

		[TestMethod]
		public void Settings_AddressCertificateAndCa_CheckedBeforeAnythingIsSent() {
			StringAssert.Contains(RunTest("https://pms.example.com").GetText(),"no https://");
			StringAssert.Contains(RunTest("").GetText(),"The address is empty.");
			//This computer's settings: no thumbprint means no certificate (the store is not opened), and no CA file.
			StringAssert.Contains(ApiConnectionTest.TestThisComputer("pms.example.com","","").GetText(),"ClientCertThumbprint");
			X509Certificate2Collection x509Certificate2CollectionNoRoot=new X509Certificate2Collection(X509CertificateLoader.LoadCertificate(ApiTestKit.Pki.Server.RawData));
			StringAssert.Contains(RunTest("pms.example.com",x509Certificate2CollectionNoRoot).GetText(),"holds no CA root certificate");
		}
	}
}
