// The windows that save one row whole (StoredRowCheck): what somebody else, or the server, changed since the window read the row is not written over; and what the window did itself is no reason to refuse. On the
// fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StoredRowCheckTests {
		private static readonly DateTime _dateTimeRead=new DateTime(2026,12,16,9,30,0);
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private ClaimProc _claimProcStored=null!;
		private ClaimPayment _claimPaymentStored=null!;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_claimProcStored=new ClaimProc { ClaimProcNum=702,Status="NotReceived",InsPayAmt=0,WriteOff=20,DedApplied=0,FeeBilled=1000,InsPayEst=500,Remarks="",ProcDate=new DateOnly(2026,12,1),SecDateTEdit=ToTime(0) };
			_claimPaymentStored=new ClaimPayment { ClaimPaymentNum=90,CheckAmt=800,CheckNum="1001",CheckDate=new DateOnly(2026,12,16),CarrierName="Example Dental",Note="",DepositNum=0,SecDateTEdit=ToTime(0) };
			Fake.Answer("getClaimProc",call => FakeClaimsApi.Json(200,_claimProcStored,"\"3\""));
			Fake.Answer("saveClaimProc",call => {
				_claimProcStored.InsPayAmt=(decimal)call.BodyJson!["InsPayAmt"]!;
				_claimProcStored.Status=(string)call.BodyJson["Status"]!;
				_claimProcStored.InsPayEst=510;//the server's own work
				_claimProcStored.SecDateTEdit=ToTime(60);
				return FakeClaimsApi.Json(200,_claimProcStored);
			});
			Fake.Answer("updateClaimProc",call => FakeClaimsApi.Json(200,_claimProcStored));
			Fake.Answer("getClaimPayment",call => FakeClaimsApi.Json(200,_claimPaymentStored,"\"6\""));
			Fake.Answer("updateClaimPayment",call => {
				_claimPaymentStored.CheckAmt=(decimal)call.BodyJson!["CheckAmt"]!;
				_claimPaymentStored.CarrierName=((string)call.BodyJson["CarrierName"]!).Trim();
				_claimPaymentStored.SecDateTEdit=ToTime(60);
				return FakeClaimsApi.Json(200,_claimPaymentStored);
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static DateTimeOffset? ToTime(int seconds) => PracticeClock.ToApiOrByThisComputer(_dateTimeRead.AddSeconds(seconds));

		private static B.ClaimProc ReadRow() {
			return new B.ClaimProc { ClaimProcNum=702,Status=B.ClaimProcStatus.NotReceived,WriteOff=20,FeeBilled=1000,InsPayEst=500,Remarks="",ProcDate=new DateTime(2026,12,1),SecDateTEdit=_dateTimeRead };
		}

		private static B.ClaimPayment ReadPayment() {
			return new B.ClaimPayment { ClaimPaymentNum=90,CheckAmt=800,CheckNum="1001",CheckDate=new DateTime(2026,12,16),CarrierName="Example Dental",Note="",SecDateTEdit=_dateTimeRead };
		}

		private int Count(string operationId) => Fake.Calls.Count(x => x.OperationId==operationId);

		#region Edit Claim Procedure
		[TestMethod]
		public void ClaimProcedure_ItsPaymentArrivedMeanwhile_IsRefused_WithWhatIsThere() {
			_claimProcStored.Status="Received";
			_claimProcStored.InsPayAmt=500;
			_claimProcStored.SecDateTEdit=ToTime(30);
			B.ClaimProc claimProc=ReadRow();
			claimProc.Remarks="Typed";
			for(int i=0;i<2;i++) {
				Assert.IsFalse(B.ClaimsEditRouted.SaveClaimProc(claimProc,ReadRow(),out string errorText,out bool isChangedElsewhere));
				Assert.IsTrue(isChangedElsewhere);
				StringAssert.Contains(errorText,"Insurance Paid: now 500, in this window 0");
				StringAssert.Contains(errorText,"What you typed is still in the window.");
				Assert.IsFalse(errorText.Contains("Remarks",StringComparison.Ordinal),"Nobody else changed them.");
			}
			Assert.AreEqual(0,Count("saveClaimProc"));
		}

		///<summary>What the window works out for its own drawing, a row that was saved again as it was, the window's own save, and an answer that was lost.</summary>
		[TestMethod]
		public void ClaimProcedure_TheWindowsOwnWork_IsNoReasonToRefuse() {
			B.ClaimProc claimProcRead=ReadRow();
			claimProcRead.InsPayEst=480;//worked out anew by Procedure Info, and not stored
			B.ClaimProc claimProc=claimProcRead.Copy();
			claimProc.InsPayAmt=300;
			claimProc.Status=B.ClaimProcStatus.Received;
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(claimProc,claimProcRead,out string errorText,out _),errorText);
			//opened again by a window that has not read it: the server's own work of the save is no somebody else's
			claimProcRead=claimProc.Copy();
			claimProc.Remarks="Later";
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(claimProc,claimProcRead,out errorText,out _),errorText);
			//touched elsewhere without a change
			claimProcRead=claimProc.Copy();
			claimProcRead.InsPayEst=510;
			claimProc.InsPayEst=510;
			_claimProcStored.SecDateTEdit=ToTime(120);
			_claimProcStored.Remarks="Later";
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(claimProc,claimProcRead,out errorText,out _),errorText);
			//saved, and only the answer was lost: pressed again, it is stored as it is typed
			claimProcRead=claimProc.Copy();
			claimProc.InsPayAmt=350;
			_claimProcStored.InsPayAmt=350;
			_claimProcStored.SecDateTEdit=ToTime(180);
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(claimProc,claimProcRead,out errorText,out _),errorText);
			Assert.AreEqual(4,Count("saveClaimProc"));
		}

		///<summary>Delete of a row that was paid since the window was opened took the payment with it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ClaimProcedure_PaidMeanwhile_IsNotDeleted(bool isPaid) {
			Fake.AnswerJson("deleteClaimProc",new ApiEmpty());
			_claimProcStored.InsPayAmt=isPaid ? 500 : 0;
			_claimProcStored.Status=isPaid ? "Received" : "NotReceived";
			_claimProcStored.InsPayEst=480;//an estimate that changed is no payment
			_claimProcStored.SecDateTEdit=ToTime(30);
			Assert.AreEqual(!isPaid,B.ClaimsEditRouted.DeleteClaimProc(ReadRow(),out string errorText,ApiClaims.ContextClaimProcWindow,claimProcRead:ReadRow()),errorText);
			Assert.AreEqual(isPaid ? 0 : 1,Count("deleteClaimProc"));
			Assert.AreEqual(isPaid,errorText.StartsWith("This procedure of the claim was changed after this window read it, so nothing was deleted.",StringComparison.Ordinal),errorText);
		}
		#endregion Edit Claim Procedure

		#region Edit Insurance Payment
		[TestMethod]
		public void InsurancePayment_ChangedMeanwhile_IsRefused() {
			_claimPaymentStored.CheckAmt=900;
			_claimPaymentStored.DepositNum=22;
			_claimPaymentStored.SecDateTEdit=ToTime(30);
			B.ClaimPayment claimPayment=ReadPayment();
			claimPayment.Note="Typed";
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Update(claimPayment,claimPaymentRead:ReadPayment()));
			StringAssert.StartsWith(applicationException.Message,"This insurance payment was changed after this window read it, so nothing was saved.");
			StringAssert.Contains(applicationException.Message,"Amount: now 900, in this window 800");
			Assert.IsInstanceOfType<ApiPreconditionFailedException>(applicationException.InnerException);
			Assert.AreEqual(0,Count("updateClaimPayment"));
		}

		[TestMethod]
		public void InsurancePayment_TheWindowsOwnSaves_Go() {
			B.ClaimPayment claimPaymentRead=ReadPayment();
			B.ClaimPayment claimPayment=claimPaymentRead.Copy();
			claimPayment.CheckAmt=850;
			claimPayment.CarrierName="Example Dental ";//stored without the blank
			B.ClaimPaymentsRouted.Update(claimPayment,claimPaymentRead:claimPaymentRead);
			//opened again on what the first save left in memory
			claimPaymentRead=claimPayment.Copy();
			claimPayment.CheckAmt=860;
			B.ClaimPaymentsRouted.Update(claimPayment,claimPaymentRead:claimPaymentRead);
			Assert.AreEqual(860m,_claimPaymentStored.CheckAmt);
			Assert.AreEqual(2,Count("updateClaimPayment"));
		}
		#endregion Edit Insurance Payment

		#region The small ones
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void InsuranceAdjustment_ChangedMeanwhile_IsRefused(bool isChanged) {
			_claimProcStored.InsPayAmt=isChanged ? 120 : 100;
			_claimProcStored.SecDateTEdit=ToTime(30);
			B.ClaimProc claimProcRead=new B.ClaimProc { ClaimProcNum=702,InsPayAmt=100,ProcDate=new DateTime(2026,12,1),SecDateTEdit=_dateTimeRead };
			B.ClaimProc claimProc=claimProcRead.Copy();
			claimProc.DedApplied=50;
			Assert.AreEqual(!isChanged,B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,isNew:false,out string errorText,claimProcRead));
			Assert.AreEqual(isChanged,errorText.StartsWith("This insurance adjustment was changed after this window read it",StringComparison.Ordinal),errorText);
			Assert.AreEqual(isChanged ? 0 : 1,Count("updateClaimProc"));
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ClaimTrackingEntry_ChangedMeanwhile_IsRefused(bool isChanged) {
			Fake.AnswerJson("getClaimTracking",new ClaimTracking { ClaimTrackingNum=5,Note=isChanged ? "Somebody else's" : "Called",TrackingDefNum=20,TrackingErrorDefNum=0 },"\"2\"");
			Fake.AnswerJson("updateClaimTracking",new ClaimTracking { ClaimTrackingNum=5 });
			B.ClaimTracking claimTracking=new B.ClaimTracking { ClaimTrackingNum=5,Note="Called",TrackingDefNum=20 };
			void Save() => B.ClaimsEditRouted.UpdateClaimTracking(claimTracking,"Called twice",20,0,7);
			if(isChanged) {
				StringAssert.Contains(Assert.ThrowsExactly<ApiPreconditionFailedException>(Save).Message,"Note: now Somebody else's, in this window Called twice");
				Assert.AreEqual("Called",claimTracking.Note);
			}
			else {
				Save();
			}
			Assert.AreEqual(isChanged ? 0 : 1,Count("updateClaimTracking"));
		}
		#endregion The small ones
	}
}
