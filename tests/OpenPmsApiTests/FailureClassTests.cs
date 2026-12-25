// CH-AUTO-5 (docs/specs/clearinghouse-automation-program.md, part G): Claims to Send's Reason and Retry's "Why it failed" say what kind of
// failure a part had and what it waits for, in the program's words, before the API's reason. Fictional deliveries only; no database, no server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApiTests {
	[TestClass]
	public class FailureClassTests {
		private static ClearinghouseDelivery MakeDelivery(string state,string? failureClass,string? waitingFor,string? failReason) {
			ClearinghouseDelivery clearinghouseDelivery=new ClearinghouseDelivery { DeliveryNum=41,BatchNum=7,ClaimIdentifier="EX1041",ClaimNum=1041,
				PatNum=2041,PayerNum=3,State=state };
			clearinghouseDelivery.Parts.Add(new ClearinghouseDeliveryPart { PartNum=1,Channel="Electronic",State=state,Contents=new List<string> { "Claim" },
				Attempts=1,FailReason=failReason,FailureClass=failureClass,WaitingFor=waitingFor,MayBeWithPayer=false });
			return clearinghouseDelivery;
		}

		[TestMethod]
		public void ReasonText_EveryClassAndWait_ThenTheApisReason_OnlyTheProgramsWordsTranslated() {
			string Translate(string x) => "["+x+"]";
			Assert.AreEqual("["+OpenPmsApiClaimsToSend.MessageClassSiteDown+"] ["+OpenPmsApiClaimsToSend.MessageWaitingSite+"] The site answered 503.",
				OpenPmsApiClaimsToSend.GetReasonText("SiteDown","Site","The site answered 503.",Translate));
			Assert.AreEqual("["+OpenPmsApiClaimsToSend.MessageClassPayerRefused+"] The payer's site refused the subscriber ID.",
				OpenPmsApiClaimsToSend.GetReasonText("PayerRefused",null,"The payer's site refused the subscriber ID.",Translate));
			foreach(string failureClass in new[] { "SiteDown","WorkflowFault","WorkerFault","Undecided","NeedsPerson","PayerRefused","MayBeWithPayer" }) {
				Assert.AreNotEqual("",OpenPmsApiClaimsToSend.GetFailureClassMessage(failureClass),failureClass);
			}
			foreach(string waitingFor in new[] { "Site","WorkflowFix","WorkerRestart","Attachments" }) {
				Assert.AreNotEqual("",OpenPmsApiClaimsToSend.GetWaitingForMessage(waitingFor),waitingFor);
			}
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetWaitingForMessage("RecentClaimsCheck"),"It does not go again: GetMayBeWithPayerMessage says so.");
		}

		[TestMethod]
		public void ReasonText_UnknownOrMissingValues_LeftOut_AsBefore() {
			Assert.AreEqual("The site did not answer.",OpenPmsApiClaimsToSend.GetReasonText(null,null,"The site did not answer.",x => x),
				"A failure recorded before the field existed reads as before.");
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetReasonText("SomethingNew","Person","",x => x),"An unknown class and Person say nothing.");
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetFailureClassMessage("sitedown"),"Compared exactly.");
		}

		[TestMethod]
		public void Rows_TheFailedPartsClassAndWait_AHeldOneWaitingForAttachments() {
			List<ClearinghouseDelivery> listDeliveries=new List<ClearinghouseDelivery> {
				MakeDelivery("Failed","SiteDown","Site","The site answered 503."),
				MakeDelivery("Held",null,"Attachments",null),
				MakeDelivery("Held",null,"Person",null),
			};
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(listDeliveries,x => new Dictionary<long,string>(),x => new Dictionary<long,string>());
			Assert.AreEqual("SiteDown",listRows[0].FailureClass);
			Assert.AreEqual("Site",listRows[0].WaitingFor);
			Assert.AreEqual("The site answered 503.",listRows[0].Reason,"Reason stays the API's.");
			Assert.AreEqual("Attachments",listRows[1].WaitingFor);
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageWaitingAttachments,
				OpenPmsApiClaimsToSend.GetReasonText(listRows[1].FailureClass,listRows[1].WaitingFor,listRows[1].Reason,x => x));
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetReasonText(listRows[2].FailureClass,listRows[2].WaitingFor,listRows[2].Reason,x => x),
				"Held for a person: its state says so.");
		}

		[TestMethod]
		public void RetryQuestion_WhyItFailed_TheClassFirst() {
			ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(MakeDelivery("Failed","WorkflowFault","WorkflowFix","The step's page did not come."),null)!;
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
			StringAssert.Contains(question,OpenPmsApiClaimsToSend.MessageRetryWhy+" "+OpenPmsApiClaimsToSend.MessageClassWorkflowFault+" "
				+OpenPmsApiClaimsToSend.MessageWaitingWorkflowFix+" The step's page did not come.");
			ClaimRetry claimRetryNone=OpenPmsApiClaimsToSend.GetRetry(MakeDelivery("Failed",null,null,null),null)!;
			StringAssert.Contains(OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetryNone,x => x),OpenPmsApiClaimsToSend.MessageRetryNoReason);
		}
	}
}
