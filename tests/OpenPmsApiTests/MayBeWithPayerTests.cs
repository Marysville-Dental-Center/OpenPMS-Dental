// MAY-BE-WITH-PAYER (docs/port-notes/MAY-BE-WITH-PAYER.md): a claim whose electronic delivery failed after it may have reached the payer. Not in the payer's list proves nothing
// (OpenPMS-Dental-API 51261e6), so nothing here may say that the payer does not have it, or that it is sent again by itself; and no way to send it goes without a warning. Against
// the fake API; fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MayBeWithPayerTests {
		private static readonly DateTimeOffset _dateTimeSent=new DateTimeOffset(2026,12,20,9,0,0,TimeSpan.Zero);
		private static readonly DateTimeOffset _dateTimeDue=new DateTimeOffset(2026,12,23,9,0,0,TimeSpan.Zero);

		///<summary>A failed delivery with the check of the payer's list; check "": none.</summary>
		private static ClearinghouseDelivery Make(long deliveryNum,string check,bool? isMayBeWithPayer=true,string? waitingFor=null) {
			ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeFailedDelivery(deliveryNum,"The site stopped answering",isMayBeWithPayer,1);
			ClearinghouseDeliveryPart part=clearinghouseDelivery.Parts[0];
			part.WaitingFor=waitingFor??(check=="Waiting" ? "RecentClaimsCheck" : null);
			part.FailureClass="MayBeWithPayer";
			part.DateTimeSent=_dateTimeSent;
			if(check!="") {
				part.RecentClaimsCheck=new ClearinghouseRecentClaimsCheck { State=check,DateTimeDue=_dateTimeDue,DateTimeChecked=check=="Waiting" ? (DateTimeOffset?)null : _dateTimeDue };
			}
			return clearinghouseDelivery;
		}

		private static string DueText => _dateTimeDue.LocalDateTime.ToString("g",CultureInfo.CurrentCulture);

		private static string Account(string status,ClearinghouseDelivery clearinghouseDelivery) {
			return AccountClaimDelivery.GetDescription("Pri Claim\r\n"+status+"\r\nClaim Number: 1",OpenPmsApiClaimDelivery.GetState(clearinghouseDelivery),x => x,x => x).Split("\r\n")[1];
		}

		#region What is said
		[TestMethod]
		public void WhileItIsLookedFor_NobodySendsItAgain_AndNothingSaysItGoesByItself() {
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(Make(1,"Waiting"));
			Assert.IsTrue(claimDeliveryState.IsLookedFor && claimDeliveryState.IsMayBeWithPayer && !claimDeliveryState.IsRetriedByApi);
			Assert.AreEqual("May be with the payer: don't send it again",Account("Sent",Make(1,"Waiting")));
			Assert.AreEqual("Waiting to Send (may be with the payer: don't send it)",Account("Waiting to Send",Make(1,"Waiting")),"Not like a claim to send.");
			string expected="May be with the payer: don't send it again. Next look on its site: "+DueText+".";
			foreach(bool isClaimWaiting in new[] { false,true }) {
				Assert.AreEqual(expected+" The site stopped answering",OpenPmsApiClaimDelivery.GetText(claimDeliveryState,isClaimWaiting,x => x),"Not \"It goes out once\".");
			}
			ClearinghouseDelivery deliveryNoTime=Make(1,"",waitingFor:"RecentClaimsCheck");
			Assert.AreEqual("This claim may already be with the payer. Don't send it again. It is being looked for on the payer's site.",
				OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(deliveryNoTime.Parts,x => x),"Without a time.");
		}

		[TestMethod]
		public void NotFound_IsNotNotThere() {
			//An API before 51261e6 gave false for a claim that was not found.
			foreach(bool? isMayBeWithPayer in new bool?[] { true,false,null }) {
				ClearinghouseDelivery clearinghouseDelivery=Make(2,"NotFound",isMayBeWithPayer);
				ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(clearinghouseDelivery);
				Assert.IsTrue(claimDeliveryState.IsMayBeWithPayer && !claimDeliveryState.IsLookedFor && !claimDeliveryState.IsRetriedByApi);
				Assert.AreEqual("Failed: ask the payer before you send it again. Not found on its site in 3 days. The site stopped answering",OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x));
				Assert.AreEqual("Failed: check with the payer before resending",Account("Sent",clearinghouseDelivery));
				Assert.AreEqual("Waiting to Send (check with the payer first)",Account("Waiting to Send",clearinghouseDelivery));
				ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(clearinghouseDelivery,null)!;
				Assert.IsTrue(claimRetry.IsWarning,"No is Retry's default.");
				string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
				Assert.IsFalse(question.Contains(OpenPmsApiClaimsToSend.MessageRetryNotWithPayer) || question.Contains("does not have"),question);
				StringAssert.Contains(question,"Not found on the payer's site in 3 days. Ask the payer before you send it again.");
			}
			ClearinghouseDelivery deliveryNoDays=Make(2,"NotFound");
			deliveryNoDays.Parts[0].DateTimeSent=null;
			StringAssert.Contains(OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(deliveryNoDays.Parts,x => x),"Not found on the payer's site. Ask the payer");
		}

		[TestMethod]
		public void NobodyCouldLook_OrTheApiDoesNotSay() {
			foreach(ClearinghouseDelivery clearinghouseDelivery in new[] { Make(3,"Unavailable"),Make(3,"Unavailable",false),Make(3,""),Make(3,"",null) }) {
				Assert.AreEqual("This claim may already be with the payer. Ask the payer before you send it again.",
					OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(clearinghouseDelivery.Parts,x => x));
				Assert.AreEqual("Waiting to Send (check with the payer first)",Account("Waiting to Send",clearinghouseDelivery));
			}
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(Make(3,"",false).Parts,x => x),"The API knows that the payer does not have it.");
			Assert.AreEqual("Waiting to Send (last try failed)",Account("Waiting to Send",Make(3,"",false)));
			//A claim that may be with the payer is tried again by no software, whatever its part waits for.
			Assert.IsFalse(OpenPmsApiClaimDelivery.GetState(Make(3,"",true,"Site")).IsRetriedByApi);
			Assert.IsTrue(OpenPmsApiClaimDelivery.GetState(Make(3,"",false,"Site")).IsRetriedByApi);
		}

		[TestMethod]
		public void ClaimsToSend_TheReason() {
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(new List<ClearinghouseDelivery> { Make(4,"Waiting"),Make(5,"",false) },x => new Dictionary<long,string>(),
				x => new Dictionary<long,string>());
			string Reason(HeldClaimRow heldClaimRow) {
				return OpenPmsApiClaimsToSend.GetReasonText(heldClaimRow.FailureClass,heldClaimRow.WaitingFor,heldClaimRow.Reason,x => x,
					OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(heldClaimRow.ListParts,x => x));
			}
			Assert.AreEqual("This claim may already be with the payer. Don't send it again. It is being looked for on the payer's site. The next look is "+DueText+". The site stopped answering",
				Reason(listRows[0]));
			Assert.IsFalse(Reason(listRows[1]).Contains("already"));
		}
		#endregion What is said

		#region Before it goes again
		[TestMethod]
		public void EditClaim_AsksBeforeItGoes_WithNoAsTheDefault() {
			foreach(string check in new[] { "Waiting","NotFound","Unavailable","" }) {
				ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(Make(6,check));
				ClaimResendQuestion? claimResendQuestion=OpenPmsApiClaimDelivery.GetResendQuestion(claimDeliveryState);
				Assert.IsNotNull(claimResendQuestion,check);
				Assert.IsTrue(claimResendQuestion!.IsWarning);
				string text=OpenPmsApiClaimDelivery.GetQuestionText(claimResendQuestion,x => x);
				StringAssert.StartsWith(text,"This claim may already be with the payer.");
				StringAssert.EndsWith(text,"Sent again, it could reach the payer twice. Go on anyway?");
				foreach(string question in new[] { OpenPmsApiClaimDelivery.GetSendAgainQuestion(claimDeliveryState,x => x),OpenPmsApiClaimDelivery.GetSendNowQuestion(claimDeliveryState,x => x) }) {
					StringAssert.StartsWith(question,"This claim may already be with the payer.");
					Assert.IsFalse(question.Contains("If the claim is on the payer's site"),"That it is not there would be no reason to send it.");
				}
			}
			Assert.IsNull(OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(Make(6,"",false))),"The payer does not have it: as before.");
		}

		private static Etrans Sent(long claimNum,long clearinghouseNum=5,EtransType etransType=EtransType.ClaimSent) {
			return new Etrans { EtransNum=claimNum,ClaimNum=claimNum,Etype=etransType,ClearingHouseNum=clearinghouseNum,DateTimeTrans=new DateTime(2026,12,20) };
		}

		private static EclaimsCommBridge? GetCommBridge(long clearinghouseNum) {
			return clearinghouseNum==5 ? EclaimsCommBridge.OpenPmsApi : EclaimsCommBridge.ClaimConnect;
		}

		///<summary>The claims of a batch, a print or a mailing: a few are read one by one, many by the API's list of failed deliveries.</summary>
		[TestMethod]
		[DataRow(0)]
		[DataRow(20)]
		public void TheClaimsToWarnOf_AreFound_InASmallAndALargeBatch(int countOthers) {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			fakeApiServer.Clearinghouse=fakeClearinghouseApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
			List<Etrans> listHistory=new List<Etrans>();
			void Add(ClearinghouseDelivery clearinghouseDelivery,long claimNum,long clearinghouseNum=5) {
				clearinghouseDelivery.ClaimNum=claimNum;
				fakeClearinghouseApi.ListDeliveries.Add(clearinghouseDelivery);
				listHistory.Add(Sent(claimNum,clearinghouseNum));
			}
			Add(Make(101,"Waiting"),1);
			Add(Make(102,"NotFound"),2);
			Add(Make(103,"",false),3);//the payer refused it
			Add(FakeClearinghouseApi.MakeDelivery(104,"Confirmed"),4);
			Add(Make(105,"Waiting"),5,clearinghouseNum:6);//sent through another clearinghouse since
			for(int i=0;i<countOthers;i++) {
				Add(FakeClearinghouseApi.MakeDelivery(200+i,"Confirmed"),20+i);
			}
			List<(long claimNum,ClaimDeliveryState claimDeliveryState)> listWarned=OpenPmsApiClaimDelivery.ReadWarned(clearinghouseApiClient,listHistory,GetCommBridge,out string message);
			Assert.AreEqual("",message);
			CollectionAssert.AreEquivalent(new[] { 1L,2L },listWarned.Select(x => x.claimNum).ToList());
			string question=OpenPmsApiClaimDelivery.GetWarnedQuestion(listWarned,message,x => "Sample, Claim "+x,x => x);
			StringAssert.StartsWith(question,"The payer may already have these claims. Sent again, they could reach the payer twice:");
			StringAssert.Contains(question,"Sample, Claim 1: This claim may already be with the payer. Don't send it again.");
			StringAssert.Contains(question,"Sample, Claim 2: This claim may already be with the payer. Not found on the payer's site in 3 days.");
			StringAssert.EndsWith(question,"Ask the payer first. Send or print them anyway?");
			//Claims that never went through the API ask nothing of it.
			fakeApiServer.ClearRequests();
			Assert.AreEqual(0,OpenPmsApiClaimDelivery.ReadWarned(clearinghouseApiClient,new List<Etrans> { Sent(9,6),Sent(10,0,EtransType.ClaimPrinted) },GetCommBridge,out message).Count);
			Assert.AreEqual(0,fakeApiServer.GetRequests().Count);
			Assert.AreEqual("",OpenPmsApiClaimDelivery.GetWarnedQuestion(new List<(long,ClaimDeliveryState)>(),"",x => "",x => x));
			//The API away: it is said, not passed over.
			fakeApiServer.Dispose();
			OpenPmsApiClaimDelivery.ReadWarned(clearinghouseApiClient,listHistory,GetCommBridge,out message);
			Assert.AreNotEqual("",message);
			StringAssert.StartsWith(OpenPmsApiClaimDelivery.GetWarnedQuestion(new List<(long,ClaimDeliveryState)>(),message,x => "",x => x),"It could not be checked whether the payer already has");
		}
		#endregion Before it goes again

		#region The API's own lock on a batch
		///<summary>A batch of three claims with the program's own 837: two of them may be with the payer. No: nothing goes, nothing more is said, and the two are known. Yes: the same batch
		///with those deliveries, under a key of its own.</summary>
		[TestMethod]
		public void ABatch_RefusedByTheApi_GoesOnlyWhenAPersonSaysYes() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			fakeApiServer.Clearinghouse=fakeClearinghouseApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=3,HqClearinghouseNum=3,CommBridge=EclaimsCommBridge.OpenPmsApi };
			string x837=FakeClearinghouseApi.MakeInterchange("HC","837",11);
			fakeClearinghouseApi.ListMayBeWithPayer.Add(new ProblemMayBeWithPayerItem { DeliveryNum=41,ClaimNum=1,ClaimIdentifier="EX1",LookedForUntil=_dateTimeDue });
			fakeClearinghouseApi.ListMayBeWithPayer.Add(new ProblemMayBeWithPayerItem { DeliveryNum=42,ClaimNum=null,ClaimIdentifier="EX2" });
			List<ClaimSendQueueItem> listClaimSendQueueItems=new long[] { 1,2,3 }.Select(x => new ClaimSendQueueItem { ClaimNum=x,PatName="Sample, Claim "+x,Carrier="Example Mutual",
				DateService=new DateTime(2026,12,20) }).ToList();
			List<string> listAsked=new List<string>();
			bool isYes=false;
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			bool Send(out string error) => OpenPmsApiClearinghouse.SendBatch(clearinghouseApiClient,clearinghouse,11,x837,out string _,out error,x => { },
				x => OpenPmsApiClearinghouse.IsSentAnyway(x,listClaimSendQueueItems,claimLaunchReport,y => y));
			//Nobody to ask: the API's reason.
			Assert.IsFalse(Send(out string error));
			Assert.AreEqual("Claims of this batch may be with the payer.",error);
			Assert.IsTrue(claimLaunchReport.IsSentBefore,"Not \"the clearinghouse did not take it\".");
			//No.
			claimLaunchReport.FuncAskWarning=x => { listAsked.Add(x); return isYes; };
			claimLaunchReport.TextOthers="The others stay.";
			Assert.IsFalse(Send(out error));
			Assert.AreEqual("",error);
			CollectionAssert.AreEqual(new List<long> { 1 },claimLaunchReport.ListClaimNumsNotConfirmed);
			Assert.AreEqual(0,fakeClearinghouseApi.ListBatches.Count);
			Assert.AreEqual("The payer may already have these claims. Sent again, they could reach the payer twice:\r\n\r\nSample, Claim 1, "+new DateTime(2026,12,20).ToShortDateString()
				+", Example Mutual (being looked for on the payer's site until "+DueText+")\r\nEX2\r\n\r\nAsk the payer first. Send or print them anyway? "
				+"The others stay.",listAsked.Single());
			//Yes.
			isYes=true;
			fakeApiServer.ClearRequests();
			Assert.IsTrue(Send(out error),error);
			List<RecordedRequest> listRequests=fakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1/clearinghouse/batches",StringComparison.Ordinal)).ToList();
			Assert.AreEqual(2,listRequests.Count);
			Assert.IsFalse(listRequests[0].PathAndQuery.Contains("SendAnyway"));
			StringAssert.EndsWith(Uri.UnescapeDataString(listRequests[1].PathAndQuery),"?SendAnyway=41,42");
			Assert.AreEqual(listRequests[0].Body,listRequests[1].Body,"The same batch.");
			Assert.AreNotEqual(listRequests[0].GetHeader("Idempotency-Key"),listRequests[1].GetHeader("Idempotency-Key"));
			//Confirmed a moment ago: not asked twice, but for a claim the API knows only by its number.
			listAsked.Clear();
			isYes=false;
			claimLaunchReport.ListClaimNumsConfirmed.Add(1);
			Assert.IsFalse(Send(out error));
			Assert.AreEqual(1,listAsked.Count);
			fakeClearinghouseApi.ListMayBeWithPayer.RemoveAt(1);
			Assert.IsTrue(Send(out error),error);
			Assert.AreEqual(1,listAsked.Count);
		}

		///<summary>Named and refused all the same: not asked for ever.</summary>
		[TestMethod]
		public void ABatch_StillRefusedAfterYes_IsARefusal() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fakeClearinghouseApi=new FakeClearinghouseApi();
			fakeApiServer.Clearinghouse=fakeClearinghouseApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			fakeClearinghouseApi.BatchProblemCode="may_be_with_payer";//names no delivery
			int countAsked=0;
			Assert.IsFalse(OpenPmsApiClearinghouse.SendBatch(new ClearinghouseApiClient(() => apiSession),new Clearinghouse { HqClearinghouseNum=3,CommBridge=EclaimsCommBridge.OpenPmsApi },11,
				FakeClearinghouseApi.MakeInterchange("HC","837",11),out string _,out string error,x => { },x => { countAsked++; return true; }));
			Assert.AreEqual(0,countAsked);
			Assert.AreNotEqual("",error);
		}
		#endregion The API's own lock on a batch

		///<summary>A question of the API that this version of the program does not know is no place for Enter.</summary>
		[TestMethod]
		public void QuestionsOfTheApi_TheirDefaultButton() {
			ApiQuestion Question(string code) => new ApiQuestion(code,"Synthetic?",new List<(string,string)> { ("Yes","Yes"),("No","No") });
			foreach(string code in QuestionDefaults.CodesNo) {
				Assert.IsTrue(ApiClaims.IsQuestionDefaultNo(Question(code)),code+": No in every program.");
			}
			foreach(string code in new[] { ApiClaims.CodeMayBeWithPayer,"something_new","","Zero_fee_procedures" }) {
				Assert.IsTrue(ApiClaims.IsQuestionDefaultNo(Question(code)),code);
			}
			foreach(string code in new[] { "zero_fee_procedures","zero_fee_procedures_secondary","zero_fee_procedures_tertiary","zero_fee_procedures_medical","zero_fee_procedures_other","era_eob_totals","medical_eob.41","medical_eob_files.41" }) {
				Assert.IsFalse(ApiClaims.IsQuestionDefaultNo(Question(code)),code+": as the program's own window asks it.");
			}
		}
	}
}
