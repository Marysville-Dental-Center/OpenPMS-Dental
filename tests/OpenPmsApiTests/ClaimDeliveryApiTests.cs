// CH-DELIVERY (docs/specs/consistency-fixes.md, section 1; docs/port-notes/CH-DELIVERY.md): a claim's delivery at the OpenPMS API against the fake
// API. Edit Claim's Delivery row in each state (the failed part's reason bounded and cleaned), the claim's newest delivery read by ClaimNum, the
// question asked before a claim is sent again in each state, Cancel Mailing with its key and reason, Send Again's question and log text, the
// Outstanding Insurance Claims' Delivery cells, Claims to Send's "Sent again", and an API that refuses the user (403) or does not answer. Which
// claims were sent through the API, from their sends and prints. Fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Etrans=OpenPmsDentalBusiness.Etrans;//the specification's Etrans (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Etrans

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimDeliveryApiTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig() {
				FakeApiServer=ApiTestKit.StartServer();
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
			}

			public List<RecordedRequest> GetRequests(string pathStart) {
				return FakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		///<summary>A delivery of claim claimNum (the fake's helper gives ClaimNum 1000+deliveryNum).</summary>
		private static ClearinghouseDelivery MakeDelivery(long deliveryNum,long claimNum,string state,string failReason="") {
			ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeDelivery(deliveryNum,state,failReason);
			clearinghouseDelivery.ClaimNum=claimNum;
			if(state=="Failed") {
				clearinghouseDelivery.Parts[0].MayBeWithPayer=false;//the payer does not have it; MayBeWithPayerTests has the others
			}
			return clearinghouseDelivery;
		}

		private static Etrans MakeEtrans(long etransNum,long claimNum,EtransType etransType,long clearinghouseNum,int minutesAgo) {
			return new Etrans { EtransNum=etransNum,ClaimNum=claimNum,Etype=etransType,ClearingHouseNum=clearinghouseNum,
				DateTimeTrans=new DateTime(2026,12,7,12,0,0).AddMinutes(-minutesAgo) };
		}

		///<summary>Clearinghouse 5 is the OpenPMS API's, 6 another one's.</summary>
		private static EclaimsCommBridge? GetCommBridge(long clearinghouseNum) {
			switch(clearinghouseNum) {
				case 5:
					return EclaimsCommBridge.OpenPmsApi;
				case 6:
					return EclaimsCommBridge.ClaimConnect;
				default:
					return null;
			}
		}

		///<summary>CLAIM-ONCE (OpenPMS-Dental-API-Service d614bb3): a claim at Waiting to Send says what its earlier delivery holds it for; any other claim
		///reads as before, and a failure the API does not try again itself stays a failure.</summary>
		[TestMethod]
		public void GetText_ClaimWaitingToSend_SaysWhatItsEarlierDeliveryDoes() {
			string Text(ClearinghouseDelivery clearinghouseDelivery,bool isClaimWaiting) {
				return OpenPmsApiClaimDelivery.GetText(OpenPmsApiClaimDelivery.GetState(clearinghouseDelivery),isClaimWaiting,x => x);
			}
			Assert.AreEqual(OpenPmsApiClaimDelivery.TextWaitingEarlier,Text(MakeDelivery(1,101,"Pending"),true));
			Assert.AreEqual(OpenPmsApiClaimDelivery.TextSending,Text(MakeDelivery(1,101,"Pending"),false));
			Assert.AreEqual(OpenPmsApiClaimDelivery.TextCancelledForNew,Text(MakeDelivery(1,101,"Cancelled"),true));
			Assert.AreEqual(OpenPmsApiClaimDelivery.TextCancelled,Text(MakeDelivery(1,101,"Cancelled"),false));
			foreach(string waitingFor in new[] { "Site","WorkflowFix","WorkerRestart" }) {
				ClearinghouseDelivery clearinghouseDelivery=MakeDelivery(2,102,"Failed","The payer's site is down");
				clearinghouseDelivery.Parts[0].WaitingFor=waitingFor;
				Assert.AreEqual(OpenPmsApiClaimDelivery.TextWaitingEarlier,Text(clearinghouseDelivery,true),waitingFor);
				Assert.AreEqual("Failed: The payer's site is down",Text(clearinghouseDelivery,false),waitingFor);
			}
			Assert.AreEqual("Failed: The subscriber ID was refused",Text(MakeDelivery(3,103,"Failed","The subscriber ID was refused"),true));
		}

		[TestMethod]
		public void IsSentThroughApi_TheNewestSendOrPrintDecides() {
			Assert.IsTrue(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimSent,5,10) },GetCommBridge));
			Assert.IsFalse(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans>(),GetCommBridge),"Never sent.");
			Assert.IsFalse(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimSent,6,10) },GetCommBridge),
				"Sent through another clearinghouse.");
			Assert.IsFalse(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimSent,5,10),
				MakeEtrans(2,41,EtransType.ClaimPrinted,0,5) },GetCommBridge),"Printed since (after Send Again): no longer the API's.");
			Assert.IsTrue(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimPrinted,0,10),
				MakeEtrans(2,41,EtransType.ClaimSent,5,5) },GetCommBridge),"Printed first, then sent through the API.");
			Assert.IsTrue(OpenPmsApiClaimDelivery.IsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimSent,6,5),
				MakeEtrans(2,41,EtransType.ClaimSent,5,5) },GetCommBridge),"The same minute: the later entry decides.");
			HashSet<long> hashSet=OpenPmsApiClaimDelivery.GetClaimNumsSentThroughApi(new List<Etrans> { MakeEtrans(1,41,EtransType.ClaimSent,5,10),
				MakeEtrans(2,42,EtransType.ClaimSent,6,10),MakeEtrans(3,43,EtransType.ClaimSent,5,10),MakeEtrans(4,43,EtransType.ClaimPrinted,0,1) },
				GetCommBridge);
			CollectionAssert.AreEquivalent(new List<long> { 41 },hashSet.ToList());
		}

		[TestMethod]
		public void ReadState_EachState_ItsRowText() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(1,101,"Held"));
			rig.Fake.ListDeliveries.Add(MakeDelivery(2,102,"Failed","The payer's site refused the subscriber ID."));
			ClearinghouseDelivery deliveryMail=MakeDelivery(3,103,"AwaitingMail");
			deliveryMail.Parts[0].MailingNum=12;
			deliveryMail.Parts[0].Channel=ClearinghouseApiClient.ChannelMail;
			rig.Fake.ListDeliveries.Add(deliveryMail);
			rig.Fake.ListDeliveries.Add(MakeDelivery(4,104,"Sent"));
			rig.Fake.ListDeliveries.Add(MakeDelivery(5,105,"Pending"));
			ClearinghouseDelivery deliveryConfirmed=MakeDelivery(6,106,"Confirmed");
			deliveryConfirmed.Parts[0].ConfirmationNumber="EX-55501";
			rig.Fake.ListDeliveries.Add(deliveryConfirmed);
			rig.Fake.ListDeliveries.Add(MakeDelivery(7,107,"Cancelled"));
			rig.Fake.ListDeliveries.Add(MakeDelivery(8,108,"Mailed"));
			Dictionary<long,(ClaimDeliveryKind kind,string text)> dictExpected=new Dictionary<long,(ClaimDeliveryKind,string)> {
				{ 101,(ClaimDeliveryKind.Held,"Held: waiting in Claims to Send") },
				{ 102,(ClaimDeliveryKind.Failed,"Failed: The payer's site refused the subscriber ID.") },
				{ 103,(ClaimDeliveryKind.ToMail,"To mail: waiting in Claims to Send") },
				{ 104,(ClaimDeliveryKind.Sending,"Sending") },
				{ 105,(ClaimDeliveryKind.Sending,"Sending") },
				{ 106,(ClaimDeliveryKind.Delivered,"Delivered (payer's claim number EX-55501)") },
				{ 107,(ClaimDeliveryKind.Cancelled,"Cancelled") },
				{ 108,(ClaimDeliveryKind.Mailed,"Mailed") },
				{ 109,(ClaimDeliveryKind.NotKnown,"Not known to the OpenPMS API") },
			};
			foreach(KeyValuePair<long,(ClaimDeliveryKind kind,string text)> pair in dictExpected) {
				ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.ReadState(rig.Client,pair.Key,hasPermission:true);
				Assert.AreEqual(pair.Value.kind,claimDeliveryState.Kind,"Claim "+pair.Key);
				Assert.AreEqual(pair.Value.text,OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x),"Claim "+pair.Key);
			}
			ClaimDeliveryState stateMail=OpenPmsApiClaimDelivery.ReadState(rig.Client,103,true);
			Assert.AreEqual(12,stateMail.MailingNum,"The mailing Cancel Mailing names.");
			Assert.AreEqual(ClaimsToSendView.ToMail,stateMail.View);
			Assert.IsTrue(stateMail.IsClaimsToSendShown);
			ClaimDeliveryState stateFailed=OpenPmsApiClaimDelivery.ReadState(rig.Client,102,true);
			Assert.IsTrue(stateFailed.IsSendAgainShown);
			Assert.AreEqual(2,stateFailed.DeliveryNum);
			Assert.AreEqual(ClaimsToSendView.Failed,stateFailed.View);
			Assert.IsFalse(OpenPmsApiClaimDelivery.ReadState(rig.Client,106,true).IsClaimsToSendShown,"Delivered: nothing waits in Claims to Send.");
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/deliveries").First();
			StringAssert.Contains(recordedRequest.PathAndQuery,"ClaimNum=101");
			StringAssert.Contains(recordedRequest.PathAndQuery,"Limit=1");
			Assert.IsFalse(recordedRequest.PathAndQuery.Contains("State="),"Every state: the newest delivery, whatever its state.");
		}

		[TestMethod]
		public void ReadState_TheNewestDelivery_NotAnOlderFailedOne() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(21,201,"Sent"));//newest first, as the API lists them
			rig.Fake.ListDeliveries.Add(MakeDelivery(20,201,"Failed","It was not entered."));
			Assert.AreEqual(ClaimDeliveryKind.Sending,OpenPmsApiClaimDelivery.ReadState(rig.Client,201,true).Kind);
		}

		[TestMethod]
		public void ReadState_TheReasonCleanedAndBounded() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(1,101,"Failed","  The payer's\r\nsite\tsaid:\u0007 "+new string('x',500)));
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.ReadState(rig.Client,101,true);
			Assert.IsTrue(claimDeliveryState.Reason.StartsWith("The payer's site said: x",StringComparison.Ordinal),claimDeliveryState.Reason);
			Assert.IsTrue(claimDeliveryState.Reason.Length<=OpenPmsApiClaimDelivery.MaxReasonLength,claimDeliveryState.Reason.Length.ToString());
			Assert.IsFalse(claimDeliveryState.Reason.Any(char.IsControl));
			Assert.AreEqual("",OpenPmsApiClaimDelivery.CleanText(null,10));
			Assert.AreEqual("Failed",OpenPmsApiClaimDelivery.GetText(OpenPmsApiClaimDelivery.GetState(MakeDelivery(2,102,"Failed")),x => x),
				"No reason: Failed alone.");
		}

		[TestMethod]
		public void ReadState_NoPermission_AsksNothing_AndA403ShowsTheSame() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(1,101,"Held"));
			ClaimDeliveryState stateNotAsked=OpenPmsApiClaimDelivery.ReadState(rig.Client,101,hasPermission:false);
			Assert.AreEqual(ClaimDeliveryKind.NoPermission,stateNotAsked.Kind);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/deliveries").Count,"Nothing asked without Claim Send or Claim View.");
			rig.Fake.IsDeliveriesForbidden=true;
			ClaimDeliveryState stateRefused=OpenPmsApiClaimDelivery.ReadState(rig.Client,101,hasPermission:true);
			Assert.AreEqual(ClaimDeliveryKind.NoPermission,stateRefused.Kind);
			Assert.AreEqual(OpenPmsApiClaimDelivery.TextNoPermission,OpenPmsApiClaimDelivery.GetText(stateRefused,x => x));
			Assert.IsFalse(stateRefused.IsSendAgainShown || stateRefused.IsClaimsToSendShown);
		}

		[TestMethod]
		public void ReadState_TheApiNotAnswering_Unknown_WithItsMessage() {
			using Rig rig=new Rig();
			rig.Fake.IsDeliveriesDropped=true;
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.ReadState(rig.Client,101,true);
			Assert.AreEqual(ClaimDeliveryKind.Unknown,claimDeliveryState.Kind);
			StringAssert.StartsWith(OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x),"Unknown: ");
			Assert.AreNotEqual("",claimDeliveryState.Reason);
			ClaimResendQuestion? claimResendQuestion=OpenPmsApiClaimDelivery.GetResendQuestion(claimDeliveryState);
			Assert.IsNotNull(claimResendQuestion);
			CollectionAssert.AreEqual(new List<ClaimResendChoice> { ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel },claimResendQuestion!.ListChoices);
			string text=OpenPmsApiClaimDelivery.GetQuestionText(claimResendQuestion,x => x);
			StringAssert.StartsWith(text,OpenPmsApiClaimDelivery.QuestionUnknown+" ");
			StringAssert.EndsWith(text,OpenPmsApiClaimDelivery.ChoiceChangeAnyway);
		}

		[TestMethod]
		public void ResendQuestion_EachState() {
			ClaimResendQuestion? questionHeld=OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(1,101,"Held")));
			CollectionAssert.AreEqual(new List<ClaimResendChoice> { ClaimResendChoice.OpenClaimsToSend,ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel },
				questionHeld!.ListChoices);
			Assert.AreEqual(OpenPmsApiClaimDelivery.QuestionHeld+"\r\n\r\n"+OpenPmsApiClaimDelivery.ChoicesHeld,
				OpenPmsApiClaimDelivery.GetQuestionText(questionHeld,x => x));
			ClaimResendQuestion? questionMail=OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(3,103,"AwaitingMail")));
			CollectionAssert.AreEqual(new List<ClaimResendChoice> { ClaimResendChoice.CancelMailingAndContinue,ClaimResendChoice.Cancel },
				questionMail!.ListChoices);
			StringAssert.EndsWith(OpenPmsApiClaimDelivery.GetQuestionText(questionMail,x => x),OpenPmsApiClaimDelivery.ChoiceCancelMailing);
			ClaimResendQuestion? questionSending=OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(4,104,"Pending")));
			CollectionAssert.AreEqual(new List<ClaimResendChoice> { ClaimResendChoice.ChangeAnyway,ClaimResendChoice.Cancel },questionSending!.ListChoices);
			ClaimResendQuestion? questionNoPermission=OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetStateNoPermission());
			StringAssert.Contains(OpenPmsApiClaimDelivery.GetQuestionText(questionNoPermission!,x => x),OpenPmsApiClaimDelivery.TextNoPermission);
			foreach(string state in new[] { "Failed","Confirmed","Mailed","Cancelled" }) {
				Assert.IsNull(OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(9,109,state))),state+" asks nothing.");
			}
			Assert.IsNull(OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(null)),"Not known to the API: asks nothing.");
			Assert.IsNull(OpenPmsApiClaimDelivery.GetResendQuestion(new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi }));
			Assert.AreEqual("",OpenPmsApiClaimDelivery.GetText(new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi },x => x),
				"Not sent through the API: the row is hidden.");
		}

		[TestMethod]
		public void SendAgain_QuotesTheReason_AndItsLogLineNamesTheDelivery() {
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(MakeDelivery(41,1041,"Failed","The payer's site refused the subscriber ID"));
			string question=OpenPmsApiClaimDelivery.GetSendAgainQuestion(claimDeliveryState,x => x);
			Assert.AreEqual("The payer's site refused the subscriber ID.\r\n\r\n"+OpenPmsApiClaimDelivery.QuestionSendAgain,question);
			string questionNoReason=OpenPmsApiClaimDelivery.GetSendAgainQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(42,1042,"Failed")),x => x);
			StringAssert.StartsWith(questionNoReason,OpenPmsApiClaimDelivery.MessageNoReason);
			Assert.AreEqual("Delivery #41 failed at the OpenPMS API; set to Waiting to Send to send again.",
				OpenPmsApiClaimDelivery.MakeSendAgainLogText(claimDeliveryState.DeliveryNum));
			Assert.AreEqual("[Failed]: The payer's site refused the subscriber ID",OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => "["+x+"]"),
				"The constant part is translated; the API's words are not.");
		}

		///<summary>CH-SENDNOW: Send Later's question says nothing is sent now; Send Now's asks to save and send now; both quote the reason and warn
		///that the payer may get it twice.</summary>
		[TestMethod]
		public void SendLaterAndSendNow_QuoteTheReason_SayWhenItGoes() {
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(MakeDelivery(41,1041,"Failed","The payer's site refused the subscriber ID"));
			string questionLater=OpenPmsApiClaimDelivery.GetSendAgainQuestion(claimDeliveryState,x => x);
			string questionNow=OpenPmsApiClaimDelivery.GetSendNowQuestion(claimDeliveryState,x => x);
			Assert.AreEqual("The payer's site refused the subscriber ID.\r\n\r\n"+OpenPmsApiClaimDelivery.QuestionSendNow,questionNow);
			StringAssert.Contains(questionLater,"Nothing is sent now");
			StringAssert.Contains(questionLater,"Insurance Claims");
			StringAssert.Contains(questionNow,"send the claim now");
			foreach(string question in new[] { questionLater,questionNow }) {
				StringAssert.Contains(question,"the payer would get it twice");
			}
			StringAssert.StartsWith(OpenPmsApiClaimDelivery.GetSendNowQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery(42,1042,"Failed")),x => x),
				OpenPmsApiClaimDelivery.MessageNoReason);
			StringAssert.Contains(OpenPmsApiClaimDelivery.MessageNeedsClaimSend,"Send Later and Send Now");
		}

		[TestMethod]
		public void CancelMailingForResend_CancelsWithItsKeyAndReason() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(12));
			Assert.IsTrue(OpenPmsApiClaimDelivery.CancelMailingForResend(rig.Client,12,out string message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/mailings/12/Cancel").Single();
			Assert.AreEqual("POST",recordedRequest.Method);
			Assert.AreEqual("opms-mail12-Cancel",recordedRequest.GetHeader("Idempotency-Key"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual(OpenPmsApiClaimDelivery.ReasonCancelMailing,jsonDocument.RootElement.GetProperty("Reason").GetString());
			Assert.AreEqual("Cancelled",rig.Fake.ListMailings[0].State);
			Assert.IsFalse(OpenPmsApiClaimDelivery.CancelMailingForResend(rig.Client,0,out string messageNone));
			Assert.AreNotEqual("",messageNone);
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/mailings").Count(x => x.Method=="POST"),"No mailing named: nothing asked.");
		}

		[TestMethod]
		public void OutstandingCells_HeldBeforeToMailBeforeFailed_OnlyTheApisClaims() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(1,101,"Held"));
			rig.Fake.ListDeliveries.Add(MakeDelivery(2,102,"Failed","Refused."));
			rig.Fake.ListDeliveries.Add(MakeDelivery(4,104,"Sent"));//104 sent again since its failure (newest first)
			rig.Fake.ListDeliveries.Add(MakeDelivery(3,104,"Failed","Refused."));
			rig.Fake.ListDeliveries.Add(MakeDelivery(5,105,"Held"));
			rig.Fake.ListDeliveries.Add(MakeDelivery(6,106,"Failed","Refused."));//not sent through the API by its history
			ClearinghouseMailing clearinghouseMailing=FakeClearinghouseApi.MakeMailing(7);
			clearinghouseMailing.ClaimNum=103;
			rig.Fake.ListMailings.Add(clearinghouseMailing);
			ClearinghouseMailing clearinghouseMailingHeldToo=FakeClearinghouseApi.MakeMailing(8,"Printed");
			clearinghouseMailingHeldToo.ClaimNum=105;
			rig.Fake.ListMailings.Add(clearinghouseMailingHeldToo);
			Dictionary<long,OutstandingDeliveryCell> dictCells=OpenPmsApiClaimDelivery.ReadOutstandingCells(rig.Client,
				new HashSet<long> { 101,102,103,104,105,107 });
			Assert.AreEqual("Held",dictCells[101].Text);
			Assert.AreEqual("Failed",dictCells[102].Text);
			Assert.AreEqual("To mail",dictCells[103].Text);
			Assert.IsFalse(dictCells.ContainsKey(104),"Sent again since: not Failed.");
			Assert.AreEqual("Held",dictCells[105].Text,"Held before To mail.");
			Assert.IsFalse(dictCells.ContainsKey(106),"Not the API's claim.");
			Assert.IsFalse(dictCells.ContainsKey(107),"Nothing waiting: blank.");
			Assert.IsTrue(dictCells.Values.All(x => x.ToolTip==""));
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/deliveries");
			Assert.AreEqual(4,listRequests.Count,"Held, Failed, then each failed claim's newest delivery.");
		}

		[TestMethod]
		public void OutstandingCells_NoClaims_NothingAsked_TheApiNotAnswering_AllUnknown() {
			using Rig rig=new Rig();
			Assert.AreEqual(0,OpenPmsApiClaimDelivery.ReadOutstandingCells(rig.Client,new HashSet<long>()).Count);
			Assert.AreEqual(0,rig.FakeApiServer.GetRequests().Count(x => x.PathAndQuery.Contains("/clearinghouse/")),"No claim: nothing asked.");
			rig.Fake.IsDeliveriesDropped=true;
			Dictionary<long,OutstandingDeliveryCell> dictCells=OpenPmsApiClaimDelivery.ReadOutstandingCells(rig.Client,new HashSet<long> { 101,102 });
			Assert.AreEqual(2,dictCells.Count);
			Assert.IsTrue(dictCells.Values.All(x => x.Text==OpenPmsApiClaimDelivery.CellUnknown && x.ToolTip!=""),"Unknown, with why as the tool tip.");
		}

		[TestMethod]
		public void ClaimsToSendFailed_ARowSentAgainSince_ShowsSentAgain() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(MakeDelivery(4,104,"Held"));//sent again since
			rig.Fake.ListDeliveries.Add(MakeDelivery(3,104,"Failed","Refused."));
			rig.Fake.ListDeliveries.Add(MakeDelivery(2,102,"Failed","Refused."));
			List<HeldClaimRow> listRows=new List<HeldClaimRow> {
				new HeldClaimRow { DeliveryNum=3,ClaimNum=104,State=ClearinghouseApiClient.StateFailed },
				new HeldClaimRow { DeliveryNum=2,ClaimNum=102,State=ClearinghouseApiClient.StateFailed },
			};
			OpenPmsApiClaimDelivery.ReadSentAgain(rig.Client,listRows);
			Assert.AreEqual(OpenPmsApiClaimDelivery.StateSentAgain,listRows[0].State);
			Assert.AreEqual(ClearinghouseApiClient.StateFailed,listRows[1].State,"Still its newest: still Failed.");
			StringAssert.Contains(OpenPmsApiClaimsToSend.MessageFailedInfo,"Send Now");//CH-SENDNOW: Send Again renamed Send Later, Send Now added
			StringAssert.Contains(OpenPmsApiClaimsToSend.MessageFailedInfo,"Send Later");
			StringAssert.Contains(OpenPmsApiClaimsToSend.MessageFailedInfo,"as it was sent");
			StringAssert.Contains(OpenPmsApiClaimsToSend.MessageFailedInfo,"Sent again");
		}
	}
}
