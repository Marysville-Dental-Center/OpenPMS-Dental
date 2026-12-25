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
			string expected="This claim may already be with the payer. Don't send it again. It is being looked for on the payer's site. The next look is "+DueText+".";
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
				Assert.AreEqual("Failed: This claim may already be with the payer. Not found on the payer's site in 3 days. Look on the site or call the payer before you send it again. "
					+"The site stopped answering",OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x));
				Assert.AreEqual("Failed: check with the payer before resending",Account("Sent",clearinghouseDelivery));
				Assert.AreEqual("Waiting to Send (check with the payer first)",Account("Waiting to Send",clearinghouseDelivery));
				ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(clearinghouseDelivery,null)!;
				Assert.IsTrue(claimRetry.IsWarning,"No is Retry's default.");
				string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
				Assert.IsFalse(question.Contains(OpenPmsApiClaimsToSend.MessageRetryNotWithPayer) || question.Contains("does not have"),question);
				StringAssert.Contains(question,"Not found on the payer's site in 3 days. Look on the site or call the payer before you send it again.");
			}
			ClearinghouseDelivery deliveryNoDays=Make(2,"NotFound");
			deliveryNoDays.Parts[0].DateTimeSent=null;
			StringAssert.Contains(OpenPmsApiClaimsToSend.GetMayBeWithPayerMessage(deliveryNoDays.Parts,x => x),"Not found on the payer's site. Look on the site");
		}

		[TestMethod]
		public void NobodyCouldLook_OrTheApiDoesNotSay() {
			foreach(ClearinghouseDelivery clearinghouseDelivery in new[] { Make(3,"Unavailable"),Make(3,"Unavailable",false),Make(3,""),Make(3,"",null) }) {
				Assert.AreEqual("This claim may already be with the payer. Look on the site or call the payer before you send it again.",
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
			StringAssert.EndsWith(question,"Look on the payer's site or call the payer first. Send or print them anyway?");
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

		///<summary>A question of the API that this version of the program does not know is no place for Enter.</summary>
		[TestMethod]
		public void QuestionsOfTheApi_TheirDefaultButton() {
			ApiQuestion Question(string code) => new ApiQuestion(code,"Synthetic?",new List<(string,string)> { ("Yes","Yes"),("No","No") });
			foreach(string code in new[] { ApiClaims.CodeMayBeWithPayer,"something_new","","Zero_fee_procedures" }) {
				Assert.IsTrue(ApiClaims.IsQuestionDefaultNo(Question(code)),code);
			}
			foreach(string code in new[] { "zero_fee_procedures","era_eob_totals","medical_eob.41","medical_eob_files.41" }) {
				Assert.IsFalse(ApiClaims.IsQuestionDefaultNo(Question(code)),code+": as the program's own window asks it.");
			}
		}
	}
}
