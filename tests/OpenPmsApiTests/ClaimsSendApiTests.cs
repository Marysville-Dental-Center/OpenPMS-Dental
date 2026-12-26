// CLAIMS-MOVE-5 (docs/specs/claims-move-program.md, sections 4.4 and 6): sending claims with the claims area served by the OpenPMS API, at the
// program's own write points: Eclaims.SendBatch calls sendClaims and marks the queue items sent as the program does (a refusal in the API's words
// with each claim's reason, nothing marked); a printed claim's Etranss.SetClaimSentOrPrinted calls markClaimsPrinted and returns the transaction
// read back; Etranss.Undo calls undoClaimSends; Claims.ReceiveAsNoPaymentIfNeeded writes nothing; Send Claims' validation takes validateClaims'
// findings; Resend, Delete and Retry send their operations with the claim's ETag where they need it. On the fake API; no database.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsSendApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsSendRouted.FuncReadNewestEtransOverride=null;
			B.ClaimsSendRouted.FuncReadClaimWithProcsOverride=null;
			B.ClaimsNextInsurance.FuncAskProgram=null;
			B.ClaimsNextInsurance.ActionPrintProgram=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static long[] Nums(JsonNode? jsonNode) {
			return jsonNode!.AsArray().Select(x => (long)x!).ToArray();
		}

		private static List<B.ClaimSendQueueItem> Queue(params long[] arrayClaimNums) {
			return arrayClaimNums.Select(x => new B.ClaimSendQueueItem { ClaimNum=x,ClaimStatus="W" }).ToList();
		}

		[TestMethod]
		public void SendBatch_Served_SendClaimsForTheBatch_ItemsMarkedSentAsTheProgramDoes() {
			Fake.AnswerJson("sendClaims",new ClaimSendResult { BatchNumber=12,Claims=new List<Claim> { new Claim { ClaimNum=81 },new Claim { ClaimNum=82 } } });
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81,82);
			List<string> listShown=new List<string>();
			Assert.IsTrue(B.Eclaims.Eclaims.SendBatch(new B.Clearinghouse(),listClaimSendQueueItems,B.EnumClaimMedType.Dental,null,null,listShown.Add,false));
			CollectionAssert.AreEqual(new long[] { 81,82 },Nums(Fake.Calls.Single().BodyJson!["ClaimNums"]));
			Assert.IsTrue(listClaimSendQueueItems.All(x => x.ClaimStatus=="S"));
			Assert.AreEqual(0,listShown.Count);
		}

		[TestMethod]
		public void SendBatch_ClaimsInvalid_TheApisWordsWithEachClaimsReason_NothingMarked() {
			Fake.Answer("sendClaims",call => FakeClaimsApi.Problem(422,ApiClaims.CodeClaimsInvalid,"Some claims cannot be sent.",null,"Each claim's missing data is named.",
				new List<FieldError> { new FieldError { Code="missing",Field="ClaimNums[1]",Message="Claim 82: subscriber ID missing." } }));
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81,82);
			List<string> listShown=new List<string>();
			Assert.IsFalse(B.Eclaims.Eclaims.SendBatch(new B.Clearinghouse(),listClaimSendQueueItems,B.EnumClaimMedType.Dental,null,null,listShown.Add,false));
			Assert.AreEqual("Some claims cannot be sent.\r\nClaim 82: subscriber ID missing.",listShown.Single(),"Each claim's reason, not the detail beside it.");
			Assert.IsTrue(listClaimSendQueueItems.All(x => x.ClaimStatus=="W"));
		}

		[TestMethod]
		public void SetClaimSentOrPrinted_Printed_MarkClaimsPrinted_TheTransactionReadBack() {
			Fake.AnswerJson("markClaimsPrinted",new { });
			B.ClaimsSendRouted.FuncReadNewestEtransOverride=claimNum => new B.Etrans { EtransNum=41,ClaimNum=claimNum,Etype=B.EtransType.ClaimPrinted };
			B.Etrans etrans=B.Etranss.SetClaimSentOrPrinted(81,"W",7,0,B.EtransType.ClaimPrinted,0,9);
			CollectionAssert.AreEqual(new long[] { 81 },Nums(Fake.Calls.Single().BodyJson!["ClaimNums"]));
			Assert.AreEqual(41L,etrans.EtransNum);
		}

		[TestMethod]
		public void Undo_Served_UndoClaimSendsForTheTransaction() {
			Fake.AnswerJson("undoClaimSends",new UndoClaimSendsResponse { ClaimNums=new List<long> { 81 } });
			B.Etranss.Undo(41);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("undoClaimSends",call.OperationId);
			CollectionAssert.AreEqual(new long[] { 41 },Nums(call.BodyJson!["EtransNums"]));
		}

		[TestMethod]
		public void ReceiveAsNoPaymentIfNeeded_Served_WritesNothing_TrueWhenTheApisSendReceivedIt() {
			DateTime dateToday=DateTime.Today;
			B.Claim claim=new B.Claim { ClaimNum=81,ClaimStatus="R",DateReceived=dateToday,ClaimType="P" };
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> {
				new B.ClaimProc { ClaimNum=81,Status=B.ClaimProcStatus.Received,DateCP=dateToday },
				new B.ClaimProc { ClaimNum=81,Status=B.ClaimProcStatus.CapClaim } };
			B.ClaimsSendRouted.FuncReadClaimWithProcsOverride=claimNum => (claim,listClaimProcs);
			Assert.IsTrue(B.Claims.ReceiveAsNoPaymentIfNeeded(81),"Received today with nothing paid, as the API's receive leaves it.");
			Assert.AreEqual(0,Fake.Calls.Count,"The program writes nothing.");
			listClaimProcs[0].InsPayAmt=12;
			Assert.IsFalse(B.Claims.ReceiveAsNoPaymentIfNeeded(81),"A payment: not a receive as no payment.");
			listClaimProcs[0].InsPayAmt=0;
			claim.ClaimStatus="S";
			Assert.IsFalse(B.Claims.ReceiveAsNoPaymentIfNeeded(81),"Still sent: the API did not receive it.");
			claim.ClaimStatus="R";
			claim.ClaimType="PreAuth";
			Assert.IsFalse(B.Claims.ReceiveAsNoPaymentIfNeeded(81));
			claim.ClaimType="P";
			claim.DateReceived=dateToday.AddDays(-3);
			Assert.IsFalse(B.Claims.ReceiveAsNoPaymentIfNeeded(81),"Received before today: not by this send.");
		}

		private static ProblemQuestion NextInsuranceQuestion(bool isDoNothingOffered,params long[] arrayClaimNums) {
			List<ProblemQuestionChoicesItem> listChoices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Change the claim status to 'Waiting to send'",Value="WaitingToSend" },
				new ProblemQuestionChoicesItem { Label="Send",Value="Send" },
				new ProblemQuestionChoicesItem { Label="Print",Value="Print" } };
			if(isDoNothingOffered) {
				listChoices.Add(new ProblemQuestionChoicesItem { Label="Do nothing",Value="DoNothing" });
			}
			return new ProblemQuestion { Code="next_insurance_claims",Text="There is at least one unsent claim for the next insurance on the received procedures.",
				Choices=listChoices,ClaimNums=arrayClaimNums.ToList() };
		}

		[TestMethod]
		public void SendBatch_NextInsuranceQuestion_AskedThenSentAgainWithTheAnswer() {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(true,91));
			Fake.AnswerJson("sendClaims",new ClaimSendResult { Claims=new List<Claim> { new Claim { ClaimNum=81 } } });
			List<ApiQuestion> listAsked=new List<ApiQuestion>();
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81);
			Assert.IsTrue(B.ClaimsSendRouted.SendBatch(listClaimSendQueueItems,x => Assert.Fail(x),x => { listAsked.Add(x); return "WaitingToSend"; }));
			Assert.AreEqual("next_insurance_claims",listAsked.Single().Code);
			CollectionAssert.AreEqual(new long[] { 91 },listAsked.Single().ClaimNums.ToList(),"The question names its claims.");
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual(2,listCalls.Count);
			Assert.IsNull(listCalls[0].BodyJson!["Answers"]);
			Assert.AreEqual("WaitingToSend",(string)listCalls[1].BodyJson!["Answers"]!["next_insurance_claims"]!);
			Assert.AreEqual("S",listClaimSendQueueItems[0].ClaimStatus);
		}

		[TestMethod]
		public void SendBatch_NoOneToAsk_NothingSent() {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(true,91));
			B.ClaimsNextInsurance.FuncAskProgram=null;
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81);
			Assert.IsFalse(B.ClaimsSendRouted.SendBatch(listClaimSendQueueItems,x => { }));
			Assert.AreEqual(1,Fake.Calls.Count);
			Assert.AreEqual("W",listClaimSendQueueItems[0].ClaimStatus);
		}

		[TestMethod]
		public void MarkPrinted_PrintAnswer_TheNamedClaimsPrintedAfter_TheirMarkDoesNotAskAgain() {
			Fake.AnswerProblem("markClaimsPrinted",409,ApiClaims.CodeQuestion,"A question.",NextInsuranceQuestion(false,91,92));
			Fake.AnswerJson("markClaimsPrinted",new { });
			B.ClaimsSendRouted.FuncReadNewestEtransOverride=claimNum => new B.Etrans { EtransNum=41,ClaimNum=claimNum };
			List<long> listPrinted=new List<long>();
			B.ClaimsNextInsurance.ActionPrintProgram=x => {
				listPrinted.AddRange(x);
				for(int i=0;i<x.Count;i++) {
					B.ClaimsSendRouted.MarkPrinted(x[i],askNextInsurance:false,funcAsk:q => { Assert.Fail("Not asked again."); return null; });
				}
			};
			B.Etrans? etrans=B.ClaimsSendRouted.MarkPrinted(81,funcAsk:x => "Print");
			Assert.AreEqual(41L,etrans!.EtransNum);
			CollectionAssert.AreEqual(new long[] { 91,92 },listPrinted);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			CollectionAssert.AreEqual(new long[] { 81 },Nums(listCalls[1].BodyJson!["ClaimNums"]));
			Assert.IsNull(listCalls[1].BodyJson!["AskNextInsurance"],"The first print asks (the API's default).");
			Assert.AreEqual("Print",(string)listCalls[1].BodyJson!["Answers"]!["next_insurance_claims"]!);
			CollectionAssert.AreEqual(new long[] { 91 },Nums(listCalls[2].BodyJson!["ClaimNums"]));
			Assert.AreEqual(false,(bool)listCalls[2].BodyJson!["AskNextInsurance"]!);
			Assert.AreEqual(4,listCalls.Count);
		}

		[TestMethod]
		public void NextInsuranceCancel_DoNothingWhenOffered_ElseWaitingToSend() {
			ApiQuestion apiQuestionOffered=new ApiQuestion("next_insurance_claims","t",new List<(string,string)> { ("a","WaitingToSend"),("d","DoNothing") });
			ApiQuestion apiQuestionForced=new ApiQuestion("primary_claims","t",new List<(string,string)> { ("a","WaitingToSend"),("s","Send") });
			Assert.AreEqual("DoNothing",B.ClaimsNextInsurance.GetCancelAnswer(apiQuestionOffered));
			Assert.AreEqual("WaitingToSend",B.ClaimsNextInsurance.GetCancelAnswer(apiQuestionForced));
			Assert.IsTrue(B.ClaimsNextInsurance.IsNextInsuranceQuestion(apiQuestionForced));
			Assert.IsFalse(B.ClaimsNextInsurance.IsNextInsuranceQuestion(new ApiQuestion("zero_fee_procedure","t",new List<(string,string)> { ("OK","c") })));
		}

		[TestMethod]
		public void ApplyValidations_TheApisFindingsOnTheQueueItems() {
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81,82,83,84);
			B.ClaimsSendRouted.ApplyValidations(listClaimSendQueueItems,new List<ClaimValidation> {
				new ClaimValidation { ClaimNum=81,CanSend=true,Warnings=new List<string> { "Referral missing" } },
				new ClaimValidation { ClaimNum=82,CanSend=false,MissingData=new List<string> { "Subscriber ID","Group number" } },
				new ClaimValidation { ClaimNum=83,CanSend=false,AttachmentsIncompleteProcNums=new List<long> { 31,32 } } });
			Assert.IsTrue(listClaimSendQueueItems[0].IsValid);
			Assert.AreEqual("",listClaimSendQueueItems[0].MissingData);
			Assert.AreEqual("Referral missing",listClaimSendQueueItems[0].Warnings);
			Assert.IsFalse(listClaimSendQueueItems[1].IsValid);
			Assert.AreEqual("Subscriber ID, Group number",listClaimSendQueueItems[1].MissingData);
			Assert.IsFalse(listClaimSendQueueItems[2].IsValid);
			StringAssert.Contains(listClaimSendQueueItems[2].MissingData,"Attachments not completed by the provider");
			Assert.IsFalse(listClaimSendQueueItems[3].IsValid,"A claim the API did not name stays as it was.");
		}

		[TestMethod]
		public void Resend_GetClaimThenResendWithItsETag_ReplacementSaysSo() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"3\"");
			Fake.AnswerJson("resendClaim",new Claim { ClaimNum=81 });
			ApiClaims.ResendClaim(81,true);
			ApiClaims.ResendClaim(81,false);
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="resendClaim").ToList();
			Assert.AreEqual("\"3\"",listCalls[0].IfMatch);
			Assert.IsTrue((bool)listCalls[0].BodyJson!["AsReplacement"]!);
			Assert.IsNull(listCalls[1].BodyJson!["AsReplacement"],"The original again: left out.");
		}

		[TestMethod]
		public void DeleteClaim_GetClaimThenDeleteWithItsETag() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			Fake.AnswerJson("deleteClaimWithProcedures",new { });
			ApiClaims.DeleteClaimWithProcedures(81);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/claims/81/Delete",call.Path);
			Assert.AreEqual("\"5\"",call.IfMatch);
		}

		[TestMethod]
		public void Retry_Served_RetryClaimOnTheChannel_NotTheDeliveryRetry() {
			Fake.AnswerJson("retryClaim",new Claim { ClaimNum=81 });
			B.Eclaims.ClaimRetry claimRetry=new B.Eclaims.ClaimRetry { DeliveryNum=5,ChannelSent="Fax",ChannelFailed="Electronic" };
			Assert.IsTrue(B.Eclaims.OpenPmsApiClaimsToSend.RetryAndMarkSent(null!,claimRetry,81,9,out string message));
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/claims/81/Retry",call.Path);
			Assert.AreEqual("Fax",(string)call.BodyJson!["Channel"]!);
			Assert.AreEqual("",message);
		}

		[TestMethod]
		public void Retry_NotFailed_TheApisWords() {
			Fake.AnswerProblem("retryClaim",409,"not_failed","Nothing of this claim's delivery failed.");
			Assert.IsFalse(B.ClaimsSendRouted.Retry(81,null,out string message));
			Assert.AreEqual("Nothing of this claim's delivery failed.",message);
			Assert.IsNull(Fake.Calls.Single().BodyJson!["Channel"]);
		}
	}
}
