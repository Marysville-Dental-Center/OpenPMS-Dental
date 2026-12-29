// READS-L1 (docs/port-notes/READS-L1.md): prescription monitoring by the OpenPMS API, against a stand-in: what staff see for each outcome, a question that is never asked twice, the check of the setup
// and the certificate. Synthetic data only; no service is asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PdmpCallsTests {
		private const string URL="https://report.example.com/r/synthetic-address-1";
		private const string QUERY="synthetic-query-1";
		private const string WORDS="Synthetic words of the service.";
		private const string REPORT="POST /rxpats/PdmpReport";
		private const string OPEN="POST /rxpats/PdmpReportOpen";
		private AreaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Ledger);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			foreach(string secret in new[] { URL,QUERY,WORDS,"Doe" }) {
				Assert.IsFalse(listLog.Any(x => x.Contains(secret)),"In the log: "+secret);
			}
		}

		private static B.PDMP Send(B.ProgramName programName) {
			return B.PDMP.SendData(new B.Program { ProgramNum=1,ProgName=programName.ToString(),ProgDesc="Monitoring",Enabled=true },
				new B.Patient { PatNum=51,LName="Doe",FName="Pat",Birthdate=new DateTime(1980,2,3) },new B.Provider { ProvNum=3,FName="Alex",LName="Sample" });
		}

		private static JsonObject MakeAnswer(string state,string? url=null,string? queryID=null,string? message=null,string? source=null,DateTimeOffset? dateTimeCertificate=null,params string[] arrayDetails) {
			return new JsonObject { ["State"]=state,["Url"]=url,["QueryID"]=queryID,["Scores"]=new JsonArray(),["Message"]=message,["Details"]=new JsonArray(arrayDetails.Select(x => (JsonNode?)x).ToArray()),
				["Source"]=source,["RxNum"]=url==null ? (int?)null : 9,["CertificateNotAfter"]=dateTimeCertificate?.ToString("yyyy-MM-ddTHH:mm:ssZ") };
		}

		private static string Fail(Func<B.PDMP> func) {
			return Assert.Throws<B.PdmpException>(() => func()).Message;
		}

		[TestMethod]
		public void LogiCoysReport_ComesWithItsRecord() {
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("Report",URL));
			B.PDMP pdmp=Send(B.ProgramName.PDMP);
			Assert.AreEqual(URL,pdmp.Url);
			Assert.IsTrue(pdmp.IsRecorded,"The server wrote the record.");
			LedgerApiKit.AssertJson("{'ClinicNum':0,'PatNum':51,'ProgName':'PDMP'}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { REPORT },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("Report","http://report.example.com/r"));
			StringAssert.Contains(Fail(() => Send(B.ProgramName.PDMP)),"The report address was refused.");
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("NoReport"));
			Assert.AreEqual("No report was returned.",Fail(() => Send(B.ProgramName.PDMP)));
		}

		///<summary>The scores first, in the words that the program has for them; the report only when the user wants it, and once.</summary>
		[TestMethod]
		public void BamboosScores_AreShownFirst_AndTheReportIsAskedForOnce() {
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => {
				JsonObject jsonObject=MakeAnswer("Report",queryID:QUERY,dateTimeCertificate:new DateTimeOffset(2027,1,10,12,0,0,TimeSpan.Zero));
				jsonObject["Scores"]=new JsonArray(new JsonObject { ["ScoreType"]="Narcotics",["ScoreValue"]="120" });
				return jsonObject;
			});
			_kit.Api.Serve(ApiOperations.OpenPdmpReport,call => MakeAnswer("Report",URL));
			B.PDMP pdmp=Send(B.ProgramName.Bamboo);
			Assert.IsTrue(pdmp.HasBambooReport);
			Assert.AreEqual("Risk assessment for Doe, Pat\r\nNarcotics: 120\r\nSome states do not require the full PDMP report to be viewed.\r\n"
				+"Click 'OK' to continue on to the full report. Clicking 'Cancel' will result in an audit log not being created.\r\n",pdmp.Message);
			StringAssert.StartsWith(pdmp.Warning,"The client certificate expires on "+new DateTime(2027,1,10).ToShortDateString());
			CollectionAssert.AreEqual(new[] { REPORT },_kit.TakeRequests(),"Cancel asks nothing more.");
			Assert.AreEqual(URL,pdmp.GetBambooReportLink());
			LedgerApiKit.AssertJson("{'QueryID':'"+QUERY+"'}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { OPEN },_kit.TakeRequests());
			Assert.IsFalse(pdmp.HasBambooReport,"It counts once.");
		}

		[TestMethod]
		public void WithoutAReport_StaffReadWhatTheServiceSaid() {
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("NoReport",message:WORDS));
			B.PDMP pdmp=Send(B.ProgramName.Bamboo);
			Assert.IsFalse(pdmp.HasBambooReport);
			Assert.AreEqual("Risk assessment for Doe, Pat\r\n"+WORDS+"\r\nSearch for the selected patient on your state PMP website.\r\n",pdmp.Message);
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("Disallowed",message:WORDS,source:"PMP",arrayDetails:new[] { "One","Two" }));
			Assert.AreEqual(WORDS+"\r\nDetails: One\nTwo\r\nSource: PMP\r\nSearch for this patient on your state PMP website.",Fail(() => Send(B.ProgramName.Bamboo)));
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => MakeAnswer("Refused"));
			Assert.AreEqual("The service returned an error without a message.\r\n",Fail(() => Send(B.ProgramName.PDMP)));
		}

		///<summary>Each question stays on the state's record: one press is one request, whatever became of it.</summary>
		[TestMethod]
		public void AfterALostAnswer_ItIsNotAskedAgain_AndTheUserIsToldWhy() {
			int count=0;
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => {
				count++;
				return MakeAnswer("Report",URL);
			});
			_kit.Api.CountAnswersToLose=10;
			StringAssert.Contains(Fail(() => Send(B.ProgramName.PDMP)),"Ask again only if you need the report.");
			Assert.AreEqual(1,count);
			_kit.Api.CountAnswersToLose=0;
			foreach((int status,string code) in new[] { (500,"internal"),(502,"pdmp_unreachable"),(503,"pdmp_busy"),(503,"audit_unavailable") }) {
				_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => throw new FakeSetupListsApi.Refusal(status,code,"The API's title."));
				_kit.TakeRequests();
				string message=Fail(() => Send(B.ProgramName.PDMP));
				Assert.AreEqual(code=="internal",message.Contains("may have been asked already"),code);
				Assert.IsFalse(message.Contains("The API's title."),code);
				CollectionAssert.AreEqual(new[] { REPORT },_kit.TakeRequests(),code);
			}
		}

		[TestMethod]
		public void WhatIsMissing_IsSaidInTheProgramsWords_AllAtOnce() {
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => throw new FakeSetupListsApi.Refusal(422,"validation_failed","The API's title.",x => x["errors"]=new JsonArray(
				new JsonObject { ["field"]="Patient.City",["message"]="x",["code"]="invalid" },new JsonObject { ["field"]="Patient.State",["message"]="x",["code"]="invalid" },new JsonObject { ["field"]="Program.Credentials",["message"]="x",["code"]="invalid" })));
			Assert.AreEqual("Patient's full address is required\r\nUsername and password are required. Set it in Setup > Program Links > Bamboo.",Fail(() => Send(B.ProgramName.Bamboo)));
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => throw new FakeSetupListsApi.Refusal(409,"certificate_on_computer","The API's title."));
			StringAssert.Contains(Fail(() => Send(B.ProgramName.Bamboo)),"where the server can't use it");
		}

		[TestMethod]
		public void WhileTheServerDoesNotAsk_TheProgramDoes() {
			_kit.Api.Serve(ApiOperations.RequestPdmpReport,call => throw new FakeSetupListsApi.Refusal(409,"not_by_server","x"));
			_kit.Api.Serve(ApiOperations.TestPdmpSetup,call => throw new FakeSetupListsApi.Refusal(409,"not_by_server","x"));
			Assert.IsNull(PdmpCalls.Request("PDMP",51,0));
			Assert.IsNull(PdmpCalls.CheckSetup("PDMP",0));
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(PdmpCalls.IsOn());
			Assert.IsTrue(B.PDMP.IsWaitCancellable,"As before.");
		}

		[TestMethod]
		public void CheckSetup_ShowsTheServersLines() {
			_kit.Api.Serve(ApiOperations.TestPdmpSetup,call => new JsonObject { ["Items"]=new JsonArray(
				new JsonObject { ["StateAbbr"]="KY",["Check"]="Url",["Level"]="Ok",["Message"]="Url is set." },
				new JsonObject { ["StateAbbr"]=null,["Check"]="Facility",["Level"]="Warning",["Message"]="FacilityID is not set." }) });
			CollectionAssert.AreEqual(new[] { "OK: Kentucky: Url is set.","Warning: FacilityID is not set." },PdmpCalls.CheckSetup("PDMP",3)!.Select(x => x.ToString()).ToArray());
			LedgerApiKit.AssertJson("{'ClinicNum':3,'ProgName':'PDMP'}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.TestPdmpSetup,call => throw new FakeSetupListsApi.Refusal(500,"internal","x"));
			Assert.IsFalse(Assert.Throws<B.PdmpException>(() => PdmpCalls.CheckSetup("PDMP",3)).Message.Contains("on its record"),"Nobody was asked about.");
		}

		///<summary>The setup's line, in the program's words, for a clinic of its own and for one that has the practice's.</summary>
		[TestMethod]
		public void TheCertificatesLine_ComesFromTheServer() {
			DateTime dateTimeNow=new DateTime(2026,6,1,12,0,0,DateTimeKind.Utc);
			JsonObject Make(long clinicNum,string? problem,string? notAfter) => new JsonObject { ["ClinicNum"]=clinicNum,["Source"]=problem=="not_set" ? "None" : problem=="on_computer" ? "Computer" : "Imported",
				["Subject"]=notAfter==null ? null : "Sample Practice",["Issuer"]=notAfter==null ? null : "Sample Issuer",["NotBefore"]=notAfter==null ? null : "2025-01-15T12:00:00Z",["NotAfter"]=notAfter,
				["Thumbprint"]=notAfter==null ? null : "AB12",["Problem"]=problem };
			JsonArray jsonArray=new JsonArray();
			_kit.Api.Serve(ApiOperations.GetProgramWhole,call => new JsonObject { ["ClientCertificates"]=jsonArray.DeepClone() });
			string? Get(long clinicNum) => PdmpCalls.GetCertificateText(1,clinicNum,dateTimeNow);
			Assert.IsNull(Get(0),"nothing is told");
			jsonArray.Add(Make(0,null,"2027-05-15T12:00:00Z"));
			jsonArray.Add(Make(3,"expired","2026-05-15T12:00:00Z"));
			jsonArray.Add(Make(4,"not_set",null));
			jsonArray.Add(Make(5,"on_computer",null));
			jsonArray.Add(Make(6,null,"2026-06-10T12:00:00Z"));
			jsonArray.Add(Make(7,"something_new","2027-05-15T12:00:00Z"));
			string practice="Sample Practice; issued by Sample Issuer; expires "+new DateTime(2027,5,15).ToShortDateString()+"; AB12";
			Assert.AreEqual(practice,Get(0));
			Assert.AreEqual(practice,Get(2),"a clinic without settings of its own");
			StringAssert.EndsWith(Get(3),"The certificate expired on "+new DateTime(2026,5,15).ToShortDateString()+".");
			Assert.AreEqual(B.PdmpCertificate.MessageNotSet,Get(4));
			StringAssert.Contains(Get(5),"where the server can't use it");
			StringAssert.EndsWith(Get(6),"(expires soon)");
			StringAssert.EndsWith(Get(7),"The server can't use this certificate.");
		}

		///<summary>A certificate of this computer's store goes to the server with its key; one whose key stays in the computer does not.</summary>
		[TestMethod]
		public void ACertificateOfTheComputer_IsExportedInMemory() {
			using RSA rsa=RSA.Create(2048);
			using X509Certificate2 certificate=new CertificateRequest("CN=Sample Practice",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)
				.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(1));
			byte[] arrayBytes=B.PdmpCertificate.Export(certificate,out string password);
			Assert.IsNotNull(arrayBytes);
			using(X509Certificate2 certificateRead=B.PdmpCertificate.Import(arrayBytes,password,DateTime.UtcNow)) {
				Assert.AreEqual(certificate.Thumbprint,certificateRead.Thumbprint);
				Assert.IsTrue(certificateRead.HasPrivateKey);
			}
			_kit.Api.Serve(ApiOperations.ImportPdmpCertificate,call => new JsonObject { ["ClinicNum"]=3,["Source"]="Imported",["Subject"]="Sample Practice",["Issuer"]="Sample Practice",["NotBefore"]=null,["NotAfter"]=null,
				["Thumbprint"]=certificate.Thumbprint,["Problem"]=null });
			StringAssert.StartsWith(B.PdmpCertificate.SaveImported(1,3,arrayBytes,password),"Sample Practice");
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(Convert.ToBase64String(arrayBytes),(string?)body["Pkcs12"]);
			Assert.AreEqual(password,(string?)body["Password"]);
			CollectionAssert.AreEqual(new[] { "POST /programs/PdmpCertificate" },_kit.TakeRequests());
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains(password) || x.Contains((string)body["Pkcs12"]!)));
			byte[] arrayPfx=certificate.Export(X509ContentType.Pkcs12,"x");
			using X509Certificate2 certificateFixed=X509CertificateLoader.LoadPkcs12(arrayPfx,"x",X509KeyStorageFlags.UserKeySet);//not marked as exportable
			Assert.IsNull(B.PdmpCertificate.Export(certificateFixed,out _));
		}

		[TestMethod]
		public void AFailedSecureConnection_IsNotTheCertificatesFault_WhereThereIsNone() {
			Exception exception=new HttpRequestException("x",new AuthenticationException("y"));
			Assert.AreEqual(B.PdmpHttp.MessageCertificateRejected,B.PdmpHttp.MapSendException(exception).Message);
			Assert.AreEqual(B.PdmpHttp.MessageNotSecure,B.PdmpHttp.MapSendException(exception,hasClientCertificate:false).Message);
		}
	}
}
