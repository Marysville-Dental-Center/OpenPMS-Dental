// CH-RETRY (docs/specs/clearinghouse-followups.md, section 10): a claim retried from Claims to Send ends up Sent, as the send path leaves it
// (OpenPmsApiClaimsToSend.MarkRetriedClaimSent, Etranss.SetClaimSentOrPrinted's rule). A Retry or Retry by Fax the API took marks it S with
// DateSent the server's date and DateSentOrig kept, writes one ClaimSend security log and makes no etrans; a Received or HoldForInProcess claim, a
// retry by mail and a retry the API did not take leave the claim as it was. Synthetic claims on the scratch database only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace M2CLAIMFORMTests {
	[TestClass]
	public class ClaimRetrySentDbTests {
		private const long USER_NUM=7;
		private const long DELIVERY_NUM=5005;
		private static readonly DateTime _dateSentBefore=new DateTime(2026,11,2);

		[TestInitialize]
		public void TestInitialize() {
			ClaimFormDb.Begin();
			ClaimFormDb.RefreshCaches();
		}

		///<summary>A synthetic claim with the given status and dates.</summary>
		private static Claim MakeClaim(string claimStatus,DateTime dateSent,DateTime dateSentOrig) {
			Dc217PrintDbTests.SyntheticClaim syntheticClaim=Dc217PrintDbTests.SyntheticClaim.Create("P",1);
			Claim claim=Claims.GetClaim(syntheticClaim.ClaimNum);
			claim.ClaimStatus=claimStatus;
			claim.DateSent=dateSent;
			claim.DateSentOrig=dateSentOrig;
			OpenPmsDentalBusiness.Crud.ClaimCrud.Update(claim);
			return Claims.GetClaim(claim.ClaimNum);
		}

		///<summary>A retry as GetRetry reads it: channel null (Retry), ChannelMail or ChannelFax, of a part that failed on channelFailed.</summary>
		private static ClaimRetry MakeRetry(string? channel,string channelFailed="Electronic") {
			return new ClaimRetry { DeliveryNum=DELIVERY_NUM,Channel=channel,ChannelFailed=channelFailed,
				ChannelSent=channel==null || channel==channelFailed ? null : channel,Attempts=1,Key="opms-dlv5005-retry-"+(channel??channelFailed)+"-1" };
		}

		private static List<SecurityLog> GetClaimSendLogs(Claim claim) {
			return new List<SecurityLog>(SecurityLogs.Refresh(claim.PatNum,new List<EnumPermType> { EnumPermType.ClaimSend },claim.ClaimNum));
		}

		private static string CountEtrans(long claimNum) {
			return DataCore.GetScalar("SELECT COUNT(*) FROM etrans WHERE ClaimNum="+POut.Long(claimNum));
		}

		///<summary>Asserts the claim is Sent, dated the server's day, with dateSentOrig, and one ClaimSend log with logText under USER_NUM.</summary>
		private static void AssertSentToday(Claim claimBefore,DateTime dateSentOrig,string logText) {
			Claim claim=Claims.GetClaim(claimBefore.ClaimNum);
			Assert.AreEqual("S",claim.ClaimStatus);
			Assert.AreEqual(MiscData.GetNowDateTime().Date,claim.DateSent.Date,"DateSent is the retry day, the server's date.");
			Assert.AreEqual(dateSentOrig,claim.DateSentOrig.Date,"DateSentOrig is kept when set, set when it was not.");
			List<SecurityLog> listSecurityLogs=GetClaimSendLogs(claim);
			Assert.AreEqual(1,listSecurityLogs.Count,"One ClaimSend log for the claim.");
			Assert.AreEqual(logText,listSecurityLogs[0].LogText);
			Assert.AreEqual(USER_NUM,listSecurityLogs[0].UserNum);
			Assert.AreEqual("0",CountEtrans(claim.ClaimNum),"The retry sends the same batch again: no new etrans.");
		}

		private static void AssertUnchanged(Claim claimBefore) {
			Claim claim=Claims.GetClaim(claimBefore.ClaimNum);
			Assert.AreEqual(claimBefore.ClaimStatus,claim.ClaimStatus);
			Assert.AreEqual(claimBefore.DateSent,claim.DateSent);
			Assert.AreEqual(claimBefore.DateSentOrig,claim.DateSentOrig);
			Assert.AreEqual(0,GetClaimSendLogs(claim).Count,"No ClaimSend log.");
			Assert.AreEqual("0",CountEtrans(claim.ClaimNum));
		}

		[TestMethod]
		public void SentThenUnsent_Retry_IsSentToday_DateSentOrigKept() {
			Claim claim=MakeClaim("U",_dateSentBefore,_dateSentBefore);
			Assert.IsTrue(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(null),USER_NUM));
			AssertSentToday(claim,_dateSentBefore,OpenPmsApiClaimsToSend.LogRetried);
		}

		[TestMethod]
		public void WaitingToSend_Retry_IsSentToday_DateSentOrigSet() {
			Claim claim=MakeClaim("W",DateTime.MinValue,DateTime.MinValue);
			Assert.IsTrue(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(null),USER_NUM));
			AssertSentToday(claim,MiscData.GetNowDateTime().Date,OpenPmsApiClaimsToSend.LogRetried);
		}

		[TestMethod]
		public void Unsent_RetryByFax_IsSentToday_LogSaysFax() {
			Claim claim=MakeClaim("U",_dateSentBefore,_dateSentBefore);
			Assert.IsTrue(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(ClearinghouseApiClient.ChannelFax),USER_NUM));
			AssertSentToday(claim,_dateSentBefore,OpenPmsApiClaimsToSend.LogRetriedByFax);
		}

		[TestMethod]
		public void AlreadySent_Retry_IsDatedAgain() {
			Claim claim=MakeClaim("S",_dateSentBefore,_dateSentBefore);
			Assert.IsTrue(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(null),USER_NUM));
			AssertSentToday(claim,_dateSentBefore,OpenPmsApiClaimsToSend.LogRetried);
		}

		[TestMethod]
		public void Received_And_HoldForInProcess_AreLeftAsTheyAre() {
			//Received (R) and Hold for In Process (I), as the send path skips them; Hold Until Pri Received (H) is marked Sent there, and here.
			foreach(string claimStatus in new[] { "R","I" }) {
				Claim claim=MakeClaim(claimStatus,_dateSentBefore,_dateSentBefore);
				Assert.IsFalse(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(null),USER_NUM),claimStatus);
				AssertUnchanged(claim);
			}
		}

		[TestMethod]
		public void RetryByMail_IsLeftToItsPrint() {
			Claim claim=MakeClaim("U",_dateSentBefore,_dateSentBefore);
			Assert.IsFalse(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(ClearinghouseApiClient.ChannelMail),USER_NUM));
			AssertUnchanged(claim);
			//Retry of a part that failed by mail goes by mail too.
			Assert.IsFalse(OpenPmsApiClaimsToSend.MarkRetriedClaimSent(claim.ClaimNum,MakeRetry(null,ClearinghouseApiClient.ChannelMail),USER_NUM));
			AssertUnchanged(claim);
		}

		[TestMethod]
		public void RetryTheApiDidNotTake_LeavesTheClaim() {
			Claim claim=MakeClaim("U",_dateSentBefore,_dateSentBefore);
			//An API that does not take the retry: Retry is false (the 409 and 422 refusals take the same path; ClaimRetryApiTests).
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(
				() => throw new ClearinghouseApiNotServedException(ClearinghouseApiClient.MessageNotServedRetry));
			bool isRetried=OpenPmsApiClaimsToSend.RetryAndMarkSent(clearinghouseApiClient,MakeRetry(null),claim.ClaimNum,USER_NUM,out string message);
			Assert.IsFalse(isRetried);
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedRetry,message);
			AssertUnchanged(claim);
		}
	}
}
