// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1, 4.3, 4.6 and 8; the close audit's E1 to E4, E7, E9 to E11): the writers that
// still wrote the claims area's tables with the area served. Edit Claim's Delete (deleteClaimWithProcedures with getClaim's ETag), a
// preauthorization's rows set back to Preauth (updateClaimProc), a new claim's incomplete procedures (deleteClaimProc, or cancelNewClaim for all of
// them), Overpaid/Underpaid and To Supplemental (deleteClaimProc and setPendingSupplementalClaimProc in the program's order), an insurance
// adjustment's delete, the Treatment Plan module's save of the plan's estimates (recomputeClaimEstimates with the plan's order, Cumulative and
// History; the module's list as Synch leaves it), the reports left to the API, the 270 window's note (updateEtransNote). CLAIMS-MOVE-11 built
// the gaps these refused (G28, G29): ClaimsLastGapsApiTests. On the fake API; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsLeftoversApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private readonly List<B.ClaimProc> _listClaimProcsDb=new List<B.ClaimProc>();
		private FakeClaimsApi Fake => _server.Claims!;

		private PrefsFilled _prefsFilled=null!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=listProcNums => _listClaimProcsDb.FindAll(x => listProcNums.Contains(x.ProcNum));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		private void AnswerNoContent(string operationId) {
			Fake.Answer(operationId,call => new FakeAnswer { Status=204,Body="" });
		}

		#region Edit Claim (E1, E7, E9)
		[TestMethod]
		public void DeleteClaim_DeleteClaimWithProceduresWithTheClaimsETag() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			AnswerNoContent("deleteClaimWithProcedures");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteClaim(81,out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "getClaim","deleteClaimWithProcedures" },Fake.Calls.Select(x => x.OperationId).ToList());
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/claims/81/Delete",call.Path);
			Assert.AreEqual("\"5\"",call.IfMatch);
		}

		[TestMethod]
		public void DeleteClaim_Refused_InTheApisWords() {
			Fake.AnswerProblem("deleteClaimWithProcedures",409,"conflict",
				"You cannot delete this claim while any insurance checks are attached.  You will have to detach all insurance checks first.");
			Assert.IsFalse(B.ClaimsLeftoversRouted.DeleteClaim(81,out string errorText));
			StringAssert.StartsWith(errorText,"You cannot delete this claim while any insurance checks are attached.");
		}

		///<summary>The API may have deleted the claim though its answer got lost: Edit Claim then says neither that it wasn't deleted nor that somebody else did it.</summary>
		[DataTestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void DeleteClaim_TheAnswerIsLost_DoneWhenTheClaimIsGone(bool isGone) {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			Fake.Answer("deleteClaimWithProcedures",call => new FakeAnswer { IsAbort=true });
			List<long> listAsked=new List<long>();
			bool isDeleted=B.ClaimsLeftoversRouted.DeleteClaim(81,out string errorText,claimNum => { listAsked.Add(claimNum); return isGone; });
			Assert.AreEqual(isGone,isDeleted);
			Assert.AreEqual(isGone,errorText=="",errorText);
			CollectionAssert.AreEqual(new long[] { 81 },listAsked);
		}

		///<summary>A refusal that came is no lost answer: a claim gone by then was deleted by somebody else, and staff are told so.</summary>
		[TestMethod]
		public void DeleteClaim_RefusedAndGone_NotTakenAsDone() {
			Fake.AnswerProblem("deleteClaimWithProcedures",404,"not_found","Not found");
			Assert.IsFalse(B.ClaimsLeftoversRouted.DeleteClaim(81,out string errorText,claimNum => true));
			Assert.AreNotEqual("",errorText);
		}

		[TestMethod]
		public void SetPreauthStatus_OnlyTheRowsNotPreauth_StatusPreauthWithEachRowsETag_SetInMemory() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=7 },"\"3\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=7 });
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> {
				new B.ClaimProc { ClaimProcNum=6,ClaimNum=81,Status=B.ClaimProcStatus.Preauth },
				new B.ClaimProc { ClaimProcNum=7,ClaimNum=81,Status=B.ClaimProcStatus.NotReceived },
			};
			Assert.IsTrue(B.ClaimsLeftoversRouted.SetPreauthStatus(listClaimProcs,out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "getClaimProc","updateClaimProc" },Fake.Calls.Select(x => x.OperationId).ToList());
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("/claimprocs/7",call.Path);
			Assert.AreEqual("\"3\"",call.IfMatch);
			Assert.AreEqual("Preauth",(string)call.BodyJson!["Status"]!);
			Assert.AreEqual(1,call.BodyJson!.AsObject().Count,"Only the status changes.");
			Assert.AreEqual("?Context=PreauthClaimCheck",call.Query,"The check's case (CLAIMS-MOVE-11): no permission, as the program asks none.");
			Assert.IsTrue(listClaimProcs.All(x => x.Status==B.ClaimProcStatus.Preauth));
		}

		[TestMethod]
		public void SetPreauthStatus_Refused_TheRowStaysAsItWas() {
			Fake.AnswerProblem("updateClaimProc",403,"forbidden","Not authorized for Claim Edit.");
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=7,Status=B.ClaimProcStatus.Received } };
			Assert.IsFalse(B.ClaimsLeftoversRouted.SetPreauthStatus(listClaimProcs,out string errorText));
			StringAssert.StartsWith(errorText,"Not authorized");
			Assert.AreEqual(B.ClaimProcStatus.Received,listClaimProcs[0].Status);
		}

		[TestMethod]
		public void DeleteIncompleteProcedures_SomeOfTheClaimsRows_DeleteClaimProcForEach() {
			AnswerNoContent("deleteClaimProc");
			List<B.ClaimProc> listOnClaim=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=7,ProcNum=70 },new B.ClaimProc { ClaimProcNum=8,ProcNum=80 },
				new B.ClaimProc { ClaimProcNum=9,ProcNum=0 } };
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteIncompleteProcedures(81,listOnClaim,listOnClaim.Take(1).ToList(),out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "getClaimProc","deleteClaimProc" },Fake.Calls.Select(x => x.OperationId).ToList());
			Assert.AreEqual("/claimprocs/7",Fake.Calls.Last().Path);
			Assert.AreEqual("?Context=NewClaimIncompleteProcedures",Fake.Calls.Last().Query,"A new claim's case (CLAIMS-MOVE-11): ClaimView.");
		}

		[TestMethod]
		public void DeleteIncompleteProcedures_EveryProcedureRow_CancelNewClaim() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"4\"");
			Fake.AnswerJson("cancelNewClaim",new { });
			List<B.ClaimProc> listOnClaim=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=7,ProcNum=70 },new B.ClaimProc { ClaimProcNum=8,ProcNum=80 },
				new B.ClaimProc { ClaimProcNum=9,ProcNum=0 } };
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteIncompleteProcedures(81,listOnClaim,listOnClaim.Take(2).ToList(),out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "getClaim","cancelNewClaim" },Fake.Calls.Select(x => x.OperationId).ToList());
			Assert.AreEqual("\"4\"",Fake.Calls.Last().IfMatch);
		}
		#endregion Edit Claim (E1, E7, E9)

		#region Overpaid and underpaid (E2)
		[TestMethod]
		public void SaveOverpay_DeletesThenChangesThenNew_InTheProgramsOrder_AmountsBySign() {
			AnswerNoContent("deleteClaimProc");
			Fake.AnswerJson("setPendingSupplementalClaimProc",new ClaimProc { ClaimProcNum=1 });
			B.ClaimProc claimProcPayment=new B.ClaimProc { ClaimProcNum=20,ClaimNum=81,ProcNum=200,Status=B.ClaimProcStatus.Received };
			List<B.ClaimProc> listDelete=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=11,ClaimNum=81,ProcNum=100,IsOverpay=true } };
			List<B.ClaimProc> listUpdate=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=12,ClaimNum=81,ProcNum=300,IsOverpay=true,InsEstTotalOverride=-25.5 } };
			List<B.ClaimProc> listInsert=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=0,ClaimNum=81,ProcNum=200,IsOverpay=true,InsEstTotalOverride=40 } };
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveOverpay(listDelete,listUpdate,listInsert,x => x.ProcNum==200 ? claimProcPayment : null,
				out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "getClaimProc","deleteClaimProc","setPendingSupplementalClaimProc","setPendingSupplementalClaimProc" },
				Fake.Calls.Select(x => x.OperationId).ToList());
			List<FakeClaimsApi.Call> listCalls=Fake.Calls;
			Assert.AreEqual("/claimprocs/11",listCalls[1].Path);
			Assert.AreEqual("?Context=OverpaidUnderpaid",listCalls[1].Query,"Edit Claim's case (CLAIMS-MOVE-11): ClaimView.");
			Assert.AreEqual("OverpaidUnderpaid",(string)listCalls[2].BodyJson!["Context"]!);
			Assert.AreEqual("/claimprocs/12/PendingSupplemental",listCalls[2].Path,"A changed pending row on itself.");
			Assert.AreEqual(25.5m,(decimal)listCalls[2].BodyJson!["InsOverpay"]!);
			Assert.IsFalse(listCalls[2].BodyJson!.AsObject().ContainsKey("InsUnderpay"));
			Assert.AreEqual("/claimprocs/20/PendingSupplemental",listCalls[3].Path,"A new one on its payment row.");
			Assert.AreEqual(40m,(decimal)listCalls[3].BodyJson!["InsUnderpay"]!);
		}

		[TestMethod]
		public void SaveOverpay_Refused_StopsThere_InTheApisWords() {
			Fake.AnswerProblem("setPendingSupplementalClaimProc",403,"forbidden","Not authorized for Insurance Payment Create.");
			List<B.ClaimProc> listUpdate=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=12,InsEstTotalOverride=-5 },
				new B.ClaimProc { ClaimProcNum=13,InsEstTotalOverride=-6 } };
			Assert.IsFalse(B.ClaimsLeftoversRouted.SaveOverpay(new List<B.ClaimProc>(),listUpdate,new List<B.ClaimProc>(),x => null,out string errorText));
			StringAssert.StartsWith(errorText,"Not authorized");
			Assert.AreEqual(1,Fake.Calls.Count);
		}

		[TestMethod]
		public void MakePendingRequest_ZeroIsAnUnderpaymentOfZero() {
			Assert.AreEqual(0m,B.ClaimsLeftoversRouted.MakePendingRequest(0).InsUnderpay);
			Assert.IsNull(B.ClaimsLeftoversRouted.MakePendingRequest(0).InsOverpay);
			Assert.AreEqual(12.35m,B.ClaimsLeftoversRouted.MakePendingRequest(-12.345000001).InsOverpay);
		}

		[TestMethod]
		public void ToSupplemental_EachPendingRow() {
			Fake.AnswerJson("setPendingSupplementalClaimProc",new ClaimProc { ClaimProcNum=12 });
			List<B.ClaimProc> listPending=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=12,IsOverpay=true },new B.ClaimProc { ClaimProcNum=14,IsOverpay=true } };
			Assert.IsTrue(B.ClaimsLeftoversRouted.ToSupplemental(listPending,out string errorText),errorText);
			CollectionAssert.AreEqual(new[] { "/claimprocs/12/PendingSupplemental","/claimprocs/14/PendingSupplemental" },Fake.Calls.Select(x => x.Path).ToList());
			Assert.IsTrue(Fake.Calls.All(x => (bool)x.BodyJson!["ToSupplemental"]! && x.BodyJson!.AsObject().Count==2));
			Assert.IsTrue(Fake.Calls.All(x => (string?)x.BodyJson!["Context"]=="OverpaidUnderpaid"),"Edit Claim's case (CLAIMS-MOVE-11): ClaimView.");
		}
		#endregion Overpaid and underpaid (E2)

		#region Insurance adjustments (E3)
		[TestMethod]
		public void DeleteInsAdjustment_DeleteClaimProcWithTheRowsETag() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=31 },"\"2\"");
			AnswerNoContent("deleteClaimProc");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteInsAdjustment(new B.ClaimProc { ClaimProcNum=31,Status=B.ClaimProcStatus.InsHist },out string errorText),errorText);
			Assert.AreEqual("/claimprocs/31",Fake.Calls.Last().Path);
			Assert.AreEqual("\"2\"",Fake.Calls.Last().IfMatch);
		}

		#endregion Insurance adjustments (E3)

		#region The Treatment Plan's save (E4)
		[TestMethod]
		public void MakeTreatPlanRequest_ThePlansOrder_LabsLeftToTheirParents_CumulativeAndHistory() {
			List<B.Procedure> listProcedures=new List<B.Procedure> { new B.Procedure { ProcNum=30 },new B.Procedure { ProcNum=10 },
				new B.Procedure { ProcNum=11,ProcNumLab=10 },new B.Procedure { ProcNum=20 } };
			RecomputeClaimEstimatesRequest request=B.ClaimEstimatesRouted.MakeTreatPlanRequest(12,listProcedures);
			Assert.AreEqual(12L,request.PatNum);
			CollectionAssert.AreEqual(new List<long> { 30,10,20 },request.ProcNums);
			Assert.AreEqual(true,request.Cumulative);
			Assert.AreEqual(true,request.History);
			Assert.IsNull(request.IsClaimProcRemoveNeeded);
			Assert.IsNull(request.UseProcDateOnProc);
			Assert.IsNull(request.HistoryDate);
			Assert.IsNull(request.PlanNums,"The patient's current plans.");
			Assert.IsNull(B.ClaimEstimatesRouted.MakeTreatPlanRequest(12,new List<B.Procedure> { new B.Procedure { ProcNum=30 } }).Cumulative);
		}

		[TestMethod]
		public void SaveTreatPlanEstimates_Recomputed_NewRowsTakeTheirNumbers_DeletedRowsLeave_ValuesStayThePreviews() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			_listClaimProcsDb.Add(new B.ClaimProc { ClaimProcNum=501,ProcNum=10,PlanNum=5,InsSubNum=6,Status=B.ClaimProcStatus.Estimate,InsPayEst=1 });
			_listClaimProcsDb.Add(new B.ClaimProc { ClaimProcNum=502,ProcNum=20,PlanNum=5,InsSubNum=6,Status=B.ClaimProcStatus.Estimate,InsPayEst=2 });
			_listClaimProcsDb.Add(new B.ClaimProc { ClaimProcNum=400,ProcNum=20,PlanNum=7,InsSubNum=8,Status=B.ClaimProcStatus.Estimate });
			B.ClaimProc claimProcHeld=new B.ClaimProc { ClaimProcNum=400,ProcNum=20,PlanNum=7,InsSubNum=8,Status=B.ClaimProcStatus.Estimate,InsPayEst=33 };
			B.ClaimProc claimProcNew10=new B.ClaimProc { ClaimProcNum=0,ProcNum=10,PlanNum=5,InsSubNum=6,Status=B.ClaimProcStatus.Estimate,InsPayEst=40 };
			B.ClaimProc claimProcNew20=new B.ClaimProc { ClaimProcNum=0,ProcNum=20,PlanNum=5,InsSubNum=6,Status=B.ClaimProcStatus.Estimate,InsPayEst=50 };
			B.ClaimProc claimProcGone=new B.ClaimProc { ClaimProcNum=399,ProcNum=20,PlanNum=9,InsSubNum=9,Status=B.ClaimProcStatus.Estimate,DoDelete=true };
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProcHeld,claimProcNew10,claimProcGone,claimProcNew20 };
			B.ClaimEstimatesRouted.SaveTreatPlanEstimates(12,listClaimProcs,
				new List<B.Procedure> { new B.Procedure { ProcNum=20 },new B.Procedure { ProcNum=10 } });
			CollectionAssert.AreEqual(new[] { "recomputeClaimEstimates" },Fake.Calls.Select(x => x.OperationId).ToList());
			CollectionAssert.AreEqual(new List<long> { 20,10 },Fake.Calls[0].BodyJson!["ProcNums"]!.AsArray().Select(x => (long)x!).ToList());
			CollectionAssert.AreEqual(new[] { claimProcHeld,claimProcNew10,claimProcNew20 },listClaimProcs,"The row marked DoDelete leaves the list, as Synch.");
			Assert.AreEqual(501L,claimProcNew10.ClaimProcNum);
			Assert.AreEqual(502L,claimProcNew20.ClaimProcNum);
			Assert.AreEqual(40,claimProcNew10.InsPayEst,"The values the module shows stay the preview's.");
			Assert.AreEqual(33,claimProcHeld.InsPayEst);
		}

		[TestMethod]
		public void SaveTreatPlanEstimates_OnlyLabs_NothingSent_DeletedRowsLeave() {
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=399,ProcNum=11,DoDelete=true } };
			B.ClaimEstimatesRouted.SaveTreatPlanEstimates(12,listClaimProcs,new List<B.Procedure> { new B.Procedure { ProcNum=11,ProcNumLab=10 } });
			Assert.AreEqual(0,Fake.Calls.Count);
			Assert.AreEqual(0,listClaimProcs.Count);
		}
		#endregion The Treatment Plan's save (E4)

		#region Reports and eligibility (E10, E11)
		[TestMethod]
		public void Reports_FollowTheSwitch() {
			Assert.IsTrue(OpenPmsApiClearinghouse.IsClaimsAreaTheApis());
			_isServed=false;
			Assert.IsFalse(OpenPmsApiClearinghouse.IsClaimsAreaTheApis());
		}

		[TestMethod]
		public void Reports_Served_TheApiConnectionRetrievesNothing() {
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => throw new InvalidOperationException("Must not be asked."));
			Assert.AreEqual("",OpenPmsApiClearinghouse.RetrieveReports(clearinghouseApiClient,new B.Clearinghouse { HqClearinghouseNum=3 },7));
		}

		[TestMethod]
		public void Reports_Served_TheTimerRetrievesNothing() {
			//The program's timer returns before it reads a preference, a clearinghouse or the database.
			B.Clearinghouses.RetrieveReportsAutomatic(false,x => throw new InvalidOperationException("Must not be asked."));
		}

		[TestMethod]
		public void EligibilityNote_Served_UpdateEtransNoteWithTheETag_NotServed_TheProgramsOwn() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=41 },"\"6\"");
			Fake.AnswerJson("updateEtransNote",new Etrans { EtransNum=41 });
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveEligibilityNote(new B.Etrans { EtransNum=41,Note="Synthetic note" }));
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("updateEtransNote",call.OperationId);
			Assert.AreEqual("\"6\"",call.IfMatch);
			Assert.AreEqual("Synthetic note",(string)call.BodyJson!["Note"]!);
			Assert.IsFalse(call.BodyJson!.AsObject().ContainsKey("EraWindowClosed"));
			_isServed=false;
			int countCalls=Fake.Calls.Count;
			Assert.IsFalse(B.ClaimsLeftoversRouted.SaveEligibilityNote(new B.Etrans { EtransNum=41 }));
			Assert.AreEqual(countCalls,Fake.Calls.Count);
		}
		#endregion Reports and eligibility (E10, E11)
	}
}
