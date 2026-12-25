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
			B.ClaimsNextInsurance.ActionSendProgram=null;
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			ApiClaims.FuncIsSendingTheApisOverride=null;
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

		///<summary>The API's refusal says which claims, since when, by whom and on which computer: that is what staff read. It never reaches the log.</summary>
		[TestMethod]
		public void ARefusalsDetail_IsForStaff_AndNotForTheLog() {
			foreach((string operationId,Action action) in new (string,Action)[] {
				("beginLegacyClaimSend",() => ApiClaims.BeginLegacyClaimSend(new BeginLegacyClaimSendRequest(),"k")),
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
			List<TimeSpan> listWaits=new List<TimeSpan>();
			ClaimLaunchResult Launch(int batchNum,bool isAskedAgain) => OpenPmsApiClearinghouse.Launch(clearinghouse,new List<B.ClaimSendQueueItem>(),batchNum,
				FakeClearinghouseApi.MakeInterchange("HC","837",batchNum),new ClaimLaunchReport(),isAskedAgain,clearinghouseApiClient,listWaits.Add);
			fakeClearinghouseApi.CountBatchAnswersLost=1;
			ClaimLaunchResult claimLaunchResult=Launch(21,isAskedAgain:true);
			Assert.AreEqual((ClaimSendOutcome.Sent,ClaimHandedOver.Answered,fakeClearinghouseApi.Ack),(claimLaunchResult.Outcome,claimLaunchResult.HandedOver,claimLaunchResult.Acknowledgment));
			Assert.AreEqual((1,1),(fakeClearinghouseApi.ListBatches.Count,listWaits.Count));
			//It never comes: nobody knows.
			fakeClearinghouseApi.CountBatchAnswersLost=100;
			claimLaunchResult=Launch(22,isAskedAgain:true);
			Assert.AreEqual(ClaimSendOutcome.NotKnown,claimLaunchResult.Outcome);
			Assert.AreNotEqual("",claimLaunchResult.Reason);
			Assert.AreEqual((2,3),(fakeClearinghouseApi.ListBatches.Count,listWaits.Count),"Three tries, one batch.");
			//As it was, when the program owns the claims: asked for once, and an error.
			claimLaunchResult=Launch(23,isAskedAgain:false);
			Assert.AreEqual((ClaimSendOutcome.NotSent,3),(claimLaunchResult.Outcome,listWaits.Count));
			//A refusal is a refusal, also after a lost answer: the key began nothing.
			fakeClearinghouseApi.CountBatchAnswersLost=0;
			fakeClearinghouseApi.IsBatchNumberInUse=true;
			claimLaunchResult=Launch(24,isAskedAgain:true);
			Assert.AreEqual((ClaimSendOutcome.NotSent,OpenPmsApiClearinghouse.MessageNumberInUse),(claimLaunchResult.Outcome,claimLaunchResult.Reason));
		}
		#endregion The connection to the OpenPMS API
	}
}
