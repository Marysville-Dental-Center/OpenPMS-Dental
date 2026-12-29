// CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, sections 4.5 to 4.7): the claims area's batch writers with the area served by the OpenPMS
// API: Outstanding Insurance's zero out, assignment and custom tracking, Ins Pay Fix and the ERAs' Acknowledge each send one operation for the
// whole selection to the fake API (FakeClaimsApi), and read back what the window shows; with the area not served, the API is never called. No
// database exists in this suite: the read-back goes through ClaimsAreaRouted's test hook. Synthetic data only.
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
	public class ClaimsBatchApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private List<B.ClaimTracking> _listClaimTrackingsDb=null!;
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
			_listClaimTrackingsDb=new List<B.ClaimTracking>();
			B.ClaimsAreaRouted.FuncReadTrackingsOverride=(claimTrackingType,claimNum) => _listClaimTrackingsDb
				.Where(x => x.TrackingType==claimTrackingType && x.ClaimNum==claimNum).Select(x => x.Copy()).ToList();
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsAreaRouted.FuncReadTrackingsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static long[] Nums(JsonNode? jsonNode) {
			return jsonNode!.AsArray().Select(x => (long)x!).ToArray();
		}

		[TestMethod]
		public void ZeroClaims_Served_OneZeroOutForTheSelection() {
			Fake.AnswerJson("zeroOutClaims",new { });
			B.RpOutstandingIns.ZeroClaims(new List<B.Claim> { new B.Claim { ClaimNum=21 },null!,new B.Claim { ClaimNum=22 },new B.Claim { ClaimNum=21 } });
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("zeroOutClaims",call.OperationId);
			CollectionAssert.AreEqual(new long[] { 21,22 },Nums(call.BodyJson!["ClaimNums"]));
		}

		[TestMethod]
		public void ZeroClaims_Preauth422_ComesBackAsApiException() {
			Fake.AnswerProblem("zeroOutClaims",422,"preauth","Pre-authorizations cannot be zeroed out.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => B.RpOutstandingIns.ZeroClaims(new List<B.Claim> { new B.Claim { ClaimNum=21 } }));
			Assert.AreEqual("preauth",ex.Code);
		}

		[TestMethod]
		public void Assign_Served_OneAssignThenTheClaimUserEntriesReadBack() {
			Fake.AnswerJson("assignClaimTrackings",JsonNode.Parse("{\"Items\":[],\"Next\":null,\"ServerDateTime\":\"2026-12-16T00:00:00Z\"}")!);
			_listClaimTrackingsDb.Add(new B.ClaimTracking { ClaimTrackingNum=5,ClaimNum=21,UserNum=9,TrackingType=B.ClaimTrackingType.ClaimUser });
			_listClaimTrackingsDb.Add(new B.ClaimTracking { ClaimTrackingNum=6,ClaimNum=21,TrackingType=B.ClaimTrackingType.StatusHistory });
			List<B.ClaimTracking> listClaimTrackings=B.ClaimTrackings.Assign(new List<CodeBase.ODTuple<long,long>> {
				new CodeBase.ODTuple<long,long>(0,21),new CodeBase.ODTuple<long,long>(0,22) },9);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			CollectionAssert.AreEqual(new long[] { 21,22 },Nums(body["ClaimNums"]));
			Assert.AreEqual(9L,(long)body["UserNum"]!);
			Assert.AreEqual(5L,listClaimTrackings.Single().ClaimTrackingNum,"Only the ClaimUser entries, as Assign returns them.");
		}

		[TestMethod]
		public void CustomTracking_Served_OneUpdateThenEachClaimsNewestStatusEntry() {
			Fake.AnswerJson("updateClaimsCustomTracking",new { });
			_listClaimTrackingsDb.Add(new B.ClaimTracking { ClaimTrackingNum=5,ClaimNum=21,TrackingType=B.ClaimTrackingType.StatusHistory });
			_listClaimTrackingsDb.Add(new B.ClaimTracking { ClaimTrackingNum=8,ClaimNum=21,TrackingType=B.ClaimTrackingType.StatusHistory });
			List<B.Claim> listClaims=new List<B.Claim> { new B.Claim { ClaimNum=21 },new B.Claim { ClaimNum=22 } };
			List<B.ClaimTracking?> listClaimTrackings=B.ClaimsAreaRouted.UpdateClaimsCustomTracking(listClaims,"Called the payer",31,32);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			CollectionAssert.AreEqual(new long[] { 21,22 },Nums(body["ClaimNums"]));
			Assert.AreEqual("Called the payer",(string)body["Note"]!);
			Assert.AreEqual(31L,(long)body["TrackingDefNum"]!);
			Assert.AreEqual(32L,(long)body["TrackingErrorDefNum"]!);
			Assert.IsTrue(listClaims.All(x => x.CustomTracking==31),"The window's claims hold the status as the program sets it.");
			Assert.AreEqual(8L,listClaimTrackings[0]!.ClaimTrackingNum);
			Assert.IsNull(listClaimTrackings[1]);
		}

		[TestMethod]
		public void FixInsurancePayments_AnswersHowManyWereMade() {
			Fake.AnswerJson("fixInsurancePayments",new FixInsurancePaymentsResponse { PaymentsCreated=3 });
			Assert.AreEqual(3,ApiClaims.FixInsurancePayments());
			Assert.AreEqual("",Fake.Calls.Single().Body,"The operation takes no body.");
		}

		///<summary>READS-INSPAY: the claims that got no payment are named by their patient.</summary>
		[TestMethod]
		public void FixInsurancePayments_NamesTheClaimsItLeaves() {
			Fake.AnswerJson("fixInsurancePayments",new FixInsurancePaymentsResponse { PaymentsCreated=2,FutureDated=new List<FixInsurancePaymentsResponseFutureDatedItem> {
				new FixInsurancePaymentsResponseFutureDatedItem { ClaimNum=21,PatNum=7,PatName="Sampleton, Ben",DateService=new DateOnly(2026,12,1) } } });
			Assert.AreEqual(2,ApiClaims.FixInsurancePayments(out List<string> listFutureDated));
			Assert.AreEqual("Sampleton, Ben, "+new DateTime(2026,12,1).ToShortDateString(),listFutureDated.Single());
		}

		[TestMethod]
		public void FixInsurancePayments_WithoutTheClaimsItLeaves_IsRefused() {
			Fake.AnswerJson("fixInsurancePayments",new FixInsurancePaymentsResponse { PaymentsCreated=2 });
			Assert.ThrowsExactly<ApiException>(() => ApiClaims.FixInsurancePayments(out _));
		}

		[TestMethod]
		public void InsPayFixFutureDatedText_AsTheWindowWordsIt() {
			DateTime dateNow=new DateTime(2026,12,16);
			Dictionary<long,B.Claim> dictClaims=new Dictionary<long,B.Claim> {
				{ 21,new B.Claim { ClaimNum=21,PatNum=7,DateReceived=dateNow.AddDays(2),DateService=new DateTime(2026,12,1) } },
				{ 22,new B.Claim { ClaimNum=22,PatNum=8,DateReceived=dateNow,DateService=new DateTime(2026,12,2) } } };
			List<B.ClaimPaySplit> listClaimPaySplits=new List<long> { 21,22,23 }.Select(x => new B.ClaimPaySplit { ClaimNum=x }).ToList();
			Func<long,B.Claim?> funcGetClaim=x => dictClaims.TryGetValue(x,out B.Claim? claim) ? claim : null;
			Assert.AreEqual("\r\nPatNum 7, "+new DateTime(2026,12,1).ToShortDateString(),
				B.ClaimsAreaRouted.GetInsPayFixFutureDatedText(listClaimPaySplits,dateNow,funcGetClaim,false,"PatNum"));
			Assert.AreEqual("",B.ClaimsAreaRouted.GetInsPayFixFutureDatedText(listClaimPaySplits,dateNow,funcGetClaim,true,"PatNum"));
		}

		[TestMethod]
		public void AcknowledgeEras_Served_OnlyTheUnapprovedInOneCall() {
			Fake.AnswerJson("acknowledgeEras",new { });
			List<B.Etrans835> listEtrans835s=new List<B.Etrans835> { new B.Etrans835 { EtransNum=41 },new B.Etrans835 { EtransNum=42,IsApproved=true } };
			Assert.IsTrue(B.ClaimsAreaRouted.AcknowledgeEras(listEtrans835s));
			CollectionAssert.AreEqual(new long[] { 41 },Nums(Fake.Calls.Single().BodyJson!["EtransNums"]));
			Assert.IsTrue(listEtrans835s.All(x => x.IsApproved));
		}

		[TestMethod]
		public void AcknowledgeEras_AllApproved_NothingSentEitherWay() {
			List<B.Etrans835> listEtrans835s=new List<B.Etrans835> { new B.Etrans835 { EtransNum=42,IsApproved=true } };
			Assert.IsFalse(B.ClaimsAreaRouted.AcknowledgeEras(listEtrans835s));
			_isServed=false;
			Assert.IsFalse(B.ClaimsAreaRouted.AcknowledgeEras(listEtrans835s));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void NotServed_TheProgramsCodeRuns_TheApiIsNeverCalled() {
			_isServed=false;
			//The program's own code needs the database, which this suite does not have: only that it never reaches the API is checked here.
			TryProgram(() => B.RpOutstandingIns.ZeroClaims(new List<B.Claim> { new B.Claim { ClaimNum=21 } }));
			TryProgram(() => B.ClaimTrackings.Assign(new List<CodeBase.ODTuple<long,long>> { new CodeBase.ODTuple<long,long>(0,21) },9));
			TryProgram(() => B.ClaimsAreaRouted.AcknowledgeEras(new List<B.Etrans835> { new B.Etrans835 { EtransNum=41 } }));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		private static void TryProgram(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException)) {
				Console.WriteLine("The program's code without a database: "+ex.GetType().Name);
			}
		}
	}
}
