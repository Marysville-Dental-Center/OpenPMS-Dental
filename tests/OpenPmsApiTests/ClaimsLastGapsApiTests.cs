// CLAIMS-MOVE-11 (docs/specs/claims-move-program.md, sections 4 and 8; G26 to G30, E5, E6, E8 and the callers' cases, answered by
// OpenPMS-Dental-API 8d73825): Edit Procedure's Add Estimate (createClaimProcEstimate, its Cancel through deleteClaimProc AddEstimateCancel), Edit
// Insurance Adjustment's Add and save (createInsuranceAdjustment, updateClaimProc), eligibility (requestEligibility, deleteEligibilityRequest), the
// recompute's procedure options (the Treatment Plan's estimate dates, the secondary claims' fee update, Set Complete's provider), the callers'
// cases (Context), Create Check's Source and a merge's Retry. On the fake API; no database. Synthetic data only.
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
	public class ClaimsLastGapsApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private PrefsFilled _prefsFilled=null!;
		private readonly List<B.ClaimProc> _listClaimProcsDb=new List<B.ClaimProc>();
		private FakeClaimsApi Fake => _server.Claims!;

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
			B.ClaimsLeftoversRouted.FuncReadEtransOverride=null;
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			_server.Dispose();
		}

		private void AnswerNoContent(string operationId) {
			Fake.Answer(operationId,call => new FakeAnswer { Status=204,Body="" });
		}

		#region Add Estimate (G27)
		[TestMethod]
		public void AddEstimate_CreateClaimProcEstimateWithTheWindowsProcedure_RowReadBack_IsNewFromCreated() {
			Fake.AnswerJson("createClaimProcEstimate",new CreateClaimProcEstimateResponse { Created=true,ClaimProc=new ClaimProc { ClaimProcNum=601 } },"\"1\"");
			B.ClaimProc claimProcDb=new B.ClaimProc { ClaimProcNum=601,ProcNum=50,PlanNum=5,InsSubNum=6 };
			B.Procedure procedure=new B.Procedure { ProcNum=50,PatNum=12,ProcFee=80,ProvNum=3 };
			B.ClaimProc? claimProc=B.ClaimsLeftoversRouted.AddEstimate(procedure,95.5,5,6,true,x => x==601 ? claimProcDb : null,out string errorText);
			Assert.AreSame(claimProcDb,claimProc,errorText);
			Assert.IsTrue(claimProc!.IsNew,"Created: the Claim Procedure window's Cancel deletes it.");
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.AreEqual(50L,(long)body["ProcNum"]!);
			Assert.AreEqual(5L,(long)body["PlanNum"]!);
			Assert.AreEqual(6L,(long)body["InsSubNum"]!);
			Assert.IsTrue((bool)body["History"]!);
			Assert.AreEqual(95.5m,(decimal)body["Procedure"]!["ProcFee"]!,"The typed fee, as the program's capitation step reads it.");
			Assert.AreEqual(3L,(long)body["Procedure"]!["ProvNum"]!);
		}

		///<summary>A procedure that came through the API has it beside its columns. previewClaimEstimates refuses it among an estimate's values, and this call takes the same ones.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AddEstimate_OfAProcedureReadThroughTheApi_WithoutItsClassV(bool isLingualClassV) {
			Fake.AnswerJson("createClaimProcEstimate",new CreateClaimProcEstimateResponse { Created=false,ClaimProc=new ClaimProc { ClaimProcNum=602 } });
			B.ClaimsLeftoversRouted.AddEstimate(new B.Procedure { ProcNum=50,Surf="L",IsLingualClassV=isLingualClassV },0,5,6,false,x => new B.ClaimProc { ClaimProcNum=x },out string _);
			JsonObject procedure=Fake.Calls.Single().BodyJson!["Procedure"]!.AsObject();
			Assert.IsFalse(procedure.ContainsKey("IsLingualClassV"));
			Assert.AreEqual("L",(string)procedure["Surf"]!);
		}

		[TestMethod]
		public void AddEstimate_ThePlansRowItHad_NotNew_NoHistoryLeftOut() {
			Fake.AnswerJson("createClaimProcEstimate",new CreateClaimProcEstimateResponse { Created=false,ClaimProc=new ClaimProc { ClaimProcNum=602 } });
			B.ClaimProc? claimProc=B.ClaimsLeftoversRouted.AddEstimate(new B.Procedure { ProcNum=50 },0,5,6,false,
				x => new B.ClaimProc { ClaimProcNum=x },out string _);
			Assert.IsFalse(claimProc!.IsNew);
			Assert.IsFalse(Fake.Calls.Single().BodyJson!.AsObject().ContainsKey("History"));
		}

		[TestMethod]
		public void AddEstimate_Refused_NullWithTheApisWords() {
			Fake.AnswerProblem("createClaimProcEstimate",403,"forbidden","Not authorized for Write-off Edit.");
			Assert.IsNull(B.ClaimsLeftoversRouted.AddEstimate(new B.Procedure { ProcNum=50 },0,5,6,false,x => null,out string errorText));
			Assert.AreNotEqual("",errorText);
		}

		[TestMethod]
		public void CancelAddedEstimate_DeleteClaimProcWithItsCase() {
			AnswerNoContent("deleteClaimProc");
			Assert.IsTrue(B.ClaimsLeftoversRouted.CancelAddedEstimate(new B.ClaimProc { ClaimProcNum=601 },out string errorText),errorText);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("deleteClaimProc",call.OperationId);
			Assert.AreEqual("/claimprocs/601",call.Path);
			Assert.AreEqual("?Context=AddEstimateCancel",call.Query);
		}
		#endregion Add Estimate (G27)

		#region Insurance adjustments (G28)
		[TestMethod]
		public void SaveInsAdjustment_New_CreateInsuranceAdjustment_TheNumberSetAsInsertSetsIt() {
			Fake.AnswerJson("createInsuranceAdjustment",new ClaimProc { ClaimProcNum=701 });
			B.ClaimProc claimProc=new B.ClaimProc { PatNum=12,PlanNum=5,InsSubNum=6,ProcDate=new DateTime(2026,3,4),InsPayAmt=120.25,DedApplied=50,
				Status=B.ClaimProcStatus.Adjustment };
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,true,out string errorText),errorText);
			Assert.AreEqual(701L,claimProc.ClaimProcNum);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.AreEqual(12L,(long)body["PatNum"]!);
			Assert.AreEqual(5L,(long)body["PlanNum"]!);
			Assert.AreEqual(6L,(long)body["InsSubNum"]!);
			Assert.AreEqual("2026-03-04",(string)body["ProcDate"]!);
			Assert.AreEqual(120.25m,(decimal)body["InsPayAmt"]!);
			Assert.IsFalse(body.ContainsKey("InsEditLog"),"A field an installed server may not know.");
			Assert.AreEqual(50m,(decimal)body["DedApplied"]!);
		}

		[TestMethod]
		public void SaveInsAdjustment_Edit_UpdateClaimProcWithTheThreeValuesAndTheETag() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=702 },"\"4\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=702 });
			B.ClaimProc claimProc=new B.ClaimProc { ClaimProcNum=702,PatNum=12,ProcDate=new DateTime(2026,3,5),InsPayAmt=10,DedApplied=0 };
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,false,out string errorText),errorText);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("updateClaimProc",call.OperationId);
			Assert.AreEqual("\"4\"",call.IfMatch);
			CollectionAssert.AreEquivalent(new[] { "ProcDate","InsPayAmt","DedApplied" },call.BodyJson!.AsObject().Select(x => x.Key).ToArray());
			Assert.AreEqual("",call.Query,"No case: the plain update.");
		}

		[TestMethod]
		public void DeleteInsAdjustment_TheInsuranceAdjustmentCase() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=31 },"\"2\"");
			AnswerNoContent("deleteClaimProc");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteInsAdjustment(new B.ClaimProc { ClaimProcNum=31,Status=B.ClaimProcStatus.Adjustment },out string errorText),
				errorText);
			Assert.AreEqual("?Context=InsuranceAdjustment",Fake.Calls.Last().Query);
		}

		///<summary>MA-ROUTE-INS: the edit log of the coverage is insurance setup's: until that area is on, the API is not asked for it and the program writes it (the three
		///tests above, whose calls are those of an installed program); on, the API is asked with each of the three saves.</summary>
		[TestMethod]
		public void InsAdjustment_TheEditLogIsAskedFor_OnlyOnceInsuranceSetupIsOn() {
			Assert.IsFalse(B.ClaimsLeftoversRouted.IsInsAdjustmentLogged());
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims || x==ApiArea.InsuranceSetup;
			Assert.IsTrue(B.ClaimsLeftoversRouted.IsInsAdjustmentLogged());
			Fake.AnswerJson("createInsuranceAdjustment",new ClaimProc { ClaimProcNum=701 });
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=701 },"\"4\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=701 });
			AnswerNoContent("deleteClaimProc");
			B.ClaimProc claimProc=new B.ClaimProc { PatNum=12,PlanNum=5,InsSubNum=6,InsPayAmt=10,Status=B.ClaimProcStatus.Adjustment };
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,true,out string errorText),errorText);
			Assert.IsTrue((bool)Fake.Calls.Last().BodyJson!["InsEditLog"]!);
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,false,out errorText),errorText);
			Assert.AreEqual("?InsEditLog=true",Fake.Calls.Last().Query,"No context: the operation refuses it with one.");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteInsAdjustment(claimProc,out errorText),errorText);
			Assert.AreEqual("?Context=InsuranceAdjustment&InsEditLog=true",Fake.Calls.Last().Query);
		}
		#endregion Insurance adjustments (G28)

		#region Eligibility (G29)
		[TestMethod]
		public void RequestBenefits_Served_RequestEligibility_The270ReadBackWithTheAnswer() {
			Fake.AnswerJson("requestEligibility",new RequestEligibilityResponse { EtransNum=801,AckEtransNum=802,AckEtype="BenefitResponse271",
				Note="",X12="ISA*00*synthetic~" });
			Dictionary<long,B.Etrans> dictEtrans=new Dictionary<long,B.Etrans> {
				{ 801,new B.Etrans { EtransNum=801,Etype=B.EtransType.BenefitInquiry270 } },
				{ 802,new B.Etrans { EtransNum=802 } } };
			B.ClaimsLeftoversRouted.FuncReadEtransOverride=x => dictEtrans.TryGetValue(x,out B.Etrans? etrans) ? etrans : null;
			B.InsPlan insPlan=new B.InsPlan { PlanNum=5,GroupNum="G-100",CarrierNum=9 };
			B.InsSub insSub=new B.InsSub { InsSubNum=6,SubscriberID="SYN0001" };
			B.Etrans? etrans270=B.Eclaims.x270Controller.RequestBenefits(new B.Clearinghouse { ClinicNum=2 },insPlan,12,new B.Carrier { CarrierNum=10 },insSub,
				out string error);
			Assert.AreEqual("",error);
			Assert.AreEqual(801L,etrans270!.EtransNum);
			Assert.AreEqual(802L,etrans270.AckEtransNum);
			Assert.AreEqual(B.EtransType.BenefitResponse271,etrans270.AckEtrans.Etype);
			Assert.AreEqual("ISA*00*synthetic~",etrans270.AckEtrans.MessageText,"What the batch insurance verification reads.");
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.AreEqual(12L,(long)body["PatNum"]!);
			Assert.AreEqual(5L,(long)body["PlanNum"]!);
			Assert.AreEqual(6L,(long)body["InsSubNum"]!);
			Assert.AreEqual(2L,(long)body["ClinicNum"]!);
			Assert.AreEqual("G-100",(string)body["GroupNum"]!,"The window's values not saved yet.");
			Assert.AreEqual("SYN0001",(string)body["SubscriberID"]!);
			Assert.AreEqual(10L,(long)body["CarrierNum"]!);
		}

		[TestMethod]
		public void RequestBenefits_Served_PendingOrError_NullWithTheNote() {
			Fake.AnswerJson("requestEligibility",new RequestEligibilityResponse { EtransNum=801,Pending=true });
			Fake.AnswerJson("requestEligibility",new RequestEligibilityResponse { EtransNum=803,Error="AAA*N**79*" });
			Assert.IsNull(B.Eclaims.x270Controller.RequestBenefits(new B.Clearinghouse(),new B.InsPlan { PlanNum=5 },12,new B.Carrier(),new B.InsSub(),
				out string error));
			Assert.AreEqual(B.Eclaims.OpenPmsApiClearinghouse.MessagePending,error);
			Assert.IsNull(B.Eclaims.x270Controller.RequestBenefits(new B.Clearinghouse(),new B.InsPlan { PlanNum=5 },12,new B.Carrier(),new B.InsSub(),
				out string error2));
			Assert.AreEqual("AAA*N**79*",error2,"The program's caller words the AAA rejection itself.");
		}

		[TestMethod]
		public void RequestBenefits_Served_Refused_ApplicationExceptionInTheApisWords() {
			Fake.AnswerProblem("requestEligibility",422,"validation","Please fix the following errors first: Subscriber ID");
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.Eclaims.x270Controller.RequestBenefits(new B.Clearinghouse(),
				new B.InsPlan { PlanNum=5 },12,new B.Carrier(),new B.InsSub(),out string _));
			StringAssert.Contains(ex.Message,"Subscriber ID");
		}

		///<summary>The title says only that it was refused; what is missing in the plan is in the detail.</summary>
		[TestMethod]
		public void RequestBenefits_Served_Refused_SaysWhatIsMissing() {
			Fake.AnswerProblem("requestEligibility",422,"eligibility_refused","The eligibility request cannot be made",detail:"Please fix the following errors first:\r\nSubscriberID,Group Number");
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.Eclaims.x270Controller.RequestBenefits(new B.Clearinghouse(),
				new B.InsPlan { PlanNum=5 },12,new B.Carrier(),new B.InsSub(),out string _));
			StringAssert.EndsWith(ex.Message,"\nSubscriberID,Group Number");
		}

		[TestMethod]
		public void DeleteEligibilityRequest_WithGetEtranssETag() {
			Fake.AnswerJson("getEtrans",new Etrans { EtransNum=801 },"\"3\"");
			AnswerNoContent("deleteEligibilityRequest");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteEligibilityRequest(801,out string errorText),errorText);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("deleteEligibilityRequest",call.OperationId);
			Assert.AreEqual("/etranss/801/DeleteEligibility",call.Path);
			Assert.AreEqual("\"3\"",call.IfMatch);
		}
		#endregion Eligibility (G29)

		#region Procedure options (G30, E5, E6)
		[TestMethod]
		public void TreatPlanRequest_ScheduledProceduresAsOfTheirAppointment() {
			List<B.Procedure> listProcedures=new List<B.Procedure> { new B.Procedure { ProcNum=30 },new B.Procedure { ProcNum=10 },
				new B.Procedure { ProcNum=11,ProcNumLab=10 } };
			RecomputeClaimEstimatesRequest request=B.ClaimEstimatesRouted.MakeTreatPlanRequest(12,listProcedures,
				x => x.ProcNum==10 ? new DateTime(2027,1,15) : (DateTime?)null);
			Assert.AreEqual(1,request.ProcedureOptions!.Count,"Today's procedures are the API's default.");
			Assert.AreEqual(10L,request.ProcedureOptions[0].ProcNum);
			Assert.AreEqual(new DateOnly(2027,1,15),request.ProcedureOptions[0].EstimateDate);
			Assert.IsNull(B.ClaimEstimatesRouted.MakeTreatPlanRequest(12,listProcedures,x => null).ProcedureOptions);
		}

		[TestMethod]
		public void FeeChangeOptions_OnlyWhenTheFeeChanged() {
			Assert.IsNull(B.ClaimEstimatesRouted.MakeFeeChangeOptions(new B.Procedure { ProcNum=50,ProcFee=80 },80),
				"The program's update does nothing for an equal fee.");
			Assert.AreEqual(60m,B.ClaimEstimatesRouted.MakeFeeChangeOptions(new B.Procedure { ProcNum=50,ProcFee=80 },60)!.ProcFeeOld);
		}

		[TestMethod]
		public void ComputeEstimates_WithOptions_SentForTheProcedure() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse { SecondaryClaimNums=new List<long> { 91 } });
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			B.ClaimEstimatesRouted.ComputeEstimates(new B.Procedure { ProcNum=50,PatNum=12,ProvNum=4 },12,ref listClaimProcs,false,false,false,
				procedureOptions:new RecomputeClaimEstimatesRequestProcedureOptionsItem { ProvNum=4 });
			JsonArray arrayOptions=Fake.Calls.Single().BodyJson!["ProcedureOptions"]!.AsArray();
			Assert.AreEqual(1,arrayOptions.Count);
			Assert.AreEqual(50L,(long)arrayOptions[0]!["ProcNum"]!);
			Assert.AreEqual(4L,(long)arrayOptions[0]!["ProvNum"]!);
		}

		[TestMethod]
		public void UpdateSecondaryClaimsForFeeChange_OnlyChangedFees_NothingSentForNone() {
			Assert.AreEqual(0,B.ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChange(12,
				new List<(B.Procedure procedure,double procFeeOld)> { (new B.Procedure { ProcNum=50,ProcFee=80 },80) }).Count);
			Assert.AreEqual(0,Fake.Calls.Count);
			Fake.AnswerJson("updateSecondaryClaimFees",new UpdateSecondaryClaimFeesResponse { SecondaryClaimNums=new List<long> { 91 } });
			List<long> listClaimNums=B.ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChange(12,new List<(B.Procedure procedure,double procFeeOld)> {
				(new B.Procedure { ProcNum=50,ProcFee=80 },80),(new B.Procedure { ProcNum=51,ProcFee=90 },70) });
			CollectionAssert.AreEqual(new List<long> { 91 },listClaimNums);
			Assert.AreEqual("updateSecondaryClaimFees",Fake.Calls.Single().OperationId,"G31: the fee update alone, no recompute.");
			JsonArray arrayProcedures=Fake.Calls.Single().BodyJson!["Procedures"]!.AsArray();
			Assert.AreEqual(1,arrayProcedures.Count,"Only the procedure whose fee changed.");
			Assert.AreEqual(51L,(long)arrayProcedures[0]!["ProcNum"]!);
			Assert.AreEqual(70m,(decimal)arrayProcedures[0]!["ProcFeeOld"]!);
		}

		[TestMethod]
		public void UpdateSecondaryClaimsForFeeChange_MoreThanAThousand_InCallsOfAThousand() {
			Fake.AnswerJson("updateSecondaryClaimFees",new UpdateSecondaryClaimFeesResponse { SecondaryClaimNums=new List<long> { 91 } });
			List<(B.Procedure procedure,double procFeeOld)> listProcedures=Enumerable.Range(1,1001)
				.Select(x => (new B.Procedure { ProcNum=x,ProcFee=90 },70.0)).ToList();
			List<long> listClaimNums=B.ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChange(12,listProcedures);
			Assert.AreEqual(2,Fake.Calls.Count);
			Assert.AreEqual(1000,Fake.Calls[0].BodyJson!["Procedures"]!.AsArray().Count);
			Assert.AreEqual(1,Fake.Calls[1].BodyJson!["Procedures"]!.AsArray().Count);
			CollectionAssert.AreEqual(new List<long> { 91,91 },listClaimNums);
		}

		[TestMethod]
		public void SetProvForProcInMemory_TheProceduresRowsOnly() {
			B.Procedure procedure=new B.Procedure { ProcNum=50,ProvNum=4 };
			B.ClaimProc claimProcOwn=new B.ClaimProc { ProcNum=50,ProvNum=1 };
			B.ClaimProc claimProcOther=new B.ClaimProc { ProcNum=51,ProvNum=1 };
			B.ClaimEstimatesRouted.SetProvForProcInMemory(procedure,new List<B.ClaimProc> { claimProcOwn,claimProcOther });
			Assert.AreEqual(4L,claimProcOwn.ProvNum);
			Assert.AreEqual(1L,claimProcOther.ProvNum);
			Assert.AreEqual(0,Fake.Calls.Count,"Nothing written: the API set it with the recompute.");
		}
		#endregion Procedure options (G30, E5, E6)

		#region The callers' cases and sources
		[TestMethod]
		public void DeleteClaim_TheEditClaimCase() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"5\"");
			AnswerNoContent("deleteClaimWithProcedures");
			Assert.IsTrue(B.ClaimsLeftoversRouted.DeleteClaim(81,out string errorText),errorText);
			Assert.AreEqual("?Context=EditClaim",Fake.Calls.Last().Query);
		}

		[TestMethod]
		public void CreateFinalizePayment_CreateChecksSource() {
			Fake.AnswerJson("createClaimPaymentBatch",new ClaimPayment { ClaimPaymentNum=901 });
			B.ClaimsPaymentRouted.CreateFinalizePayment(81,false,2,x => new B.ClaimPayment { ClaimPaymentNum=x },out string _,ApiClaims.SourceUnfinalizedInsPay);
			Assert.AreEqual("UnfinalizedInsPay",(string)Fake.Calls.Single().BodyJson!["Source"]!);
			B.ClaimsPaymentRouted.CreateFinalizePayment(81,false,2,x => new B.ClaimPayment { ClaimPaymentNum=x },out string _);
			Assert.IsFalse(Fake.Calls.Last().BodyJson!.AsObject().ContainsKey("Source"),"Edit Claim's Finalize Payment: no source.");
		}
		#endregion The callers' cases and sources

		#region A merge's Retry
		private void AnswerReassignFailureThenSuccess() {
			Fake.AnswerProblem("reassignClaimReferences",500,"server_error","The server failed.");
			Fake.AnswerJson("reassignClaimReferences",new { RowsChanged=new { claim=2,claimproc=3,etrans=1 } });
		}

		[TestMethod]
		public void Reassign_FailedThenRetried_CalledAgain_Counted() {
			AnswerReassignFailureThenSuccess();
			List<string> listAsked=new List<string>();
			long count=B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindProvider,3,4,funcAsk:text => { listAsked.Add(text); return true; });
			Assert.AreEqual(5L,count);
			Assert.AreEqual(2,Fake.Calls.Count);
			CollectionAssert.AreEqual(new[] { B.ClaimsOutsideRouted.MessageRetryReassign },listAsked);
		}

		[TestMethod]
		public void Reassign_FailedNotRetried_LeftAsIs_NothingCounted() {
			AnswerReassignFailureThenSuccess();
			Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindReferral,3,4,funcAsk:text => false));
			Assert.AreEqual(1,Fake.Calls.Count);
		}

		[TestMethod]
		public void Reassign_NoOneToAsk_ShownNotThrown_NothingCounted() {
			//CLAIMS-MOVE-12 (F2): the caller's own part is written; the failure is shown in the API's words and the caller goes on.
			AnswerReassignFailureThenSuccess();
			Func<string,bool>? funcAskProgram=B.ClaimsOutsideRouted.FuncAskRetryProgram;
			Action<string>? actionShowProgram=B.ClaimsOutsideRouted.ActionShowProgram;
			List<string> listShown=new List<string>();
			B.ClaimsOutsideRouted.FuncAskRetryProgram=null;
			B.ClaimsOutsideRouted.ActionShowProgram=listShown.Add;
			try {
				Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindPlan,3,4));
			}
			finally {
				B.ClaimsOutsideRouted.FuncAskRetryProgram=funcAskProgram;
				B.ClaimsOutsideRouted.ActionShowProgram=actionShowProgram;
			}
			CollectionAssert.AreEqual(new[] { "The server failed." },listShown);
		}

		[TestMethod]
		public void Reassign_Refusal_ShownWithoutAsking() {
			Fake.AnswerProblem("reassignClaimReferences",409,"refused","Not allowed.");
			Action<string>? actionShowProgram=B.ClaimsOutsideRouted.ActionShowProgram;
			List<string> listShown=new List<string>();
			B.ClaimsOutsideRouted.ActionShowProgram=listShown.Add;
			try {
				Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindPlan,3,4,
					funcAsk:text => throw new InvalidOperationException("A refusal is not offered to retry.")));
			}
			finally {
				B.ClaimsOutsideRouted.ActionShowProgram=actionShowProgram;
			}
			CollectionAssert.AreEqual(new[] { "Not allowed.\r\n"+FakeClaimsApi.DetailUnnamed },listShown);
		}

		[TestMethod]
		public void DeleteSubscriberClaimProcs_FailedNotRetried_Thrown_SoTheSubscriberStays() {
			AnswerReassignFailureThenSuccess();
			Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(6,"Not allowed to delete: ",
				funcAsk:text => false));
			B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(6,"Not allowed to delete: ",funcAsk:text => true);
			Assert.AreEqual(2,Fake.Calls.Count);
		}
		#endregion A merge's Retry
	}
}
