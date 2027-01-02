// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 6, 8.1, 9 and 12): the program's sends with the OpenPMS API keeping the claims, on the fake API: who owns and who sends by the
// setting's two rows and the capabilities, never written directly once the second row is there; the requests as the specification has them; its refusals in its own words, the records by name;
// a next insurance's Send answer, which the program carries out; the connection to the OpenPMS API, whose lost answer is asked for again. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.Eds;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LegacySendApiTests {
		private const string Address="api.example.com:8443";
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isSendingTheApis;
		private readonly List<string> _listLog=new List<string>();
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_isSendingTheApis=false;
			ApiClaims.FuncIsSendingTheApisOverride=() => _isSendingTheApis;
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimAttachmentSave.FuncReadClaimForTests=null;
			B.ClaimsNextInsurance.ActionSendProgram=null;
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			ApiClaims.FuncIsLegacyFilesServedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		#region Who owns, who sends
		private static SystemCapabilities Capabilities(string[] arrayFeatures,params string[] arrayExcept) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="insurance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiClaims.ResourcePath,Since="1.0",
				Operations=ApiClaims.OperationIds.Concat(ApiClaims.OperationIdsLegacySending).Except(arrayExcept).ToList(),Features=arrayFeatures.ToList() });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		///<summary>The table of the design (section 9) and of the service: the same rows, the same answer on both sides.</summary>
		[TestMethod]
		[DataRow(null,null,B.ClaimsAreaOwner.Program)]
		[DataRow(null,"1",B.ClaimsAreaOwner.Program)]
		[DataRow("0",null,B.ClaimsAreaOwner.Api)]
		[DataRow("0","1",B.ClaimsAreaOwner.Api)]
		[DataRow(" 0 ","x",B.ClaimsAreaOwner.Api)]
		[DataRow("1",null,B.ClaimsAreaOwner.Program)]
		[DataRow("1","0",B.ClaimsAreaOwner.Program)]
		[DataRow("1","",B.ClaimsAreaOwner.Program)]
		[DataRow("1","true",B.ClaimsAreaOwner.Program)]
		[DataRow("1","1",B.ClaimsAreaOwner.ApiProgramSends)]
		[DataRow("1"," 1 ",B.ClaimsAreaOwner.ApiProgramSends)]
		[DataRow("","1",B.ClaimsAreaOwner.ApiProgramSends)]
		public void TheTwoRows_AreReadAsTheApiReadsThem(string? legacy,string? sendingOnly,B.ClaimsAreaOwner claimsAreaOwner) {
			Assert.AreEqual(claimsAreaOwner,B.ClaimsLegacySetting.GetOwnerFromValues(legacy,sendingOnly));
		}

		[TestMethod]
		public void WhileTheProgramSends_TheAreaIsServed_OrRefused_NeverTheProgramsOwn() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider(),x => System.Threading.Tasks.Task.Delay(-1),x => { });
			void Check(Func<SystemCapabilities?> func,bool hasAddress=true) => ApiClaims.CheckServedForProgramSends(hasAddress,func,apiFailFast,Address);
			Check(() => Capabilities(new[] { ApiClaims.FeatureClaimsArea,ApiClaims.FeatureLegacySending }));
			foreach(Func<SystemCapabilities?> func in new Func<SystemCapabilities?>[] {
				() => Capabilities(new[] { ApiClaims.FeatureClaimsArea }),//the service of today: it lists the operations, not the feature
				() => Capabilities(new[] { ApiClaims.FeatureLegacySending }),
				() => Capabilities(new[] { ApiClaims.FeatureClaimsArea,ApiClaims.FeatureLegacySending },"finishLegacyClaimSend"),
				() => Capabilities(new[] { ApiClaims.FeatureClaimsArea,ApiClaims.FeatureLegacySending },"saveClaimEdit"),
				() => null })
			{
				ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Check(func));
				StringAssert.StartsWith(ex.Message,"This version of Open PMS needs a newer OpenPMS API for claims.");
				Assert.AreEqual(ApiArea.Claims,ex.ApiArea);
			}
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NO_ADDRESS,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Check(() => throw new InvalidOperationException("not asked"),false)).Code);
			StringAssert.Contains(Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Check(() => throw new ApiConfigurationException("No certificate is set."))).Message,"No certificate is set.");
			Assert.ThrowsExactly<ApiException>(() => Check(() => throw new ApiException("x",401,"session_ended","","The session ended.")),"The session's own words, as with the setting off.");
			Assert.IsFalse(apiFailFast.IsFailing());
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,
				Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Check(() => throw new ApiException("getCapabilities",0,"no_answer","","No answer."))).Code);
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => Check(() => throw new InvalidOperationException("not asked"))).Code);
		}

		[TestMethod]
		public void GetSender_ByTheAreaAndTheSetting() {
			Assert.AreEqual(ClaimsSender.ProgramAskingApi,ApiClaims.GetSender());
			Assert.IsTrue(ApiClaims.IsClaimsAreaServed() && ApiClaims.IsProgramSendingForApi() && !ApiClaims.IsSendingTheApis() && !ApiClaims.IsSendingTheApisKept());
			Assert.IsTrue(OpenPmsApiClearinghouse.IsClaimsAreaTheApis() && !OpenPmsApiClearinghouse.IsSendingTheApis(),"The two questions.");
			_isSendingTheApis=true;
			Assert.AreEqual(ClaimsSender.Api,ApiClaims.GetSender());
			ApiClaims.FuncIsSendingTheApisOverride=null;
			Assert.AreEqual(ClaimsSender.Api,ApiClaims.GetSender(),"The API sends what it owns, unless the setting says otherwise.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
			Assert.AreEqual(ClaimsSender.Program,ApiClaims.GetSender());
			Assert.IsFalse(ApiClaims.IsProgramSendingForApi() || ApiClaims.IsSendingTheApis());
			ApiRouting.FuncIsRoutedOverride=x => throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,"");
			Assert.IsTrue(OpenPmsApiClearinghouse.IsSendingTheApis(),"The API away: nothing is sent, and nothing asked about it.");
		}

		[TestMethod]
		public void WhatIsUnderWay_NamesTheProgramsSends() {
			Assert.AreEqual("",ApiClaims.GetInFlightText(new ClaimsOwnerInFlight { LegacySendsOpen=0 }));
			Assert.AreEqual("Under way in the OpenPMS API: 1 batch being sent by Open PMS, or not known to have gone out.",ApiClaims.GetInFlightText(new ClaimsOwnerInFlight { LegacySendsOpen=1 }));
			StringAssert.Contains(ApiClaims.GetInFlightText(new ClaimsOwnerInFlight { LegacySendsOpen=2,DeliveriesOpen=1 }),"2 batches being sent by Open PMS, or not known to have gone out, 1 delivery not");
		}
		#endregion Who owns, who sends

		#region The requests
		private static object Send(string state="Sending") {
			return new { LegacySendNum=31,State=state,BatchNumber=41,ClearinghouseNum=3,ComputerName="WORKSTATION-1",Context="EditClaim",DateTimeBegun="2026-12-25T18:00:00Z",
				DateTimeExpected="2026-12-25T18:15:00Z",IsResend=false,UserNum=7,Claims=new[] { new { ClaimNum=81,State=state } } };
		}

		private static void AssertJson(string expected,FakeClaimsApi.Call call) {
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected),call.BodyJson),call.Body);
		}

		[TestMethod]
		public void TheOperations_AsTheSpecificationHasThem() {
			Fake.AnswerJson("beginLegacyClaimSend",Send());
			Fake.AnswerJson("finishLegacyClaimSend",Send("Sent"));
			Fake.AnswerJson("getLegacyClaimSend",Send("Sent"));
			Fake.AnswerJson("listLegacyClaimSends",new { Items=new[] { Send() },ServerDateTime="2026-12-25T18:00:00Z" });
			Fake.AnswerJson("settleLegacyClaimSend",Send("NotSent"));
			LegacySendApi legacySendApi=new LegacySendApi(isBackground:false);
			LegacyClaimSend legacyClaimSend=legacySendApi.Begin(new BeginLegacyClaimSendRequest { ClaimNums=new List<long> { 81 },ClearinghouseNum=3,Context="EditClaim",ComputerName="WORKSTATION-1",
				IsResend=true,SendAnyway=new List<long> { 88 },Answers=new Dictionary<string,string> { { "next_insurance_claims","Send" } } },"key-of-the-send");
			Assert.AreEqual((31L,41,TimeSpan.FromMinutes(15)),(legacyClaimSend.LegacySendNum,legacyClaimSend.BatchNumber,legacyClaimSend.DateTimeExpected-legacyClaimSend.DateTimeBegun));
			Assert.AreEqual("Sent",legacySendApi.Finish(31,new FinishLegacyClaimSendRequest { Result="Sent",HandedOver="FileWritten",MessageText="ISA*SYNTHETIC~" }).State);
			Assert.AreEqual(31L,legacySendApi.Get(31).LegacySendNum);
			Assert.AreEqual(1,new LegacySendApi(isBackground:true).ListOpen(81).Count);
			Assert.AreEqual(1,legacySendApi.ListOpen(0).Count);
			Assert.AreEqual("NotSent",ApiClaims.SettleLegacyClaimSend(31,isSent:false,"WORKSTATION-1",x => null,new List<long> { 81,81 })!.State);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			CollectionAssert.AreEqual(new[] { "beginLegacyClaimSend","finishLegacyClaimSend","getLegacyClaimSend","listLegacyClaimSends","listLegacyClaimSends","settleLegacyClaimSend" },
				listCalls.Select(x => x.OperationId).ToList());
			AssertJson("{\"ClaimNums\":[81],\"ClearinghouseNum\":3,\"Context\":\"EditClaim\",\"ComputerName\":\"WORKSTATION-1\",\"IsResend\":true,\"SendAnyway\":[88],"
				+"\"Answers\":{\"next_insurance_claims\":\"Send\"}}",listCalls[0]);
			AssertJson("{\"Result\":\"Sent\",\"HandedOver\":\"FileWritten\",\"MessageText\":\"ISA*SYNTHETIC~\"}",listCalls[1]);
			Assert.AreEqual("/claims/LegacySends/31/Finish",listCalls[1].Path);
			Assert.AreEqual("?State=Open&ClaimNum=81",listCalls[3].Query);
			Assert.AreEqual("?State=Open",listCalls[4].Query);
			AssertJson("{\"Outcome\":\"NotSent\",\"ClaimNums\":[81],\"ComputerName\":\"WORKSTATION-1\"}",listCalls[5]);
			List<RecordedRequest> listRequests=_server.GetRequests().FindAll(x => x.PathAndQuery.Contains("/LegacySends"));
			Assert.AreEqual("key-of-the-send",listRequests[0].GetHeader("Idempotency-Key"));
			CollectionAssert.AreEqual(new[] { "","","","true","","" },listRequests.Select(x => x.GetHeader("Openpms-Background")).ToList(),"What the program asks by itself keeps no session open.");
		}

		///<summary>Before the setting is switched off: sends of the last days whose reports would no longer come by themselves. Those that went through the OpenPMS API's own connection do not count.</summary>
		[TestMethod]
		public void SendsOfTheLastDays_ThroughAnotherClearinghouse() {
			DateTimeOffset dateTimeBegun=new DateTimeOffset(2026,12,25,18,0,0,TimeSpan.Zero);//Send's
			Fake.AnswerJson("listLegacyClaimSends",new { Items=new[] { Send("Sent") },ServerDateTime="2026-12-25T18:00:00Z" });
			Assert.IsTrue(ApiClaims.HasLegacyClaimSendsSince(dateTimeBegun,x => x==3));
			Assert.AreEqual("?State=Sent",Fake.Calls.Single().Query);
			Assert.IsFalse(ApiClaims.HasLegacyClaimSendsSince(dateTimeBegun.AddSeconds(1),x => true));
			Assert.IsFalse(ApiClaims.HasLegacyClaimSendsSince(dateTimeBegun,x => false));
		}

		///<summary>The API gives the newest 1,000 and no more: whether an older one counts is not known then, so staff are told.</summary>
		[TestMethod]
		public void SendsOfTheLastDays_WhenTheListIsFull() {
			DateTimeOffset dateTimeBegun=new DateTimeOffset(2026,12,25,18,0,0,TimeSpan.Zero);//Send's
			Fake.AnswerJson("listLegacyClaimSends",new { Items=Enumerable.Range(0,1000).Select(x => Send("Sent")).ToArray(),ServerDateTime="2026-12-25T18:00:00Z" });
			Assert.IsTrue(ApiClaims.HasLegacyClaimSendsSince(dateTimeBegun,x => false));
			Assert.IsFalse(ApiClaims.HasLegacyClaimSendsSince(dateTimeBegun.AddSeconds(1),x => false));
		}

		[TestMethod]
		public void TheRequestsThatAreNoSend_AsTheSpecificationHasThem() {
			Fake.AnswerJson("beginLegacyRequest",new { LegacyRequestNum=5,Kind="ClaimValidation",State="Waiting",DateTimeExpected="2026-12-25T18:15:00Z",BatchNumber=42 });
			Fake.AnswerJson("finishLegacyRequest",new { LegacyRequestNum=5,Kind="ClaimValidation",State="Answered",DateTimeExpected="2026-12-25T18:15:00Z",EtransNum=900 });
			Assert.AreEqual(42,LegacyRequests.BeginValidation(3,81,isNumberNeeded:true).BatchNumber);
			LegacyRequests.BeginValidation(3,81,isNumberNeeded:false);
			Assert.AreEqual(900L,LegacyRequests.FinishValidation(5,LegacyRequests.TypeXConnect,"{}","{\"status\":{}}")!.EtransNum);
			LegacyRequests.FinishValidation(5,LegacyRequests.TypeXConnect,"{}",null);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			string computer=(string)listCalls[0].BodyJson!["ComputerName"]!;
			AssertJson("{\"Kind\":\"ClaimValidation\",\"ClearinghouseNum\":3,\"ClaimNum\":81,\"ComputerName\":\""+computer+"\"}",listCalls[0]);
			AssertJson("{\"Kind\":\"ClaimValidation\",\"ClearinghouseNum\":3,\"ClaimNum\":81,\"ComputerName\":\""+computer+"\",\"NeedsBatchNumber\":false}",listCalls[1]);
			AssertJson("{\"Result\":\"Answered\",\"RequestType\":\"XConnect\",\"MessageText\":\"{}\",\"ResponseText\":\"{\\\"status\\\":{}}\"}",listCalls[2]);
			AssertJson("{\"Result\":\"Failed\",\"RequestType\":\"XConnect\",\"MessageText\":\"{}\"}",listCalls[3]);
			Assert.IsTrue(LegacyRequests.IsUsed());
			_isSendingTheApis=true;
			Assert.IsFalse(LegacyRequests.IsUsed());
		}

		///<summary>READS-RD6, section 18: the program's own road (read, check and write the claims) stays for an API without the feature, and in a build that does not read the claims through it.</summary>
		[TestMethod]
		public void TheFiles_AreTheApis_OnlyWithTheFeature() {
			Assert.IsFalse(ApiClaims.IsLegacyFilesServed(null));
			Assert.IsFalse(ApiClaims.IsLegacyFilesServed(Capabilities(new[] { ApiClaims.FeatureClaimsArea,ApiClaims.FeatureLegacySending })));
			Assert.IsTrue(ApiClaims.IsLegacyFilesServed(Capabilities(new[] { ApiClaims.FeatureClaimsArea,ApiClaims.FeatureLegacySending,ApiClaims.FeatureLegacyFiles })));
			bool isServed=true;
			ApiClaims.FuncIsLegacyFilesServedOverride=() => isServed;
			Assert.IsFalse(ApiClaims.IsMakingTheFiles() || ApiClaims.IsCheckingTheClaims() || LegacyRequests.IsFileOfApi(),"This build does not read the claims through the API.");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			Assert.IsTrue(ApiClaims.IsMakingTheFiles() && ApiClaims.IsCheckingTheClaims() && LegacyRequests.IsFileOfApi());
			_isSendingTheApis=true;
			Assert.IsFalse(ApiClaims.IsMakingTheFiles() || LegacyRequests.IsFileOfApi());
			Assert.IsTrue(ApiClaims.IsCheckingTheClaims(),"What the API sends it checks.");
			_isSendingTheApis=false;
			isServed=false;
			Assert.IsFalse(ApiClaims.IsMakingTheFiles() || ApiClaims.IsCheckingTheClaims() || LegacyRequests.IsFileOfApi());
		}

		[TestMethod]
		public void AValidation_GetsItsFile_OrIsNotMade() {
			object Answer(object? files) => new { LegacyRequestNum=5,Kind="ClaimValidation",State="Waiting",DateTimeExpected="2026-12-25T18:15:00Z",BatchNumber=42,Files=files };
			FakeAnswer answer=FakeClaimsApi.Json(200,Answer(new[] { new { ClaimNum=81,Text="ISA*SYNTHETIC~\r\n" } }));
			Fake.Answer("beginLegacyRequest",x => answer);
			Assert.AreEqual("ISA*SYNTHETIC~\r\n",LegacyRequests.BeginValidation(3,81,isNumberNeeded:true,isWithFile:true).Files!.Single().Text);
			Assert.AreEqual(true,(bool)Fake.Calls.Single().BodyJson!["WithFiles"]!);
			answer=FakeClaimsApi.Json(200,Answer(null));
			Assert.AreEqual(LegacyRequests.TextNoFile,Assert.ThrowsExactly<CodeBase.ODException>(() => LegacyRequests.BeginValidation(3,81,isNumberNeeded:true,isWithFile:true)).Message);
			answer=FakeClaimsApi.Problem(422,ApiClaims.CodeFormatNotMade,"The OpenPMS API does not make files in this format",null);
			StringAssert.Contains(Assert.ThrowsExactly<CodeBase.ODException>(() => LegacyRequests.BeginValidation(3,81,isNumberNeeded:true,isWithFile:true)).Message,"does not make files in this format");
		}

		private sealed class XConnectStandIn:System.Net.Http.HttpMessageHandler {
			public readonly List<string> ListBodies=new List<string>();
			public bool IsAway;

			protected override async System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage httpRequestMessage,System.Threading.CancellationToken cancellationToken) {
				ListBodies.Add(string.Join(",",httpRequestMessage.Headers.GetValues("username"))+"|"+await httpRequestMessage.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
				if(IsAway) {
					throw new System.Net.Http.HttpRequestException("The line is down.");
				}
				return new System.Net.Http.HttpResponseMessage { Content=new System.Net.Http.StringContent("{\"status\":{\"code\":0},\"transactionId\":7}",System.Text.Encoding.UTF8,"application/json") };
			}
		}

		///<summary>XConnect's check of a claim that the API writes: begun first, sent as it came with the sign-in, finished with the answer alone, or with none when it did not come.</summary>
		[TestMethod]
		public void XConnectsCheck_SendsTheApisText() {
			const string TEXT="{\"claim\":{\"id\":\"SYNTHETIC\"}}";
			FakeAnswer answer=FakeClaimsApi.Json(200,new { LegacyRequestNum=6,Kind="ClaimValidation",State="Waiting",DateTimeExpected="2026-12-25T18:15:00Z",Files=new[] { new { ClaimNum=81,Text=TEXT } } });
			Fake.Answer("beginLegacyRequest",x => answer);
			Fake.AnswerJson("finishLegacyRequest",new { LegacyRequestNum=6,Kind="ClaimValidation",State="Finished",DateTimeExpected="2026-12-25T18:15:00Z" });
			XConnectStandIn xConnectStandIn=new XConnectStandIn();
			XConnect.HttpHandlerForTests=xConnectStandIn;
			try {
				B.Clearinghouse clearinghouse=new B.Clearinghouse { ClearinghouseNum=3,LoginID="sample",Password="sample",LocationID="sample-key" };
				Assert.AreEqual(7,XConnect.ValidateFileOfApi(clearinghouse,81,TimeSpan.FromSeconds(10)).transactionId);
				Assert.AreEqual("sample|"+TEXT,xConnectStandIn.ListBodies.Single());
				JsonObject begin=Fake.Calls.First(x => x.OperationId=="beginLegacyRequest").BodyJson!.AsObject();
				Assert.AreEqual((true,false,3L),((bool)begin["WithFiles"]!,(bool)begin["NeedsBatchNumber"]!,(long)begin["ClearinghouseNum"]!));
				JsonObject finish=Fake.Calls.Last(x => x.OperationId=="finishLegacyRequest").BodyJson!.AsObject();
				Assert.AreEqual(("Answered","XConnect",false),((string)finish["Result"]!,(string)finish["RequestType"]!,finish["MessageText"]!=null));
				StringAssert.Contains((string)finish["ResponseText"]!,"transactionId");
				xConnectStandIn.IsAway=true;
				Assert.Throws<Exception>(() => XConnect.ValidateFileOfApi(clearinghouse,81,TimeSpan.FromSeconds(10)));
				finish=Fake.Calls.Last(x => x.OperationId=="finishLegacyRequest").BodyJson!.AsObject();
				Assert.AreEqual(("Failed",false),((string)finish["Result"]!,finish["ResponseText"]!=null));
				answer=FakeClaimsApi.Problem(422,"claims_invalid","These are gone from the database: the patient.",null);
				int count=xConnectStandIn.ListBodies.Count;
				StringAssert.Contains(Assert.ThrowsExactly<CodeBase.ODException>(() => XConnect.ValidateFileOfApi(clearinghouse,81,TimeSpan.FromSeconds(10))).Message,"the patient");
				Assert.AreEqual(count,xConnectStandIn.ListBodies.Count,"Nothing is asked then.");
			}
			finally {
				XConnect.HttpHandlerForTests=null;
			}
		}

		///<summary>The check of one claim, as every window but Insurance Claims asks for it: the API's words, without a provider's term date, which holds no claim there.</summary>
		[TestMethod]
		public void OneClaim_IsCheckedByTheApi_WithoutTheDatabase() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			ApiClaims.FuncIsLegacyFilesServedOverride=() => true;
			FakeAnswer fakeAnswer=null!;
			Fake.Answer("validateClaims",x => fakeAnswer);
			B.ClaimSendQueueItem Check(object answer) {
				fakeAnswer=FakeClaimsApi.Json(200,new { Items=new[] { answer } });
				B.ClaimSendQueueItem claimSendQueueItem=new B.ClaimSendQueueItem { ClaimNum=81,MissingData="old",Warnings="old" };
				return Eclaims.GetMissingData(new B.Clearinghouse(),claimSendQueueItem);
			}
			B.ClaimSendQueueItem item=Check(new { ClaimNum=81,CanSend=false,MissingData=new[] { "SubscriberID","Treating Provider invalid Term Date","Patient City" },Warnings=new[] { "Attachments set to Mail","x" } });
			Assert.AreEqual(("SubscriberID, Patient City","Attachments set to Mail, x",""),(item.MissingData,item.Warnings,item.ErrorsPreventingSave));
			item=Check(new { ClaimNum=81,CanSend=false,MissingData=new[] { "Billing Provider invalid Term Date" },Warnings=Array.Empty<string>() });
			Assert.AreEqual(("",""),(item.MissingData,item.Warnings));
			item=Check(new { ClaimNum=81,CanSend=false,MissingData=new[] { "Claim insurance plan record missing.  Please recreate claim." },Warnings=Array.Empty<string>() });
			Assert.AreEqual(item.MissingData,item.ErrorsPreventingSave);
			Assert.AreNotEqual("",item.ErrorsPreventingSave);
			item=Check(new { ClaimNum=82,CanSend=true,MissingData=Array.Empty<string>(),Warnings=Array.Empty<string>() });
			Assert.AreEqual(B.ClaimsSendRouted.TextNotChecked,item.MissingData,"Another claim's answer checks nothing.");
			fakeAnswer=FakeClaimsApi.Problem(403,"clinic_restricted","You cannot see this claim",null);
			item=Eclaims.GetMissingData(new B.Clearinghouse(),new B.ClaimSendQueueItem { ClaimNum=81 });
			StringAssert.StartsWith(item.MissingData,B.ClaimsSendRouted.TextNotChecked+" You cannot see this claim");
		}

		///<summary>What EDS's own rules found comes with the kind Connection and fills the EDS window's rows; all else is one row, as with the program's own checks. EDS is asked only without an error.</summary>
		[TestMethod]
		public void TheEdsWindow_ListsWhatTheApiFound() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims || x==ApiArea.Patients || x==ApiArea.InsuranceSetup;//so that nothing asks a database
			ApiClaims.FuncIsLegacyFilesServedOverride=() => true;
			B.Clearinghouse clearinghouse=new B.Clearinghouse { CommBridge=B.EclaimsCommBridge.EDS,IsAttachmentSendAllowed=true,LoginID="sample",Password="Sample" };
			B.Claim claim=new B.Claim { ClaimNum=81,ClaimType="P",ClaimStatus="W",Narrative="",AttachmentID="" };
			FakeAnswer fakeAnswer=null!;
			Fake.Answer("validateClaims",x => fakeAnswer);//AnswerJson only adds one behind the one before
			EdsValidationResult Validate(string[] missingData,string[] warnings,object[]? findings) {
				fakeAnswer=FakeClaimsApi.Json(200,new { Items=new[] { new { ClaimNum=81,CanSend=missingData.Length==0,MissingData=missingData,Warnings=warnings,Findings=findings } } });
				return EdsClaimValidation.ValidateLocal(claim,clearinghouse,Eclaims.GetMissingData(clearinghouse,new B.ClaimSendQueueItem { ClaimNum=81 }));
			}
			string GetRows(EdsValidationResult result) {
				return string.Join(" / ",result.ListIssues.Select(x => x.Severity+" "+x.Source+" "+x.Location+" | "+x.Message+" | "+x.HowToFix));
			}
			try {
				EdsValidationResult result=Validate(new[] { "EDS: Billing provider: The NPI is not valid.","SubscriberID","Treating Provider invalid Term Date" },new[] { "EDS: Carrier: Paper only." },new object[] {
					new { Kind="Connection",IsWarning=false,Text="EDS: Billing provider: The NPI is not valid.",Place="Billing provider",Message="The NPI is not valid.",HowToFix="Correct it in Lists, Providers." },
					new { Kind="Other",IsWarning=false,Text="SubscriberID" },new { Kind="TermDate",IsWarning=false,Text="Treating Provider invalid Term Date" },
					new { Kind="Connection",IsWarning=true,Text="EDS: Carrier: Paper only.",Place="Carrier",Message="Paper only.",HowToFix="" } });
				Assert.AreEqual("Error Local Claim data | Missing or invalid: SubscriberID | Fix the claim data in Edit Claim, the patient, the plan or the provider. / "
					+"Error Local Billing provider | The NPI is not valid. | Correct it in Lists, Providers. / Warning Local Carrier | Paper only. | ",GetRows(result));
				Assert.IsFalse(EdsClaimValidation.CanAskEds(result,clearinghouse));
				result=Validate(Array.Empty<string>(),Array.Empty<string>(),Array.Empty<object>());
				Assert.AreEqual(0,result.ListIssues.Count);
				Assert.IsTrue(EdsClaimValidation.CanAskEds(result,clearinghouse));
				//An API that does not say the kinds yet
				result=Validate(new[] { "EDS: The NPI is not valid.","SubscriberID" },new[] { "x" },null);
				StringAssert.Contains(GetRows(result),"Missing or invalid: EDS: The NPI is not valid., SubscriberID |");
				fakeAnswer=FakeClaimsApi.Problem(403,"clinic_restricted","You cannot see this claim",null);
				result=EdsClaimValidation.ValidateLocal(claim,clearinghouse,Eclaims.GetMissingData(clearinghouse,new B.ClaimSendQueueItem { ClaimNum=81 }));
				StringAssert.Contains(GetRows(result),"You cannot see this claim");
				Assert.IsTrue(result.HasErrors);
				//What the API's row of the clearinghouse is without counts as there: the call to EDS gets it
				B.Clearinghouse clearinghouseApi=new B.Clearinghouse { CommBridge=B.EclaimsCommBridge.EDS,IsAttachmentSendAllowed=true };
				Assert.IsFalse(EdsClaimValidation.IsRemoteValidationOn(clearinghouseApi));
				typeof(B.TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(clearinghouseApi,new object[] { new[] { "LoginID","Password" } });
				Assert.IsTrue(EdsClaimValidation.IsRemoteValidationOn(clearinghouseApi));
				Assert.AreEqual("",EdsClaimValidation.GetRemoteOffReason(clearinghouseApi));
			}
			finally {
				EdsClaimValidation.ClearLastResults();
			}
		}

		///<summary>While the API sends the claims they don't go through the program's own connection to EDS, so EDS is not asked about them.</summary>
		[TestMethod]
		public void Eds_IsNotAsked_WhileTheApiSends() {
			B.Clearinghouse clearinghouse=new B.Clearinghouse { CommBridge=B.EclaimsCommBridge.EDS,IsAttachmentSendAllowed=true,LoginID="sample",Password="Sample" };
			B.Claim claim=new B.Claim { ClaimNum=81,ClaimType="P",ClaimStatus="W" };
			Assert.IsTrue(OpenPmsDental.EdsValidationL.IsEds(clearinghouse));
			Assert.AreNotEqual("",OpenPmsDental.EdsValidationL.GetEdsTabText(claim,clearinghouse));
			_isSendingTheApis=true;
			Assert.IsFalse(OpenPmsDental.EdsValidationL.IsEds(clearinghouse));
			Assert.AreEqual("",OpenPmsDental.EdsValidationL.GetEdsTabText(claim,clearinghouse));
			Assert.IsTrue(OpenPmsDental.EdsValidationL.ValidateBeforeSend(claim,clearinghouse,new B.ClaimSendQueueItem { ClaimNum=81 }));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		///<summary>The claims that an answered question sends: one question for all of them, and each its own findings.</summary>
		[TestMethod]
		public void SeveralClaims_AreCheckedInOneQuestion() {
			List<B.ClaimSendQueueItem> listItems=new[] { 81L,82L,83L }.Select(x => new B.ClaimSendQueueItem { ClaimNum=x,MissingData="",Warnings="" }).ToList();
			Assert.IsFalse(B.ClaimsSendRouted.CheckAll(listItems),"The program checks each by itself.");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
			ApiClaims.FuncIsLegacyFilesServedOverride=() => true;
			int countCalls=Fake.Calls.Count;
			Assert.IsFalse(B.ClaimsSendRouted.CheckAll(new List<B.ClaimSendQueueItem>()));
			Assert.AreEqual(countCalls,Fake.Calls.Count,"Nothing to ask.");
			Fake.AnswerJson("validateClaims",new { Items=new[] { new { ClaimNum=82,CanSend=false,MissingData=new[] { "Patient City" },Warnings=Array.Empty<string>() },
				new { ClaimNum=81,CanSend=true,MissingData=Array.Empty<string>(),Warnings=new[] { "x" } } } });
			Assert.IsTrue(B.ClaimsSendRouted.CheckAll(listItems));
			Assert.AreEqual(countCalls+1,Fake.Calls.Count);
			Assert.AreEqual("|x;Patient City|;"+B.ClaimsSendRouted.TextNotChecked+"|",string.Join(";",listItems.Select(x => x.MissingData+"|"+x.Warnings)));
		}

		///<summary>The API's refusal says which claims, since when, by whom and on which computer: that is what staff read. It never reaches the log.</summary>
		[TestMethod]
		public void ARefusalsDetail_IsForStaff_AndNotForTheLog() {
			foreach((string operationId,Action action) in new (string,Action)[] {
				("beginLegacyClaimSend",() => ApiClaims.BeginLegacyClaimSend(new BeginLegacyClaimSendRequest { Context="SendClaims" },"k")),
				("saveClaimEdit",() => ApiClaims.UndoClaimSends(new List<long> { 1 })) })
			{
				Fake.AnswerProblem(operationId=="saveClaimEdit" ? "undoClaimSends" : operationId,409,"claim_being_sent","The claim is being sent to the insurance",
					detail:"Claim 81 is being sent to the insurance since 12/25/2026 3:05 PM by a colleague on WORKSTATION-2.");
				ApiException ex=Assert.ThrowsExactly<ApiException>(action);
				Assert.AreEqual("Claim 81 is being sent to the insurance since 12/25/2026 3:05 PM by a colleague on WORKSTATION-2.",ex.UserDetail);
				Assert.IsFalse(ex.ToLogLine().Contains("WORKSTATION-2"));
			}
			Assert.IsFalse(_listLog.Any(x => x.Contains("WORKSTATION-2")));
			Fake.AnswerProblem("sendClaims",409,"claims_sent_by_program","Open PMS sends the claims",detail:"Close this window and open it again.");
			Assert.AreEqual("Close this window and open it again.",Assert.ThrowsExactly<ApiException>(() => ApiClaims.SendClaims(new List<long> { 81 },x => null)).UserDetail);
		}
		#endregion The requests

		///<summary>LS-5, the claims kept by the API: an attachment window's save sends only what the window changed, on the claim as it is by then; the setting of who sends has no part in it.</summary>
		[TestMethod]
		public void TheAttachmentsSave_SendsOnlyWhatTheWindowChanged() {
			B.ClaimAttach MakeAttach(string fileName) => new B.ClaimAttach { ActualFileName=fileName,DisplayedFileName="Picture "+fileName,ImageReferenceId=7 };
			B.Claim claimStored=new B.Claim { ClaimNum=81,ClaimStatus="W",ClaimNote="",AttachedFlags="Mail",AttachmentID="",Narrative="" };
			claimStored.Attachments.Add(MakeAttach("a.jpg"));
			B.Claim claimWindow=claimStored.Copy();
			B.ClaimAttachmentSave.FuncReadClaimForTests=x => x==81 ? claimStored.Copy() : null;
			B.ClaimAttachmentSave claimAttachmentSave=new B.ClaimAttachmentSave(claimWindow);
			//Nothing changed: nothing is saved.
			claimAttachmentSave.Save();
			CollectionAssert.AreEqual(new[] { "getClaim" },Fake.Calls.Select(x => x.OperationId).ToList());
			//Meanwhile somebody else sent the claim, wrote a narrative, set a flag and attached a file.
			claimStored.ClaimStatus="S";
			claimStored.ClaimNote="Somebody's note";
			claimStored.Narrative="Somebody's narrative";
			claimStored.AttachedFlags="Perio,Mail";
			claimStored.Attachments.Add(MakeAttach("b.jpg"));
			claimWindow.AttachedFlags="Misc,Submitted";
			claimWindow.AttachmentID="DXC-1";
			claimWindow.Attachments.Add(MakeAttach("c.jpg"));
			int count=Fake.Calls.Count;
			int countSaved=0;
			Fake.Answer("saveClaimEdit",x => {
				if(countSaved++==0) {//and saves once more, just now
					claimStored.Attachments.Add(MakeAttach("d.jpg"));
					return FakeClaimsApi.Problem(412,"precondition_failed","Changed",null);
				}
				return FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },"\"6\"");
			});
			claimAttachmentSave.Save();
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Skip(count).ToList();
			CollectionAssert.AreEqual(new[] { "getClaim","saveClaimEdit","getClaim","saveClaimEdit" },listCalls.Select(x => x.OperationId).ToList());
			string FileJson(string fileName) => "{\"ActualFileName\":\""+fileName+"\",\"DisplayedFileName\":\"Picture "+fileName+"\",\"ImageReferenceId\":7}";
			AssertJson("{\"Claim\":{\"AttachedFlags\":\"Perio,Misc,Submitted\",\"AttachmentID\":\"DXC-1\"},"
				+"\"Attachments\":["+string.Join(",",new[] { "a.jpg","b.jpg","d.jpg","c.jpg" }.Select(FileJson))+"]}",listCalls[3]);
			Assert.AreEqual("\"1\"",listCalls[3].IfMatch);
			//The next save of the same window begins from this one: only the narrative.
			count=Fake.Calls.Count;
			claimWindow.Narrative="n";
			claimAttachmentSave.Save();
			AssertJson("{\"Claim\":{\"Narrative\":\"n\"}}",Fake.Calls.Skip(count).Last());
		}

		///<summary>A refusal keeps the number the clearinghouse knows the attachments by. A claim that is gone is said so.</summary>
		[TestMethod]
		public void TheAttachmentsSave_Refused() {
			B.Claim claimStored=new B.Claim { ClaimNum=81,ClaimStatus="W",AttachedFlags="Mail" };
			B.ClaimAttachmentSave.FuncReadClaimForTests=x => claimStored?.Copy();
			B.Claim claimWindow=claimStored.Copy();
			B.ClaimAttachmentSave claimAttachmentSave=new B.ClaimAttachmentSave(claimWindow);
			claimWindow.AttachmentID="DXC-1";
			Fake.AnswerProblem("saveClaimEdit",409,"claim_being_sent","The claim is being sent to the insurance");
			string message=Assert.ThrowsExactly<CodeBase.ODException>(() => claimAttachmentSave.Save()).Message;
			StringAssert.StartsWith(message,B.ClaimAttachmentSave.TextNotSaved+"\r\nThe claim is being sent to the insurance");
			StringAssert.EndsWith(message,B.ClaimAttachmentSave.TextVendorHasThem+" DXC-1");
			//EDS: the images go after the save, so nothing was sent.
			message=Assert.ThrowsExactly<CodeBase.ODException>(() => claimAttachmentSave.Save(isAtClearinghouse:false)).Message;
			StringAssert.StartsWith(message,B.ClaimAttachmentSave.TextNotSaved+"\r\nThe claim is being sent to the insurance");
			StringAssert.EndsWith(message,"\r\n\r\n"+B.ClaimAttachmentSave.TextNothingSent);
			Assert.IsFalse(message.Contains(B.ClaimAttachmentSave.TextVendorHasThem) || message.Contains("DXC-1"),message);
			claimAttachmentSave.Revert();
			Assert.AreEqual("",claimWindow.AttachmentID);
			claimWindow.Narrative="n";
			claimStored=null!;
			Assert.AreEqual(B.ClaimAttachmentSave.TextNotSaved+"\r\n"+B.ClaimAttachmentSave.TextClaimGone,Assert.ThrowsExactly<CodeBase.ODException>(() => claimAttachmentSave.Save()).Message);
		}

		///<summary>LS-5: a report as the program fetched it.</summary>
		[TestMethod]
		public void AReport_AsSpecified() {
			Fake.AnswerJson("importLegacyReport",new ImportLegacyReportResponse { Etype="Acknowledge_999",EtransNums=new List<long> { 900 } });
			ImportLegacyReportResponse importLegacyReportResponse=new LegacySendApi(isBackground:true).ImportReport(new ImportLegacyReportRequest { ClearinghouseNum=3,MessageText="ISA*",
				DateTimeReport=new DateTimeOffset(2026,12,1,8,30,0,TimeSpan.Zero) },"opms-report3-1");
			Assert.AreEqual(900L,importLegacyReportResponse.EtransNums.Single());
			AssertJson("{\"ClearinghouseNum\":3,\"MessageText\":\"ISA*\",\"DateTimeReport\":\"2026-12-01T08:30:00+00:00\"}",Fake.Calls.Single());
			Assert.AreEqual("opms-report3-1",_server.GetRequests().Last().GetHeader("Idempotency-Key"));
		}

		#region The next insurance
		///<summary>While the program sends, the API only sets the claims of a Send answer waiting, for every operation that asks: the program sends them, as it prints a Print answer's.</summary>
		[TestMethod]
		[DataRow("Send",false,"send 91,92")]
		[DataRow("Send",true,"")]
		[DataRow("Print",false,"print 91,92")]
		[DataRow("WaitingToSend",false,"")]
		public void ANextInsurancesAnswer_IsCarriedOutByWhoSends(string answer,bool isSendingTheApis,string expected) {
			_isSendingTheApis=isSendingTheApis;
			List<string> listDone=new List<string>();
			B.ClaimsNextInsurance.ActionSendProgram=x => listDone.Add("send "+string.Join(",",x));
			B.ClaimsNextInsurance.ActionPrintProgram=x => listDone.Add("print "+string.Join(",",x));
			ApiQuestion apiQuestion=new ApiQuestion("next_insurance_claims","t",new List<(string,string)> { ("a",answer) },new List<long> { 91,92 });
			Assert.AreEqual("done",B.ClaimsNextInsurance.SendAsking(funcAsk => {
				Assert.AreEqual(answer,funcAsk(apiQuestion));
				Assert.AreEqual(0,listDone.Count,"After the request, never before.");
				return "done";
			},x => answer));
			Assert.AreEqual(expected,string.Join("|",listDone));
			listDone.Clear();
			Assert.IsNull(B.ClaimsNextInsurance.SendAsking<string>(funcAsk => {
				funcAsk(apiQuestion);
				return null;
			},x => answer));
			Assert.AreEqual(0,listDone.Count,"Nothing was written, so nothing follows.");
		}
		#endregion The next insurance

		#region The connection to the OpenPMS API
		///<summary>Its own batch key settles a lost answer: the same batch asked for again gives the first answer, and is not sent twice.</summary>
		[TestMethod]
		public void TheApiAsTheConnection_ALostAnswerIsAskedForAgain() {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			_server.Clearinghouse=fakeClearinghouseApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient clearinghouseApiClient=new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => apiSession);
			B.Clearinghouse clearinghouse=new B.Clearinghouse { ClearinghouseNum=3,HqClearinghouseNum=3,CommBridge=B.EclaimsCommBridge.OpenPmsApi };
			TimeForWaits timeForWaits=new TimeForWaits();
			List<TimeSpan> listWaits=timeForWaits.ListWaits;
			List<string> listWindows=new List<string>();
			bool isStopped=false;
			bool RunWaiting(string text,bool isCancelAllowed,string? messageCancel,Action action) {
				listWindows.Add(text+(isCancelAllowed ? " (Cancel: "+messageCancel+")" : ""));
				if(isStopped && isCancelAllowed) {
					return false;
				}
				action();
				return true;
			}
			ClaimLaunchResult Launch(int batchNum,bool isWaitShown=true) => OpenPmsApiClearinghouse.Launch(clearinghouse,new List<B.ClaimSendQueueItem>(),batchNum,
				FakeClearinghouseApi.MakeInterchange("HC","837",batchNum),new ClaimLaunchReport { FuncRunWaiting=RunWaiting },isWaitShown,clearinghouseApiClient,timeForWaits.Wait,timeForWaits);
			fakeClearinghouseApi.CountBatchAnswersLost=1;
			ClaimLaunchResult claimLaunchResult=Launch(21);
			Assert.AreEqual((ClaimSendOutcome.Sent,ClaimHandedOver.Answered,fakeClearinghouseApi.Ack),(claimLaunchResult.Outcome,claimLaunchResult.HandedOver,claimLaunchResult.Acknowledgment));
			Assert.AreEqual((1,1),(fakeClearinghouseApi.ListBatches.Count,listWaits.Count));
			CollectionAssert.AreEqual(new[] { OpenPmsApiClearinghouse.TextWaitSending,OpenPmsApiClearinghouse.TextWaitAskingAgain+" (Cancel: "+OpenPmsApiClearinghouse.QuestionStopAsking+")" },
				listWindows,"Only the asking again can be stopped.");
			//It never comes: nobody knows.
			listWaits.Clear();
			fakeClearinghouseApi.CountBatchAnswersLost=100;
			claimLaunchResult=Launch(22);
			Assert.AreEqual((ClaimSendOutcome.NotKnown,OpenPmsApiClearinghouse.MessageNoAnswer),(claimLaunchResult.Outcome,claimLaunchResult.Reason));
			Assert.AreEqual(2,fakeClearinghouseApi.ListBatches.Count,"Many tries, one batch.");
			Assert.AreEqual(130,listWaits.Sum(x => x.TotalSeconds));
			//Staff stop waiting: the same.
			isStopped=true;
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Launch(23).Outcome);
			isStopped=false;
			//When the program owns the claims, the same rule; the window comes only with the asking again.
			listWindows.Clear();
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Launch(24,isWaitShown:false).Outcome);
			Assert.AreEqual(1,listWindows.Count);
			//A refusal is a refusal, also after a lost answer: the key began nothing.
			fakeClearinghouseApi.CountBatchAnswersLost=0;
			fakeClearinghouseApi.IsBatchNumberInUse=true;
			claimLaunchResult=Launch(25);
			Assert.AreEqual((ClaimSendOutcome.NotSent,OpenPmsApiClearinghouse.MessageNumberInUse),(claimLaunchResult.Outcome,claimLaunchResult.Reason));
		}

		///<summary>The connection breaks once the batch arrived. The transport tries once more by itself, and that answer is about the first try: "in progress", or busy. It was told as "not sent", and
		///the claims were sent again under the next number. At every practice whose program sends through the OpenPMS API's connection, with or without the second row.</summary>
		[TestMethod]
		[DataRow(true,"in progress",ClaimSendOutcome.Sent)]
		[DataRow(true,"busy",ClaimSendOutcome.Sent)]
		[DataRow(false,"in progress",ClaimSendOutcome.Sent)]//never taken: the same request takes it now, once
		[DataRow(true,"in progress for ever",ClaimSendOutcome.NotKnown)]
		[DataRow(true,"number in use",ClaimSendOutcome.NotSent)]
		[DataRow(true,"broken for ever",ClaimSendOutcome.NotKnown)]
		public void TheApiAsTheConnection_AConnectionThatBreaks_IsNeverNotSent(bool isTaken,string then,ClaimSendOutcome claimSendOutcome) {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi { CountBatchBroken=then=="broken for ever" ? 1000 : 1,IsBrokenBatchTaken=isTaken,
				CountBatchInProgress=then=="in progress" ? 4 : then=="in progress for ever" ? 1000 : 0,CountBatchBusy=then=="busy" ? 3 : 0,IsBatchNumberInUse=then=="number in use" };
			_server.Clearinghouse=fakeClearinghouseApi;
			OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient clearinghouseApiClient=new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session);
			foreach(bool isWaitShown in new[] { false,true }) {//the released way, and the program asking the API
				fakeClearinghouseApi.ListBatches.Clear();
				if(isWaitShown) {
					fakeClearinghouseApi.CountBatchBroken=then=="broken for ever" ? 1000 : 1;
					fakeClearinghouseApi.CountBatchInProgress=then=="in progress" ? 4 : fakeClearinghouseApi.CountBatchInProgress;
					fakeClearinghouseApi.CountBatchBusy=then=="busy" ? 3 : 0;
				}
				TimeForWaits timeForWaits=new TimeForWaits();
				ClaimLaunchResult claimLaunchResult=OpenPmsApiClearinghouse.Launch(new B.Clearinghouse { HqClearinghouseNum=3,CommBridge=B.EclaimsCommBridge.OpenPmsApi },
					new List<B.ClaimSendQueueItem>(),isWaitShown ? 32 : 31,FakeClearinghouseApi.MakeInterchange("HC","837",isWaitShown ? 32 : 31),new ClaimLaunchReport(),isWaitShown,clearinghouseApiClient,
					timeForWaits.Wait,timeForWaits);
				Assert.AreEqual(claimSendOutcome,claimLaunchResult.Outcome,then);
				if(claimSendOutcome==ClaimSendOutcome.Sent) {
					Assert.AreEqual((1,fakeClearinghouseApi.Ack),(fakeClearinghouseApi.ListBatches.Count,claimLaunchResult.Acknowledgment),"Once, whatever happened.");
				}
			}
		}

		///<summary>The API has the batch and cannot give its acknowledgement back: the claims went. That it cannot read whether it has the batch says nothing.</summary>
		[TestMethod]
		[DataRow("acknowledgement_unavailable",3,ClaimSendOutcome.Sent,true)]
		[DataRow("acknowledgement_unavailable",1000,ClaimSendOutcome.Sent,false)]
		[DataRow("batch_unreadable",3,ClaimSendOutcome.Sent,true)]
		[DataRow("batch_unreadable",1000,ClaimSendOutcome.NotKnown,false)]
		public void ABatchTaken_WhoseAcknowledgementCannotBeRead_Went(string code,int count,ClaimSendOutcome claimSendOutcome,bool hasAcknowledgment) {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi { CountBatchUnavailable=count,BatchUnavailableCode=code };
			_server.Clearinghouse=fakeClearinghouseApi;
			TimeForWaits timeForWaits=new TimeForWaits();
			ClaimLaunchResult claimLaunchResult=OpenPmsApiClearinghouse.Launch(new B.Clearinghouse { HqClearinghouseNum=3,CommBridge=B.EclaimsCommBridge.OpenPmsApi },new List<B.ClaimSendQueueItem>(),51,
				FakeClearinghouseApi.MakeInterchange("HC","837",51),new ClaimLaunchReport(),isWaitShown:false,
				new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session),timeForWaits.Wait,timeForWaits);
			Assert.AreEqual((claimSendOutcome,hasAcknowledgment ? fakeClearinghouseApi.Ack : ""),(claimLaunchResult.Outcome,claimLaunchResult.Acknowledgment));
		}

		///<summary>Somebody said meanwhile what became of the batch's send: nothing of it was taken in, nor will be. It is not asked for again.</summary>
		[TestMethod]
		public void ABatchWhoseSendWasSettled_IsNotAskedForAgain() {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi { LegacySendNumSettled=1001 };
			_server.Clearinghouse=fakeClearinghouseApi;
			TimeForWaits timeForWaits=new TimeForWaits();
			ClaimLaunchResult claimLaunchResult=OpenPmsApiClearinghouse.Launch(new B.Clearinghouse { HqClearinghouseNum=3,CommBridge=B.EclaimsCommBridge.OpenPmsApi },new List<B.ClaimSendQueueItem>(),52,
				FakeClearinghouseApi.MakeInterchange("HC","837",52),new ClaimLaunchReport(),isWaitShown:false,
				new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session),timeForWaits.Wait,timeForWaits);
			Assert.AreEqual((ClaimSendOutcome.NotSent,1001L,0),(claimLaunchResult.Outcome,claimLaunchResult.LegacySendNumSettled,timeForWaits.ListWaits.Count));
		}

		///<summary>Claims in doubt that went to the OpenPMS API: it says what it has, so staff are asked only about what it cannot say.</summary>
		[TestMethod]
		public void ClaimsInDoubtAtTheApi_AreAskedOfTheApi() {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			_server.Clearinghouse=fakeClearinghouseApi;
			DateTime dateTimeNow=DateTime.Now;
			B.Etrans Doubt(long claimNum,int batchNum,int minutesAgo,long clearinghouseNum=3) => new B.Etrans { EtransNum=claimNum,ClaimNum=claimNum,BatchNumber=batchNum,ClearingHouseNum=clearinghouseNum,
				DateTimeTrans=dateTimeNow.AddMinutes(-minutesAgo),Etype=B.EtransType.ClaimSent,Note=UnconfirmedSends.GetNote("Synthetic.") };
			List<B.Etrans> listHistory=new List<B.Etrans> { Doubt(81,41,30),Doubt(82,41,30),Doubt(83,42,30),Doubt(84,43,1),Doubt(85,44,30),Doubt(86,45,30,clearinghouseNum:4),Doubt(87,0,30),Doubt(88,46,60) };
			listHistory.Add(new B.Etrans { EtransNum=900,ClaimNum=88,BatchNumber=47,ClearingHouseNum=3,DateTimeTrans=dateTimeNow,Etype=B.EtransType.ClaimSent,Note="" });//went since
			List<B.Etrans> listDoubts=UnconfirmedSendsAtApi.GetDoubts(listHistory,x => x==3 ? B.EclaimsCommBridge.OpenPmsApi : B.EclaimsCommBridge.EDS);
			CollectionAssert.AreEquivalent(new long[] { 81,82,83,84,85,87 },listDoubts.Select(x => x.ClaimNum).ToList());
			ClearinghouseBatch Batch(int number,string ackCode,params long[] arrayClaimNums) => new ClearinghouseBatch { BatchNum=number,GroupControlNumber=number.ToString(),InterchangeControlNumber="1",AckCode=ackCode,
				DateTimeReceived=DateTimeOffset.Now.AddMinutes(-29),ImplementationGuide="005010X224A2",State="Received",
				Claims=arrayClaimNums.Select(x => new ClearinghouseBatchClaimsItem { ClaimIdentifier="SYN"+x,ClaimNum=x }).ToList() };
			fakeClearinghouseApi.ListBatchesTaken.AddRange(new[] { Batch(41,"Accepted",81,82),Batch(44,"Rejected",85) });
			UnconfirmedSendsAtApi Read() => UnconfirmedSendsAtApi.Read(new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session),listDoubts,dateTimeNow);
			UnconfirmedSendsAtApi unconfirmedSendsAtApi=Read();
			CollectionAssert.AreEqual(new long[] { 81,82 },unconfirmedSendsAtApi.ListClaimNumsTaken);
			CollectionAssert.AreEquivalent(new long[] { 83,85 },unconfirmedSendsAtApi.ListClaimNumsNotTaken,"It never came, or was rejected.");
			CollectionAssert.AreEquivalent(new long[] { 84,87 },unconfirmedSendsAtApi.ListClaimNumsNotKnown,"Its try may still run; and one without a number.");
			Assert.AreEqual(4,_server.GetRequests().Count(x => x.PathAndQuery.Contains("/clearinghouse/batches?")),"Once for each batch.");
			//While the API keeps the claims, it marks them; one it refuses is told.
			Fake.Answer("getClaim",x => FakeClaimsApi.Json(200,new Claim { ClaimNum=x.Path.Contains("/81") ? 81 : 82,ClaimStatus="W" },"\"7\""));
			Fake.Answer("saveClaimEdit",x => x.Path.Contains("/81/") ? FakeClaimsApi.Json(200,new Claim { ClaimNum=81 }) : FakeClaimsApi.Problem(409,"claim_in_edit","In edit",null));
			CollectionAssert.AreEqual(new long[] { 82 },unconfirmedSendsAtApi.MarkSent(isKeptByApi:true,x => null,x => Assert.Fail()));
			AssertJson("{\"Claim\":{\"ClaimStatus\":\"S\",\"DateSent\":\""+dateTimeNow.AddMinutes(-30).ToString("yyyy-MM-dd")+"\",\"DateSentOrig\":\""+dateTimeNow.AddMinutes(-30).ToString("yyyy-MM-dd")+"\"}}",Fake.Calls.First(x => x.OperationId=="saveClaimEdit"));
			_session=null!;
			unconfirmedSendsAtApi=UnconfirmedSendsAtApi.Read(new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => throw new ApiUnavailableException("x","Synthetic.")),listDoubts,dateTimeNow);
			CollectionAssert.AreEquivalent(new long[] { 81,82,83,84,85,87 },unconfirmedSendsAtApi.ListClaimNumsNotKnown);
			Assert.AreEqual(0,unconfirmedSendsAtApi.ListClaimNumsTaken.Count+unconfirmedSendsAtApi.ListClaimNumsNotTaken.Count);
		}

		///<summary>A claim in doubt that the API has is marked as sent also when the API asks about the next insurance's claims first: nobody is asked, and those stay as they are, or wait to be
		///sent where the practice forces that.</summary>
		[TestMethod]
		[DataRow(true,"DoNothing")]
		[DataRow(false,"WaitingToSend")]
		public void ClaimsInDoubtAtTheApi_AreMarkedAsSent_WhenTheNextInsurancesClaimsAreAskedAbout(bool isDoNothingOffered,string answer) {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			_server.Clearinghouse=fakeClearinghouseApi;
			fakeClearinghouseApi.ListBatchesTaken.Add(new ClearinghouseBatch { BatchNum=41,GroupControlNumber="41",InterchangeControlNumber="1",AckCode="Accepted",
				DateTimeReceived=new DateTimeOffset(new DateTime(2026,12,16,9,1,0)),ImplementationGuide="005010X224A2",State="Received",
				Claims=new List<ClearinghouseBatchClaimsItem> { new ClearinghouseBatchClaimsItem { ClaimIdentifier="SYN81",ClaimNum=81 } } });
			UnconfirmedSendsAtApi unconfirmedSendsAtApi=UnconfirmedSendsAtApi.Read(new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session),
				new List<B.Etrans> { new B.Etrans { EtransNum=81,ClaimNum=81,BatchNumber=41,ClearingHouseNum=3,DateTimeTrans=new DateTime(2026,12,16,9,0,0) } },new DateTime(2026,12,16,9,30,0));
			CollectionAssert.AreEqual(new long[] { 81 },unconfirmedSendsAtApi.ListClaimNumsTaken);
			B.ClaimsNextInsurance.ActionPrintProgram=x => Assert.Fail("Nothing printed.");
			B.ClaimsNextInsurance.ActionSendProgram=x => Assert.Fail("Nothing sent.");
			Fake.AnswerProblem("saveClaimEdit",409,ApiClaims.CodeQuestion,"A question.",new ProblemQuestion { Code=B.ClaimsNextInsurance.CodeNextInsuranceClaims,Text="Unsent claims.",
				Choices=new[] { "WaitingToSend","Send","Print" }.Concat(isDoNothingOffered ? new[] { "DoNothing" } : new string[0]).Select(x => new ProblemQuestionChoicesItem { Label=x,Value=x }).ToList(),
				ClaimNums=new List<long> { 91 } });
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81,ClaimStatus="W" },"\"7\"");
			Assert.AreEqual(0,unconfirmedSendsAtApi.MarkSent(isKeptByApi:true,x => null,x => Assert.Fail()).Count);
			AssertJson("{\"Claim\":{\"ClaimStatus\":\"S\",\"DateSent\":\"2026-12-16\",\"DateSentOrig\":\"2026-12-16\"},\"Answers\":{\"next_insurance_claims\":\""+answer+"\"}}",Fake.Calls.Last(x => x.OperationId=="saveClaimEdit"));
		}

		///<summary>The day of the first send is written with the first send only; a claim that somebody marked as sent or received meanwhile stays as it is, as without the API.</summary>
		[DataTestMethod]
		[DataRow("P","2026-11-02","{\"Claim\":{\"ClaimStatus\":\"S\",\"DateSent\":\"2026-12-16\"}}")]
		[DataRow("W","","{\"Claim\":{\"ClaimStatus\":\"S\",\"DateSent\":\"2026-12-16\",\"DateSentOrig\":\"2026-12-16\"}}")]
		[DataRow("R","","")]
		[DataRow("S","2026-12-16","")]
		public void AClaimInDoubtAtTheApi_KeepsItsFirstDay_AndWhatOthersDid(string claimStatus,string dateSentOrig,string bodyExpected) {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			_server.Clearinghouse=fakeClearinghouseApi;
			fakeClearinghouseApi.ListBatchesTaken.Add(new ClearinghouseBatch { BatchNum=41,GroupControlNumber="41",InterchangeControlNumber="1",AckCode="Accepted",
				DateTimeReceived=new DateTimeOffset(new DateTime(2026,12,16,9,1,0)),ImplementationGuide="005010X224A2",State="Received",
				Claims=new List<ClearinghouseBatchClaimsItem> { new ClearinghouseBatchClaimsItem { ClaimIdentifier="SYN81",ClaimNum=81 } } });
			UnconfirmedSendsAtApi unconfirmedSendsAtApi=UnconfirmedSendsAtApi.Read(new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session),
				new List<B.Etrans> { new B.Etrans { EtransNum=81,ClaimNum=81,BatchNumber=41,ClearingHouseNum=3,DateTimeTrans=new DateTime(2026,12,16,9,0,0) } },new DateTime(2026,12,16,9,30,0));
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81,ClaimStatus=claimStatus,DateSentOrig=dateSentOrig=="" ? (DateOnly?)null : DateOnly.Parse(dateSentOrig,System.Globalization.CultureInfo.InvariantCulture) },"\"7\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=81 });
			Assert.AreEqual(0,unconfirmedSendsAtApi.MarkSent(isKeptByApi:true,x => null,x => Assert.Fail()).Count);
			Assert.AreEqual(bodyExpected=="" ? 0 : 1,Fake.Calls.Count(x => x.OperationId=="saveClaimEdit"));
			if(bodyExpected!="") {
				AssertJson(bodyExpected,Fake.Calls.Last(x => x.OperationId=="saveClaimEdit"));
			}
		}

		///<summary>Not even the session's renewal between two tries loses it.</summary>
		[TestMethod]
		public void ATryWhoseAnswerWasLost_IsKnownFromTheLaterTrysAnswer() {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi { CountBatchBroken=1,CountBatchInProgress=1 };
			_server.Clearinghouse=fakeClearinghouseApi;
			OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient clearinghouseApiClient=new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session);
			string x837=FakeClearinghouseApi.MakeInterchange("HC","837",41);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => clearinghouseApiClient.SubmitBatch(x837,"k-41"));
			Assert.AreEqual((409,"idempotency_in_progress",true),(apiException.Status,apiException.Code,apiException.IsEarlierTryLost));
			fakeClearinghouseApi.CountBatchInProgress=1;
			Assert.IsFalse(Assert.ThrowsExactly<ApiException>(() => clearinghouseApiClient.SubmitBatch(x837,"k-41")).IsEarlierTryLost,"No try before this one was lost.");
			//A begin: refused by the session after a first try that may have arrived.
			ApiException apiExceptionBegin=new ApiException("beginLegacyClaimSend",401,"signed_out","r","Synthetic.") { };
			Assert.IsFalse(LegacyFinish.MayHaveBegun(apiExceptionBegin));
			SetEarlierTryLost(apiExceptionBegin);
			Assert.IsTrue(LegacyFinish.MayHaveBegun(apiExceptionBegin));
			ApiException apiExceptionRefused=new ApiException("beginLegacyClaimSend",409,"already_sent","r","Synthetic.");
			SetEarlierTryLost(apiExceptionRefused);
			Assert.IsFalse(LegacyFinish.MayHaveBegun(apiExceptionRefused),"The API looks for the key first: it began nothing.");
		}

		///<summary>After a stop, the batch is looked for by its own number: neither an earlier nor a later send of the claim answers for it.</summary>
		[TestMethod]
		public void WhetherABatchWasTaken_IsReadByItsOwnNumber() {
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			_server.Clearinghouse=fakeClearinghouseApi;
			OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient clearinghouseApiClient=new OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient(() => _session);
			string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"legacysend_"+Guid.NewGuid().ToString("N"));
			try {
				LegacySendJournal legacySendJournal=new LegacySendJournal(folder,"api.example.com:8443",TimeProvider.System,x => { });
				using LegacySendNote legacySendNote=legacySendJournal.Open();
				legacySendJournal.AddAsking(legacySendNote,7,"WORKSTATION-1",new BeginLegacyClaimSendRequest { ClaimNums=new List<long> { 81,82 },ClearinghouseNum=3 },"k-1");
				legacySendNote.Add(LegacySendStep.Begun,x => {
					x.LegacySendNum=1001;
					x.BatchNumber=41;
				});
				(bool? isTaken,string? acknowledgment,string ackCode) Read() {
					LegacyTakenBatch legacyTakenBatch=LegacySendRecovery.ReadTaken(clearinghouseApiClient,legacySendNote.Entry);
					return (legacyTakenBatch.IsTaken,legacyTakenBatch.Acknowledgment,legacyTakenBatch.AckCode);
				}
				ClearinghouseBatch Batch(int number,int minutes,long claimNum) => new ClearinghouseBatch { BatchNum=900+number,GroupControlNumber=number.ToString(),InterchangeControlNumber="1",AckCode="Rejected",
					AckReportNum=5,DateTimeReceived=DateTimeOffset.UtcNow.AddMinutes(minutes),ImplementationGuide="005010X224A2",State="Received",
					Claims=new List<ClearinghouseBatchClaimsItem> { new ClearinghouseBatchClaimsItem { ClaimIdentifier="SYN81",ClaimNum=claimNum } } };
				fakeClearinghouseApi.ListBatchesTaken.AddRange(new[] { Batch(42,5,81),Batch(40,0,81),Batch(41,0,99),Batch(41,-60*24*20,81) });
				Assert.AreEqual((false,null,""),Read(),"The claim's next send, the one before, another practice's row with that number, and the number's last turn.");
				fakeClearinghouseApi.ListBatchesTaken.Add(Batch(41,0,81));
				fakeClearinghouseApi.DictReportX12[5]=FakeClearinghouseApi.MakeInterchange("FA","999",5);
				fakeClearinghouseApi.ListReports.Add(new ClearinghouseReport { ReportNum=5,Type="Ack999",State="Waiting",DateTimeAvailable=DateTimeOffset.UtcNow,Bytes=1 });
				Assert.AreEqual((true,fakeClearinghouseApi.DictReportX12[5],"Rejected"),Read());
				fakeClearinghouseApi.ListReports.Clear();
				Assert.AreEqual((true,null,"Rejected"),Read(),"Its acknowledgment cannot be read now, but the batch says what it says.");
			}
			finally {
				System.IO.Directory.Delete(folder,true);
			}
		}

		///<summary>A key that began another request: the refusal says which send it began.</summary>
		[TestMethod]
		public void AMismatchOfTheKey_NamesTheSendItBegan() {
			Fake.Answer("beginLegacyClaimSend",x => new FakeAnswer { Status=422,ContentType="application/problem+json",
				Body="{\"type\":\"about:blank\",\"title\":\"The key is another request's\",\"status\":422,\"code\":\"idempotency_mismatch\",\"LegacySendNum\":1001}" });
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ApiClaims.BeginLegacyClaimSend(new BeginLegacyClaimSendRequest { Context="SendClaims" },"k"));
			Assert.AreEqual((LegacyFinish.CodeIdempotencyMismatch,1001L),(apiException.Code,apiException.LegacySendNum));
		}

		///<summary>Whether the API has the operations is read from it now, not from the sign-in: it may have been put back to an older version.</summary>
		[TestMethod]
		public void WhetherTheSendsAreServed_IsReadNow() {
			LegacySendApi legacySendApi=new LegacySendApi(isBackground:false);
			SystemPart systemPart=FakeClaimsApi.MakePart();
			_server.ListPartsExtra.Add(systemPart);
			Assert.IsFalse(legacySendApi.IsServed(),"The area, without the program's sends.");
			systemPart.Resources[0].Features!.Add(ApiClaims.FeatureLegacySending);
			Assert.IsTrue(legacySendApi.IsServed(),"In the same session.");
		}

		private static void SetEarlierTryLost(ApiException apiException) {
			typeof(ApiException).GetProperty("IsEarlierTryLost")!.SetValue(apiException,true);
		}
		#endregion The connection to the OpenPMS API
	}
}
