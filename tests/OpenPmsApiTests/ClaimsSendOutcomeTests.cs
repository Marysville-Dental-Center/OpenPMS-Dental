// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md, "Edit Claim, whoever sends"): what the program makes of a send through the OpenPMS API that did not
// answer "sent": a refusal and a cancelled question are not sent; a lost answer is looked into (the claim's transaction, then its delivery) before
// anything is said, and is "not known" when neither tells. Resend the same: it said nothing, so Edit Claim logged and closed as after a send. On the
// fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsSendOutcomeTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private readonly List<string> _listShown=new List<string>();
		private int _countDeliveryReads;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_listShown.Clear();
			_countDeliveryReads=0;
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => new List<long>();
			SetDelivery(() => null);
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsSendRouted.FuncReadSentWithinOverride=null;
			B.ClaimsSendRouted.FuncReadDeliveryOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private void SetDelivery(Func<ClearinghouseDelivery?> funcDelivery) {
			B.ClaimsSendRouted.FuncReadDeliveryOverride=claimNum => {
				_countDeliveryReads++;
				return funcDelivery();
			};
		}

		///<summary>Sends claim 81 as Send does (Eclaims.SendBatch) or as Edit Claim's Resend does. The outcome as Edit Claim takes it.</summary>
		private ClaimSendOutcome Send(bool isResend,out string claimStatus) {
			_listShown.Clear();
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=new List<B.ClaimSendQueueItem> { new B.ClaimSendQueueItem { ClaimNum=81,ClaimStatus="W" } };
			bool isSent=isResend ? B.ClaimsSendRouted.Resend(81,true,_listShown.Add,x => null,claimLaunchReport)
				: B.Eclaims.Eclaims.SendBatch(new B.Clearinghouse(),listClaimSendQueueItems,B.EnumClaimMedType.Dental,null,null,_listShown.Add,false,claimLaunchReport);
			claimStatus=listClaimSendQueueItems[0].ClaimStatus;
			return ClaimSendDecision.GetOutcome(isSent,claimLaunchReport.IsUnconfirmed);
		}

		#region MAY-BE-WITH-PAYER (docs/port-notes/MAY-BE-WITH-PAYER.md; OpenPMS-Dental-API 9fce35d)
		private static ProblemQuestion MakeMayBeWithPayer(params long[] arrayClaimNums) {
			return new ProblemQuestion { Code="may_be_with_payer",Text="These claims may be with the payer.",ClaimNums=arrayClaimNums.ToList(),Choices=new List<ProblemQuestionChoicesItem> {
				new ProblemQuestionChoicesItem { Label="Don't send it now",Value="No" },new ProblemQuestionChoicesItem { Label="Send it anyway",Value="Yes" } } };
		}

		private bool SendThree(ClaimLaunchReport claimLaunchReport,Func<ApiQuestion,string?> funcAsk,out string statuses) {
			List<B.ClaimSendQueueItem> listClaimSendQueueItems=new long[] { 81,82,83 }.Select(x => new B.ClaimSendQueueItem { ClaimNum=x,ClaimStatus="W" }).ToList();
			_listShown.Clear();
			bool isSent=B.ClaimsSendRouted.SendBatch(listClaimSendQueueItems,_listShown.Add,funcAsk,claimLaunchReport);
			statuses=string.Concat(listClaimSendQueueItems.Select(x => x.ClaimStatus));
			return isSent;
		}

		[TestMethod]
		public void OneClaimMayBeWithThePayer_No_NothingOfTheBatchGoes_AndTheOthersAreKnown() {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",MakeMayBeWithPayer(82));
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { ListClaimNumsConfirmed=new List<long> { 81 },TextOthers="The others stay." };
			string text="";
			Assert.IsFalse(SendThree(claimLaunchReport,x => { text=x.Text; return null; },out string statuses));
			Assert.AreEqual("WWW",statuses);
			Assert.AreEqual("These claims may be with the payer.\r\n\r\nThe others stay.",text);
			CollectionAssert.AreEqual(new List<long> { 82 },claimLaunchReport.ListClaimNumsNotConfirmed);
			Assert.AreEqual((1,0,false),(Fake.Calls.Count,_listShown.Count,claimLaunchReport.IsUnconfirmed),"Not asked again, nothing more said.");
		}

		[TestMethod]
		public void StaffWarnedForAllOfThem_AreNotAskedTwice_ButForOneMoreTheyAre() {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",MakeMayBeWithPayer(81,82));
			Fake.AnswerJson("sendClaims",new ClaimSendResult { Claims=new List<Claim> { new Claim { ClaimNum=81 },new Claim { ClaimNum=82 },new Claim { ClaimNum=83 } } });
			Assert.IsTrue(SendThree(new ClaimLaunchReport { ListClaimNumsConfirmed=new List<long> { 81,82 } },x => throw new AssertFailedException("Asked twice."),out string statuses));
			Assert.AreEqual("SSS",statuses);
			Assert.AreEqual("Yes",(string)Fake.Calls[1].BodyJson!["Answers"]!["may_be_with_payer"]!);
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void TheQuestionNamesAnotherClaim_OrNone_IsAsked(bool isNamed) {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",isNamed ? MakeMayBeWithPayer(81,82,83) : MakeMayBeWithPayer());
			int countAsked=0;
			Assert.IsFalse(SendThree(new ClaimLaunchReport { ListClaimNumsConfirmed=new List<long> { 81,82 } },x => { countAsked++; return null; },out string statuses));
			Assert.AreEqual((1,"WWW"),(countAsked,statuses));
		}

		private const string NOTHING_SENT="\r\n\r\nNothing was sent.";

		///<summary>The API's refusals of a claim it is sending itself, or that may be with the payer: its title is shown, with its detail where that says more (which send it is about, what the
		///claim waits for, why it cannot be sent), and no other refusal's detail; no claim of the batch is marked sent, and it is not "nobody knows".</summary>
		[TestMethod]
		[DataRow("may_be_with_payer","The API's title.")]
		[DataRow("claim_seat_held","The API's title.\r\nThe API's detail.")]
		[DataRow("attachments_incomplete","The API's title.\r\nThe API's detail.")]
		[DataRow("claims_invalid","The API's title.\r\nThe API's detail.")]
		[DataRow("already_sent","The API's title.\r\nThe API's detail.")]
		public void RefusedForOneClaim_NoneOfTheBatchIsSent(string code,string shown) {
			Fake.AnswerProblem("sendClaims",409,code,"The API's title.",detail:"The API's detail.");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string statuses));
			Assert.AreEqual(("WWW",shown+(code=="already_sent" ? NOTHING_SENT : ""),false),(statuses,_listShown.Single(),claimLaunchReport.IsUnconfirmed));
			Fake.AnswerProblem("resendClaim",409,code,"The API's title.",detail:"The API's detail.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(isResend:true,out string claimStatus));
			Assert.AreEqual(("W",shown),(claimStatus,_listShown.Single()));
		}

		///<summary>The program sends a preauthorization by itself: nobody is asked whether it goes although the payer may have it. It does not go.</summary>
		[TestMethod]
		public void TheProgramByItself_AsksNobody_AndDoesNotSend() {
			Fake.AnswerProblem("sendClaims",409,ApiClaims.CodeQuestion,"A question.",MakeMayBeWithPayer(82));
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { IsNobodyAsked=true };
			Assert.IsFalse(SendThree(claimLaunchReport,x => throw new AssertFailedException("Asked."),out string statuses));
			Assert.AreEqual(("WWW",1),(statuses,Fake.Calls.Count));
			Assert.AreEqual(PredetReasons.MAY_HAVE_BEEN_SENT,B.PredetPreAuths.GetNotSentReason(claimLaunchReport));
		}

		///<summary>What the program reports of a preauthorization that did not go now: "the clearinghouse did not take it" only when that is sure.</summary>
		[TestMethod]
		[DataRow(409,"already_sent","")]
		[DataRow(409,"claim_received","MayHaveBeenSent")]
		[DataRow(409,"may_be_with_payer","MayHaveBeenSent")]
		[DataRow(422,"claims_invalid","SendFailed")]
		[DataRow(409,"attachments_incomplete","SendFailed")]
		public void AReportedReason_AfterARefusal(int status,string code,string reason) {
			Fake.AnswerProblem("sendClaims",status,code,"The API's title.");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { IsNobodyAsked=true };
			Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string _));
			//Sent by another, the server by itself for example: it went, so nothing is reported.
			Assert.AreEqual(reason=="",B.PredetPreAuths.IsSentMeanwhile(claimLaunchReport));
			if(reason!="") {
				Assert.AreEqual(reason,B.PredetPreAuths.GetNotSentReason(claimLaunchReport));
			}
		}

		///<summary>A sent claim whose letter waits to be printed or mailed (specification 4e7c43a, 2026-12-25): Send is refused, and staff read which letter it is about. Nothing of the
		///batch goes and no status changes. A retry refused while an earlier send is finished says so the same way.</summary>
		[TestMethod]
		public void AClaimWhoseLetterWaits_IsNotSentTwice_AndStaffReadWhy() {
			const string TITLE="A claim was sent already.";
			const string DETAIL="Its letter waits in Claims to Send since 12/24/2026, to be printed and mailed. To send it again on purpose, use Resend.";
			Fake.AnswerProblem("sendClaims",409,"already_sent",TITLE,detail:DETAIL);
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string statuses));
			Assert.AreEqual(("WWW",TITLE+"\r\n"+DETAIL+NOTHING_SENT,false),(statuses,_listShown.Single(),claimLaunchReport.IsUnconfirmed));
			Fake.AnswerProblem("retryClaim",409,"already_sent",TITLE,detail:DETAIL);
			Assert.IsFalse(B.ClaimsSendRouted.Retry(81,"Mail",out string message));
			Assert.AreEqual(TITLE+"\r\n"+DETAIL,message);
		}

		///<summary>A claim that a colleague received, sent, printed or held since Insurance Claims read its list: the API names it, nothing of the batch goes, and the window knows which claims leave its list.</summary>
		[TestMethod]
		[DataRow("claim_received",true)]
		[DataRow("already_sent",true)]
		[DataRow("claim_not_waiting",false)]
		public void AClaimNotWaitingAnyMore_NothingGoes_TheClaimIsNamed_AndTheOthersCanGo(string code,bool isSentBefore) {
			const string NAME="the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits";
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title="A claim is not waiting to be sent any more.",Status=409,Code=code,Instance="req-409",
				Detail="Changed meanwhile: claim 82.",References=new List<ProblemReferencesItem> { new ProblemReferencesItem { Kind="Claim",Num=82,Text="claim 82",Name=NAME } } };
			Fake.Answer("sendClaims",call => new FakeAnswer { Status=409,Body=JsonSerializer.Serialize(problem,ApiJson.Options),ContentType="application/problem+json" });
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string statuses));
			Assert.AreEqual(("WWW",false,isSentBefore),(statuses,claimLaunchReport.IsUnconfirmed,claimLaunchReport.IsSentBefore));
			CollectionAssert.AreEqual(new List<long> { 82 },claimLaunchReport.ListClaimNumsNotWaiting);
			StringAssert.StartsWith(_listShown.Single(),"A claim is not waiting to be sent any more.\r\nChanged meanwhile: "+NAME+".");
			StringAssert.EndsWith(_listShown.Single(),"\r\n\r\nNothing was sent. The other claims are still selected: click Send E-Claims to send them.");
		}

		///<summary>The API is sending the claim for another one just now: not sent here, and a predetermination is not reported as not sent either (PREDET-SERVER).</summary>
		[TestMethod]
		[DataRow("claim_being_sent",true)]
		[DataRow("already_sent",true)]
		[DataRow("sent_meanwhile",true)]
		[DataRow("claim_not_waiting",false)]
		[DataRow("may_be_with_payer",false)]
		public void JustBeingSentByAnother_IsNotNotSent(string code,bool isSentMeanwhile) {
			Fake.AnswerProblem("sendClaims",409,code,"Refused.");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { IsNobodyAsked=true };
			Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string _));
			Assert.AreEqual(isSentMeanwhile,B.PredetPreAuths.IsSentMeanwhile(claimLaunchReport));
		}

		///<summary>Without references the claims are known by their numbers in the API's words, and named by the program.</summary>
		[TestMethod]
		[DataRow("claim 82")]
		[DataRow("claim #82")]
		[DataRow("claims 82, 991 and 992")]
		public void AClaimNotWaitingAnyMore_ByItsNumberOnly_IsNamedByTheProgram(string words) {
			LegacySender.FuncReadNamesForTests=x => {
				B.RecordNameBook recordNameBook=new B.RecordNameBook();
				x.ToList().ForEach(y => recordNameBook.Add(new B.RecordName(B.RecordKind.Claim,y,"the claim of Sampleton, Alex","",true)));
				return recordNameBook;
			};
			try {
				Fake.Answer("sendClaims",call => FakeClaimsApi.Problem(409,"claim_not_waiting","A claim is not waiting to be sent any more.",null,"Held meanwhile: "+words+"."));
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				Assert.IsFalse(SendThree(claimLaunchReport,x => null,out string _));
				CollectionAssert.AreEqual(new List<long> { 82 },claimLaunchReport.ListClaimNumsNotWaiting);
				Assert.AreEqual("A claim is not waiting to be sent any more.\r\nHeld meanwhile: "+words+".\r\n- The claim of Sampleton, Alex\r\n\r\nNothing was sent. The other claims are still selected: click Send E-Claims to send them.",_listShown.Single());
			}
			finally {
				LegacySender.FuncReadNamesForTests=null;
			}
		}

		///<summary>The API refuses received claims from Insurance Claims only, so it is told which window sends.</summary>
		[TestMethod]
		[DataRow(LegacySendContext.SendClaims,"SendClaims")]
		[DataRow(LegacySendContext.EditClaim,"EditClaim")]
		[DataRow(LegacySendContext.Predetermination,null)]
		public void TheWindowThatSends_IsSaid(LegacySendContext legacySendContext,string? context) {
			Fake.AnswerJson("sendClaims",new ClaimSendResult { Claims=new List<Claim> { new Claim { ClaimNum=81 },new Claim { ClaimNum=82 },new Claim { ClaimNum=83 } } });
			Assert.IsTrue(SendThree(new ClaimLaunchReport { Context=legacySendContext },x => null,out string _));
			Assert.AreEqual(context,(string?)Fake.Calls.Single().BodyJson!["Context"]);
		}

		///<summary>The same claim on purpose: Resend, and Claims to Send's Retry by Mail, are other operations than Send, and go.</summary>
		[TestMethod]
		public void AClaimWhoseLetterWaits_GoesOnPurpose() {
			Fake.AnswerProblem("sendClaims",409,"already_sent","A claim was sent already.");
			Fake.AnswerJson("resendClaim",new Claim { ClaimNum=81 });
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out string _));
			Fake.AnswerJson("retryClaim",new Claim { ClaimNum=81 });
			Assert.IsTrue(B.ClaimsSendRouted.Retry(81,"Mail",out string message),message);
			CollectionAssert.AreEqual(new[] { "resendClaim","retryClaim" },Fake.Calls.Select(x => x.OperationId).Where(x => x!="getClaim").ToArray());
			Assert.AreEqual("Mail",(string)Fake.Calls.Last().BodyJson!["Channel"]!);
		}
		#endregion MAY-BE-WITH-PAYER

		private static string GetOperation(bool isResend) {
			return isResend ? "resendClaim" : "sendClaims";
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ARefusal_IsNotSent_AndIsShown(bool isResend) {
			Fake.AnswerProblem(GetOperation(isResend),409,ApiClaims.CodeAttachmentsIncomplete,"An attachment is not completed.");
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => throw new AssertFailedException("A refusal is not looked into.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(isResend,out string claimStatus));
			Assert.AreEqual("W",claimStatus);
			StringAssert.StartsWith(_listShown.Single(),"An attachment is not completed.");
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AQuestionCancelled_IsNotSent(bool isResend) {
			Fake.AnswerProblem(GetOperation(isResend),409,ApiClaims.CodeQuestion,"A question.",new ProblemQuestion { Code="next_insurance_claims",Text="Synthetic?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Send",Value="Send" } } });
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(isResend,out _));
			Assert.AreEqual(0,_listShown.Count);
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId==GetOperation(isResend)));
		}

		[TestMethod]
		public void Resend_Taken_IsSent_AndAFailedReadBeforeIt_IsNot() {
			Fake.AnswerJson("resendClaim",new Claim { ClaimNum=81 });
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(true,out _));
			Assert.AreEqual(0,_listShown.Count);
			Fake.Answer("getClaim",call => new FakeAnswer { IsAbort=true });
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(true,out _),"The send itself was never made.");
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="resendClaim"));
			Assert.AreEqual(1,_listShown.Count);
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AnAnswerThatIsLost_IsLookedInto(bool isResend) {
			Fake.Answer(GetOperation(isResend),call => new FakeAnswer { IsAbort=true });
			//Its transaction is there: it went, and there is nothing to say.
			List<long> listAsked=new List<long>();
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => {
				Assert.IsTrue(seconds>=1 && seconds<120);
				listAsked.AddRange(listClaimNums);
				return listClaimNums;
			};
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend,out string claimStatus));
			Assert.AreEqual(0,_listShown.Count);
			CollectionAssert.AreEqual(new long[] { 81 },listAsked);
			Assert.AreEqual(0,_countDeliveryReads);
			Assert.IsTrue(isResend || claimStatus=="S","Send Claims takes it off its list.");
			//Not marked yet, but the API has a delivery made just now: never offered as unsent.
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => new List<long>();
			SetDelivery(() => new ClearinghouseDelivery { DeliveryNum=501,State="Pending",DateTimeCreated=DateTimeOffset.UtcNow });
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend,out _));
			StringAssert.Contains(_listShown.Single(),"Do not send them again.");
			//Nothing tells: an older delivery is an earlier send's, a cancelled one goes nowhere, and one that cannot be read says nothing.
			foreach(Func<ClearinghouseDelivery?> funcDelivery in new Func<ClearinghouseDelivery?>[] { () => null,
				() => new ClearinghouseDelivery { DeliveryNum=500,State="Confirmed",DateTimeCreated=DateTimeOffset.UtcNow.AddDays(-3) },
				() => new ClearinghouseDelivery { DeliveryNum=502,State="Cancelled",DateTimeCreated=DateTimeOffset.UtcNow },
				() => throw new ApiUnavailableException("listClearinghouseDeliveries","The synthetic API is not answering.") })
			{
				SetDelivery(funcDelivery);
				Assert.AreEqual(ClaimSendOutcome.NotKnown,Send(isResend,out claimStatus));
				Assert.AreEqual("W",claimStatus);
				StringAssert.StartsWith(_listShown.Single(),"It is not known whether this claim was sent.");
				StringAssert.Contains(_listShown.Single(),isResend ? "It may have been sent again. Look at the claim's history before you press Resend." : "look at Claim Status");
				Assert.AreEqual(!isResend,_listShown.Single().Contains("Claim Status",StringComparison.Ordinal),"A claim that is sent again was Sent before.");
			}
		}

		///<summary>Resend without an answer, of which nothing is known: pressed again, it is the same one, and staff read that the claim went once. After that, or once it is known, Resend is a new one.</summary>
		[TestMethod]
		public void Resend_AnswerLost_PressedAgain_GoesOnce() {
			string eTag="\"5\"";
			Fake.Answer("getClaim",call => FakeClaimsApi.Json(200,new Claim { ClaimNum=81 },eTag));
			Dictionary<string,string> dictTaken=new Dictionary<string,string>();
			bool isLost=true;
			bool isArriving=true;
			Fake.Answer("resendClaim",call => {
				if(isArriving && !dictTaken.ContainsKey(call.IdempotencyKey)) {
					if(call.IfMatch!=eTag) {
						return FakeClaimsApi.Problem(412,"precondition_failed","Changed",null);
					}
					dictTaken[call.IdempotencyKey]=call.IfMatch;
					eTag="\"6\"";//its dates are another now
				}
				return isLost ? new FakeAnswer { IsAbort=true } : FakeClaimsApi.Json(200,new Claim { ClaimNum=81 });
			});
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Send(isResend:true,out _));
			isLost=false;
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out _));
			Assert.AreEqual(1,dictTaken.Count);
			StringAssert.Contains(_listShown.Single(),"the claim was sent again once, not twice");
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out _));
			Assert.AreEqual(2,dictTaken.Count,"On purpose.");
			Assert.AreEqual(0,_listShown.Count);
			//It never arrived, and the claim was changed since: a new one, without a word.
			isLost=true;
			isArriving=false;
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Send(isResend:true,out _));
			isLost=false;
			isArriving=true;
			eTag="\"7\"";
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out _));
			Assert.AreEqual(3,dictTaken.Count);
			Assert.AreEqual(0,_listShown.Count);
			//Its transaction is there: that one is over, and the next is a new one.
			isLost=true;
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => listClaimNums;
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out _));
			isLost=false;
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(isResend:true,out _));
			Assert.AreEqual(5,dictTaken.Count);
			Assert.AreEqual(0,_listShown.Count);
		}

		///<summary>The API hands the batch over before it marks the claims: an error of its own may come after that.</summary>
		[TestMethod]
		public void AnErrorOfTheApi_IsNotSent_OnlyWhenNothingIsThere() {
			Fake.AnswerProblem("sendClaims",500,"internal","Something went wrong.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(false,out _));
			StringAssert.StartsWith(_listShown.Single(),"Something went wrong.");
			SetDelivery(() => new ClearinghouseDelivery { DeliveryNum=501,State="Held",DateTimeCreated=DateTimeOffset.UtcNow });
			Assert.AreEqual(ClaimSendOutcome.Sent,Send(false,out _));
			SetDelivery(() => throw new ApiUnavailableException("listClearinghouseDeliveries","The synthetic API is not answering."));
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Send(false,out _));
		}

		///<summary>Nobody knows what became of the first Resend, and a refusal that does not look at it says nothing of it: the next one is still the first.</summary>
		[TestMethod]
		[DataRow(403,"permission_denied")]
		[DataRow(409,"idempotency_in_progress")]
		[DataRow(409,"record_busy")]
		[DataRow(500,"internal")]
		public void Resend_AnswerLost_ThenRefusedForAnotherReason_StaysTheSame(int status,string code) {
			Fake.Answer("resendClaim",call => new FakeAnswer { IsAbort=true });
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Send(isResend:true,out _));
			for(int i=0;i<6;i++) {//the last answer is dequeued too
				Fake.Answer("resendClaim",call => FakeClaimsApi.Problem(status,code,"Not now",null));
			}
			Send(isResend:true,out _);
			Send(isResend:true,out _);
			Assert.AreEqual(1,Fake.Calls.Where(x => x.OperationId=="resendClaim").Select(x => x.IdempotencyKey).Distinct().Count());
		}

		[TestMethod]
		public void AnApiThatIsNotThere_IsNotSent() {
			_server.Dispose();
			B.ClaimsSendRouted.FuncReadSentWithinOverride=(listClaimNums,seconds) => throw new AssertFailedException("It never went out.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,Send(false,out string claimStatus));
			Assert.AreEqual("W",claimStatus);
			Assert.AreEqual(1,_listShown.Count);
		}

		private class ScriptedHandler:HttpMessageHandler {
			public readonly Queue<HttpRequestError> QueueErrors=new Queue<HttpRequestError>();

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				throw new HttpRequestException(QueueErrors.Dequeue(),"synthetic");
			}

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				throw new HttpRequestException(QueueErrors.Dequeue(),"synthetic");
			}
		}

		///<summary>The transport tries once more: when the first try's answer is lost and the second one is refused, the first may have been done.</summary>
		[TestMethod]
		[DataRow(HttpRequestError.ConnectionError,HttpRequestError.ConnectionError,false)]
		[DataRow(HttpRequestError.ResponseEnded,HttpRequestError.ConnectionError,true)]
		[DataRow(HttpRequestError.ConnectionError,HttpRequestError.ResponseEnded,true)]
		public void TheFirstTryCountsToo(HttpRequestError httpRequestError1,HttpRequestError httpRequestError2,bool isExpected) {
			ScriptedHandler scriptedHandler=new ScriptedHandler();
			scriptedHandler.QueueErrors.Enqueue(httpRequestError1);
			scriptedHandler.QueueErrors.Enqueue(httpRequestError2);
			using ApiTransport apiTransport=new ApiTransport(ApiAddress.Parse(_server.Address),new HttpClient(scriptedHandler),null,line => { },true);
			ApiUnavailableException ex=Assert.ThrowsExactly<ApiUnavailableException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.AreEqual(isExpected,ex.MayHaveReachedApi);
			Assert.AreEqual(0,scriptedHandler.QueueErrors.Count);
		}

		private static string Read(params string[] arrayParts) {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.Local.slnf"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return File.ReadAllText(Path.Combine(directoryInfo!.FullName,Path.Combine(arrayParts))).Replace("\r\n","\n");
		}

		///<summary>The API writes "Claim sent from ..." itself for each claim it sends: the windows wrote it a second time.</summary>
		[TestMethod]
		public void TheWindows_LogOnlyWhatTheProgramSent() {
			string sendClaims=Read("OpenPmsDental","Forms","FormClaimsSend.cs");
			Assert.IsTrue(Regex.IsMatch(sendClaims,@"if\(!isSentByProgram\) \{[^\n]*\n\t+continue;\n\t+\}\n[^\n]*\n\t+SecurityLogs\.MakeLogEntry\(EnumPermType\.ClaimSend,[^\n]*Claim sent from Claims Send Window\."));
			string editClaim=Read("OpenPmsDental","Forms","FormClaimEdit.cs");
			Assert.IsTrue(Regex.IsMatch(editClaim,@"if\(claimSendNext\.IsLogged\) \{\n\t+SecurityLogs\.MakeLogEntry\(EnumPermType\.ClaimSend,[^\n]*Claim sent from Claim Edit Window\."));
			Assert.AreEqual(1,Regex.Matches(editClaim,"Claim sent from Claim Edit Window").Count);
		}
	}
}
