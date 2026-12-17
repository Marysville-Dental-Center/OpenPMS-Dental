// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA windows' writers with the claims area served by the OpenPMS API, at the
// program's own write points: a claim of the ERA matched (Etrans835Attaches.CreateForClaim: attachEraClaim) or unmatched (DetachEraClaim:
// detachEraClaim), the ERA claim in memory as the program leaves it; the claim picked by hand (Claims.UpdateClaimIdentifier: nothing written
// until gap G16 is answered); a note and the ERA window's close (updateEtransNote with the transaction's ETag); an ERA deleted
// (deleteEra); the missing summaries (addMissingEraSummaries). On the fake API; no database. Synthetic data only.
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
	public class ClaimsEraApiTests {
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
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.Hx835_Claim MakeEraClaim(int clpSegmentIndex,long claimNum,bool isAttached) {
			B.X835 x835=new B.X835 { EtransSource=new B.Etrans { EtransNum=41 } };
			return new B.Hx835_Claim { Era=x835,ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum,IsAttachedToClaim=isAttached };
		}

		[TestMethod]
		public void CreateForClaim_Served_AttachEraClaim_TheEraClaimMatchedInMemory() {
			Fake.AnswerJson("attachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,0,false);
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,true,new List<B.Etrans835Attach>());
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/etranss/41/AttachClaim",call.Path);
			Assert.AreEqual(7,(int)call.BodyJson!["ClpSegmentIndex"]!);
			Assert.AreEqual(81L,(long)call.BodyJson!["ClaimNum"]!);
			Assert.AreEqual(81L,hx835_Claim.ClaimNum);
			Assert.IsTrue(hx835_Claim.IsAttachedToClaim);
		}

		[TestMethod]
		public void CreateForClaim_AlreadyMatchedAndNotForced_NoCall() {
			B.Hx835_Claim hx835_Claim=MakeEraClaim(7,81,true);
			List<B.Etrans835Attach> listEtrans835Attaches=new List<B.Etrans835Attach> { new B.Etrans835Attach { EtransNum=41,ClpSegmentIndex=7,ClaimNum=81 } };
			B.Etrans835Attaches.CreateForClaim(hx835_Claim.Era,hx835_Claim,81,false,listEtrans835Attaches);
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void DetachEraClaim_Served_DetachEraClaim_TheEraClaimAsTheProgramLeavesIt() {
			Fake.AnswerJson("detachEraClaim",new { });
			B.Hx835_Claim hx835_Claim=MakeEraClaim(3,81,true);
			B.Etrans835Attaches.DetachEraClaim(hx835_Claim);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("/etranss/41/DetachClaim",call.Path);
			Assert.AreEqual(3,(int)call.BodyJson!["ClpSegmentIndex"]!);
			Assert.AreEqual(0L,hx835_Claim.ClaimNum);
			Assert.IsTrue(hx835_Claim.IsAttachedToClaim,"A detached ERA claim counts as attached to claim 0, as the program's row says.");
		}

		[TestMethod]
		public void UpdateClaimIdentifier_Served_WritesNothing_GapG16() {
			B.Claims.UpdateClaimIdentifier(81,"TRACK0001");//No database in this test: a write would throw.
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void SaveNote_EraWindowClosed_UpdateEtransNoteWithTheETag() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41 },"\"6\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			Assert.IsTrue(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41,Note="Checked." },isEraWindowClosed:true));
			Assert.IsTrue(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41,Note="Printed" },isEraWindowClosed:false));
			List<FakeClaimsApi.Call> listCalls=Fake.Calls.Where(x => x.OperationId=="updateEtransNote").ToList();
			Assert.AreEqual("/etranss/41/Note",listCalls[0].Path);
			Assert.AreEqual("\"6\"",listCalls[0].IfMatch);
			Assert.AreEqual("Checked.",(string)listCalls[0].BodyJson!["Note"]!);
			Assert.IsTrue((bool)listCalls[0].BodyJson!["EraWindowClosed"]!);
			Assert.IsNull(listCalls[1].BodyJson!["EraWindowClosed"],"A note alone: left out.");
		}

		[TestMethod]
		public void SaveNote_NotServed_FalseAndNoCall() {
			_isServed=false;
			Assert.IsFalse(B.ClaimsEraRouted.SaveNote(new B.Etrans { EtransNum=41 },isEraWindowClosed:true));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void DeleteEra_WithTheETag_RefusalInTheApisWords() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41 },"\"2\"");
			Fake.AnswerProblem("deleteEra",409,ApiClaims.CodeEraHasReceivedClaims,"You cannot delete an ERA with received claims attached.");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ApiClaims.DeleteEra(41));
			Assert.AreEqual(ApiClaims.CodeEraHasReceivedClaims,apiException.Code);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/etranss/41/DeleteEra",call.Path);
			Assert.AreEqual("\"2\"",call.IfMatch);
		}

		[TestMethod]
		public void AddMissingSummaries_Served_TheRangeAsDates_RefusalOnlyLogged() {
			Fake.AnswerJson("addMissingEraSummaries",new AddMissingEraSummariesResponse { SummariesMade=2 });
			Assert.IsTrue(B.ClaimsEraRouted.AddMissingSummaries(new DateTime(2026,11,1),new DateTime(2026,11,30,23,59,59)));
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("2026-11-01",(string)call.BodyJson!["DateFrom"]!);
			Assert.AreEqual("2026-11-30",(string)call.BodyJson!["DateTo"]!);
			_server.Claims=new FakeClaimsApi();
			Fake.AnswerProblem("addMissingEraSummaries",409,"claims_owned_by_program","The program owns the claims area.");
			Assert.IsTrue(B.ClaimsEraRouted.AddMissingSummaries(new DateTime(2026,11,1),DateTime.MaxValue));
		}
	}
}
