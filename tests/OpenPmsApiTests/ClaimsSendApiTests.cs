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
			Fake.Answer("sendClaims",call => FakeClaimsApi.Problem(422,ApiClaims.CodeClaimsInvalid,"Some claims cannot be sent.",null,null,
				new List<FieldError> { new FieldError { Code="missing",Field="ClaimNums[1]",Message="Claim 82: subscriber ID missing." } }));
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=Queue(81,82);
			List<string> listShown=new List<string>();
			Assert.IsFalse(B.Eclaims.Eclaims.SendBatch(new B.Clearinghouse(),listClaimSendQueueItems,B.EnumClaimMedType.Dental,null,null,listShown.Add,false));
			Assert.AreEqual("Some claims cannot be sent.\r\nClaim 82: subscriber ID missing.",listShown.Single());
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
		public void ReceiveAsNoPaymentIfNeeded_Served_WritesNothing() {
			Assert.IsFalse(B.Claims.ReceiveAsNoPaymentIfNeeded(81));
			Assert.AreEqual(0,Fake.Calls.Count);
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
