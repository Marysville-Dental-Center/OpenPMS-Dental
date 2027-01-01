// CLAIMS-MOVE-2 (docs/specs/claims-move-program.md, sections 4.1 and 7): the saving estimate paths with the claims area served. The program's own
// Procedures.ComputeEstimates (saveToDb true) and ComputeEstimatesForAll call recomputeClaimEstimates on the fake API (FakeClaimsApi) with the
// arguments they pass today, then read the rows back into the caller's list as the program leaves it: updated in place (the same objects),
// the patient's rows read again when a row was added, the deleted rows taken out only when asked. With the area not served, the API is never
// called. No database exists in this suite: the read-back goes through ClaimEstimatesRouted's test hooks. Synthetic data only.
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
	public class ClaimEstimatesApiTests {
		private const long PAT_NUM=7;
		private const long PROC_NUM=100;
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private FakeClaimsApi Fake => _server.Claims!;
		private List<List<long>> _listReadsForProcs=null!;
		private List<long> _listReadsForPatient=null!;
		private List<B.ClaimProc> _listClaimProcsDb=null!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			_listReadsForProcs=new List<List<long>>();
			_listReadsForPatient=new List<long>();
			_listClaimProcsDb=new List<B.ClaimProc>();
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=listProcNums => {
				_listReadsForProcs.Add(listProcNums);
				return _listClaimProcsDb.Where(x => listProcNums.Contains(x.ProcNum)).Select(x => x.Copy()).ToList();
			};
			B.ClaimEstimatesRouted.FuncReadForPatientOverride=patNum => {
				_listReadsForPatient.Add(patNum);
				return _listClaimProcsDb.Where(x => x.PatNum==patNum).Select(x => x.Copy()).ToList();
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=null;
			B.ClaimEstimatesRouted.FuncReadForPatientOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.ClaimProc Row(long claimProcNum,long procNum,double insEstTotal) {
			return new B.ClaimProc { ClaimProcNum=claimProcNum,ProcNum=procNum,PatNum=PAT_NUM,Status=B.ClaimProcStatus.Estimate,InsEstTotal=insEstTotal,PlanNum=3,
				InsSubNum=4 };
		}

		private static B.Procedure Proc(long procNum,long procNumLab=0) {
			//Made without its constructor, which reads the preferences (this suite has no database).
			B.Procedure procedure=(B.Procedure)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(B.Procedure));
			procedure.ProcNum=procNum;
			procedure.PatNum=PAT_NUM;
			procedure.ProcStatus=B.ProcStat.C;
			procedure.ProcNumLab=procNumLab;
			return procedure;
		}

		private static void ComputeEstimates(B.Procedure procedure,ref List<B.ClaimProc> listClaimProcs,bool isInitialEntry,bool isClaimProcRemoveNeeded,
			bool useProcDateOnProc,bool saveToDb=true)
		{
			B.Procedures.ComputeEstimates(procedure,PAT_NUM,ref listClaimProcs,isInitialEntry,new List<B.InsPlan>(),MakePatPlans(),new List<B.Benefit>(),
				null,null,saveToDb,40,MakeInsSubs(),isClaimProcRemoveNeeded:isClaimProcRemoveNeeded,useProcDateOnProc:useProcDateOnProc);
		}

		///<summary>The patient's current coverage as the callers pass it: one plan (3) through its subscriber (4).</summary>
		private static List<B.PatPlan> MakePatPlans() {
			return new List<B.PatPlan> { new B.PatPlan { PatPlanNum=5,PatNum=PAT_NUM,InsSubNum=4,Ordinal=1 } };
		}

		private static List<B.InsSub> MakeInsSubs() {
			return new List<B.InsSub> { new B.InsSub { InsSubNum=4,PlanNum=3 } };
		}

		[TestMethod]
		public void ComputeEstimates_Saving_TheFeeBefore_TheSecondaryClaimsUpdateInTheSameCall() {
			//CLAIMS-MOVE-11 (E5): Edit Procedure's closing passes the fee before its save; the API runs UpdateForProcFeeChange after the recompute.
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			B.Procedure procedure=Proc(PROC_NUM);
			procedure.ProcFee=120;
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			B.Procedures.ComputeEstimates(procedure,PAT_NUM,ref listClaimProcs,false,new List<B.InsPlan>(),MakePatPlans(),new List<B.Benefit>(),
				null,null,true,40,MakeInsSubs(),procFeeOldServed:100);
			JsonArray arrayOptions=Fake.Calls.Last().BodyJson!["ProcedureOptions"]!.AsArray();
			Assert.AreEqual(PROC_NUM,(long)arrayOptions.Single()!["ProcNum"]!);
			Assert.AreEqual(100m,(decimal)arrayOptions.Single()!["ProcFeeOld"]!);
			B.Procedures.ComputeEstimates(procedure,PAT_NUM,ref listClaimProcs,false,new List<B.InsPlan>(),MakePatPlans(),new List<B.Benefit>(),
				null,null,true,40,MakeInsSubs(),procFeeOldServed:120);
			Assert.IsFalse(Fake.Calls.Last().BodyJson!.AsObject().ContainsKey("ProcedureOptions"),"The fee did not change: nothing to update.");
		}

		[TestMethod]
		public void ComputeEstimates_Saving_CallsRecomputeWithItsArguments_AndUpdatesTheCallersRowsInPlace() {
			B.ClaimProc claimProcHeld=Row(11,PROC_NUM,10);
			B.ClaimProc claimProcDropped=Row(12,PROC_NUM,20);
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProcHeld,claimProcDropped };
			_listClaimProcsDb.Add(Row(11,PROC_NUM,55));
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse { Changed=new List<ClaimProc> { new ClaimProc { ClaimProcNum=11,ProcNum=PROC_NUM } },
				Deleted=new List<long> { 12 } });
			List<B.ClaimProc> listBefore=listClaimProcs;
			ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,isInitialEntry:true,isClaimProcRemoveNeeded:true,useProcDateOnProc:true);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("recomputeClaimEstimates",call.OperationId);
			JsonNode body=call.BodyJson!;
			Assert.AreEqual(PAT_NUM,(long)body["PatNum"]!);
			CollectionAssert.AreEqual(new[] { PROC_NUM },body["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray());
			Assert.IsTrue((bool)body["IsInitialEntry"]!);
			Assert.IsTrue((bool)body["IsClaimProcRemoveNeeded"]!);
			Assert.IsTrue((bool)body["UseProcDateOnProc"]!);
			Assert.AreSame(listBefore,listClaimProcs,"Nothing added: the caller keeps its list.");
			Assert.AreSame(claimProcHeld,listClaimProcs.Single(),"The deleted row left the list, as isClaimProcRemoveNeeded asks.");
			Assert.AreEqual(55,claimProcHeld.InsEstTotal,"The same object holds the database's row.");
			CollectionAssert.AreEqual(new[] { PROC_NUM },_listReadsForProcs.Single());
		}

		[TestMethod]
		public void ComputeEstimates_TaxAmtsAnswered_TheProceduresTaxInMemoryFromThem() {
			//G14 (OpenPMS-Dental-API 7897e7e): the API saves a treatment-planned procedure's sales tax estimate and answers it.
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse {
				TaxAmts=new List<RecomputeClaimEstimatesResponseTaxAmtsItem> { new RecomputeClaimEstimatesResponseTaxAmtsItem { ProcNum=PROC_NUM,TaxAmt=4.25m } } });
			B.Procedure procedure=Proc(PROC_NUM);
			procedure.ProcStatus=B.ProcStat.TP;
			ComputeEstimates(procedure,ref listClaimProcs,isInitialEntry:false,isClaimProcRemoveNeeded:false,useProcDateOnProc:false);
			Assert.AreEqual(4.25,procedure.TaxAmt);
		}

		[TestMethod]
		public void ComputeEstimates_FalseFlagsLeftOut_DeletedRowsKeptAsTheProgramKeepsThem() {
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(12,PROC_NUM,20) };
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse { Deleted=new List<long> { 12 } });
			ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,isInitialEntry:false,isClaimProcRemoveNeeded:false,useProcDateOnProc:false);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.IsFalse(body.ContainsKey("IsInitialEntry"));
			Assert.IsFalse(body.ContainsKey("IsClaimProcRemoveNeeded"));
			Assert.IsFalse(body.ContainsKey("UseProcDateOnProc"));
			Assert.AreEqual(1,listClaimProcs.Count,"Without isClaimProcRemoveNeeded the program leaves a deleted row in the caller's list.");
		}

		[TestMethod]
		public void ComputeEstimates_RowAdded_ReadsThePatientsRowsAgain() {
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			_listClaimProcsDb.Add(Row(11,PROC_NUM,10));
			_listClaimProcsDb.Add(Row(13,PROC_NUM,30));
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse { Changed=new List<ClaimProc> { new ClaimProc { ClaimProcNum=13,ProcNum=PROC_NUM } } });
			ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,false,false,false);
			CollectionAssert.AreEqual(new[] { PAT_NUM },_listReadsForPatient,"As the program's Refresh after adding an estimate.");
			CollectionAssert.AreEquivalent(new long[] { 11,13 },listClaimProcs.Select(x => x.ClaimProcNum).ToList());
		}

		[TestMethod]
		public void ComputeEstimatesForAll_OneCall_LabsLeftToTheirParents() {
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			_listClaimProcsDb.Add(Row(11,PROC_NUM,12));
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse { Changed=new List<ClaimProc> { new ClaimProc { ClaimProcNum=11,ProcNum=PROC_NUM } } });
			B.Procedures.ComputeEstimatesForAll(PAT_NUM,listClaimProcs,new List<B.Procedure> { Proc(PROC_NUM),Proc(101,procNumLab:PROC_NUM),Proc(102) },
				new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),40,new List<B.InsSub>());
			FakeClaimsApi.Call call=Fake.Calls.Single();
			CollectionAssert.AreEqual(new[] { PROC_NUM,102L },call.BodyJson!["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray());
			Assert.AreEqual(12,listClaimProcs.Single().InsEstTotal);
		}

		[TestMethod]
		public void ComputeEstimatesForAll_WithLabsKept_SendsThemToo() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			B.Procedures.ComputeEstimatesForAll(PAT_NUM,new List<B.ClaimProc>(),new List<B.Procedure> { Proc(PROC_NUM),Proc(101,procNumLab:PROC_NUM) },
				new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),40,new List<B.InsSub>(),doSkipCanadaLabFees:false);
			CollectionAssert.AreEqual(new[] { PROC_NUM,101L },Fake.Calls.Single().BodyJson!["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray());
		}

		[TestMethod]
		public void Refused_TheApisProblemReachesTheCaller_NothingWrittenHere() {
			Fake.AnswerProblem("recomputeClaimEstimates",409,ApiClaims.CodeClaimsOwnedByProgram,"The program owns the claims area.");
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,false,false,false));
			Assert.AreEqual(ApiClaims.CodeClaimsOwnedByProgram,ex.Code);
			Assert.AreEqual(0,_listReadsForProcs.Count+_listReadsForPatient.Count);
		}

		[TestMethod]
		public void NotServed_OrNotSaving_TheApiIsNeverCalled() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			RunsTheProgramsCode(() => ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,false,false,false));
			RunsTheProgramsCode(() => B.Procedures.ComputeEstimatesForAll(PAT_NUM,new List<B.ClaimProc>(),new List<B.Procedure> { Proc(PROC_NUM) },
				new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),40,new List<B.InsSub>()));
			Assert.AreEqual(0,Fake.Calls.Count,"The program's own code ran: the API was not called.");
		}

		#region CLAIMS-MOVE-8: the callers' arguments (G13) and the preview
		[TestMethod]
		public void Recompute_OrthoAutoClaims_OnePlan_IsForOrtho_IgnoreExisting() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			B.Procedures.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,true,new List<B.InsPlan>(),MakePatPlans(),new List<B.Benefit>(),
				null,null,true,40,MakeInsSubs(),isForOrtho:true);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			CollectionAssert.AreEqual(new[] { 3L },body["PlanNums"]!.AsArray().Select(x => (long)x!).ToArray(),"The one plan Ortho Auto Claims passes.");
			Assert.IsTrue((bool)body["IsForOrtho"]!);
			Assert.IsTrue((bool)body["IgnoreExistingClaimProcs"]!,"An empty claim procedure list, as Ortho Auto Claims passes.");
			Assert.IsFalse(body.ContainsKey("History"));
			Assert.IsFalse(body.ContainsKey("Cumulative"));
		}

		[TestMethod]
		public void Recompute_NoCoverage_EmptyPlanNums_CurrentPlans_Null() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			B.Procedures.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,false,new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),
				null,null,true,40,new List<B.InsSub>());
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.AreEqual(0,body["PlanNums"]!.AsArray().Count,"An interface message's procedure passes empty plan lists: none.");
			Assert.IsFalse(body.ContainsKey("IgnoreExistingClaimProcs"),"The caller's list holds the procedure's row.");
			listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,false,false,false);
			Assert.IsFalse(Fake.Calls.Last().BodyJson!.AsObject().ContainsKey("PlanNums"),"The patient's current plans: left out.");
		}

		[TestMethod]
		public void Recompute_HistoryAndLoopList_CumulativeInTheLoopsOrder_HistoryDate_OwnHistoryExcluded() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { Row(11,PROC_NUM,10) };
			List<B.ClaimProcHist> listHist=new List<B.ClaimProcHist> { new B.ClaimProcHist { ProcNum=90 } };
			List<B.ClaimProcHist> listLoop=new List<B.ClaimProcHist> { new B.ClaimProcHist { ProcNum=98 },new B.ClaimProcHist { ProcNum=99 },
				new B.ClaimProcHist { ProcNum=98 } };
			B.ClaimEstimatesRouted.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,false,false,false,MakePatPlans(),MakeInsSubs(),listHist,listLoop,
				dateHistory:new DateTime(2026,11,20));
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			CollectionAssert.AreEqual(new[] { 98L,99L,PROC_NUM },body["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray(),
				"The loop list's procedures before this one, in their order.");
			Assert.IsTrue((bool)body["Cumulative"]!);
			Assert.IsTrue((bool)body["History"]!);
			Assert.IsTrue((bool)body["ExcludeOwnHistory"]!,"The caller's history holds none of their own rows.");
			Assert.AreEqual("2026-11-20",(string)body["HistoryDate"]!);
			CollectionAssert.AreEqual(new[] { 98L,99L,PROC_NUM },_listReadsForProcs.Single(),"Their rows read back too.");
			listHist.Add(new B.ClaimProcHist { ProcNum=PROC_NUM });
			B.ClaimEstimatesRouted.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,false,false,false,MakePatPlans(),MakeInsSubs(),listHist,null);
			JsonObject body2=Fake.Calls.Last().BodyJson!.AsObject();
			Assert.IsTrue((bool)body2["History"]!);
			Assert.IsFalse(body2.ContainsKey("ExcludeOwnHistory"),"The procedure's own rows are in the caller's history.");
			Assert.IsFalse(body2.ContainsKey("Cumulative"));
			Assert.IsFalse(body2.ContainsKey("HistoryDate"),"Today: left out.");
		}

		///<summary>A procedure added in the Chart to a patient with planned ones: the caller's list is empty, as the new procedure has no estimate yet,
		///but the ones before it in the call have theirs. IgnoreExistingClaimProcs goes for the whole call, so with it each of them got a second
		///estimate, which then stopped their claim (2026-12-21).</summary>
		[TestMethod]
		public void Recompute_NewProcedureAfterPlannedOnes_TheirEstimatesAreNotIgnored() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			List<B.ClaimProcHist> listLoop=new List<B.ClaimProcHist> { new B.ClaimProcHist { ProcNum=98 },new B.ClaimProcHist { ProcNum=99 } };
			B.ClaimEstimatesRouted.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,true,false,false,MakePatPlans(),MakeInsSubs(),
				new List<B.ClaimProcHist>(),listLoop);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			CollectionAssert.AreEqual(new[] { 98L,99L,PROC_NUM },body["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray());
			Assert.IsFalse(body.ContainsKey("IgnoreExistingClaimProcs"),"The planned procedures have estimates: the API must look at them.");
			listClaimProcs=new List<B.ClaimProc>();
			B.ClaimEstimatesRouted.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,true,false,false,MakePatPlans(),MakeInsSubs(),
				new List<B.ClaimProcHist>(),new List<B.ClaimProcHist>());
			Assert.IsTrue((bool)Fake.Calls.Last().BodyJson!["IgnoreExistingClaimProcs"]!,"Alone in the call: as the caller's empty list says.");
		}

		[TestMethod]
		public void Preview_NotSaving_TheWindowsProcedureAndRows_TheAnswerAsTheProgramLeavesTheList() {
			B.ClaimProc claimProcHeld=Row(11,PROC_NUM,10);
			B.ClaimProc claimProcDropped=Row(12,PROC_NUM,20);
			claimProcDropped.PlanNum=8;
			B.ClaimProc claimProcOther=Row(13,PROC_NUM+1,30);
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProcHeld,claimProcDropped,claimProcOther };
			Fake.AnswerJson("previewClaimEstimates",new ClaimEstimatePreview { Items=new List<ClaimEstimatePreviewItemsItem> {
				new ClaimEstimatePreviewItemsItem { ProcIndex=0,ProcNum=PROC_NUM,ClaimProcs=new List<ClaimProc> {
					new ClaimProc { ClaimProcNum=11,ProcNum=PROC_NUM,PlanNum=3,InsSubNum=4,Status="Estimate",InsEstTotal=44.5m,EstimateNote="Synthetic note" },
					new ClaimProc { ClaimProcNum=0,ProcNum=PROC_NUM,PlanNum=6,InsSubNum=7,Status="Estimate",InsEstTotal=12m } } } } });
			B.Procedure procedure=Proc(PROC_NUM);
			procedure.ProcFee=150;
			B.Procedures.ComputeEstimates(procedure,PAT_NUM,ref listClaimProcs,false,new List<B.InsPlan>(),MakePatPlans(),new List<B.Benefit>(),
				null,null,false,40,MakeInsSubs());
			FakeClaimsApi.Call call=Fake.Calls.Single();
			Assert.AreEqual("previewClaimEstimates",call.OperationId);
			Assert.AreEqual("/claimprocs/Preview",call.Path);
			JsonObject body=call.BodyJson!.AsObject();
			JsonNode procedureItem=body["Procedures"]!.AsArray().Single()!;
			Assert.AreEqual(PROC_NUM,(long)procedureItem["ProcNum"]!);
			Assert.AreEqual(150m,(decimal)procedureItem["Procedure"]!["ProcFee"]!,"The window's fee, not the stored one.");
			Assert.AreEqual("C",(string)procedureItem["Procedure"]!["ProcStatus"]!);
			CollectionAssert.AreEqual(new[] { 11L,12L },body["ClaimProcs"]!.AsArray().Select(x => (long)x!["ClaimProcNum"]!).ToArray(),
				"The window's rows of the procedure.");
			Assert.AreEqual(0,(int)body["ClaimProcs"]![0]!["ProcIndex"]!);
			Assert.IsFalse(body.ContainsKey("History"));
			Assert.AreSame(claimProcHeld,listClaimProcs[0],"Updated in place.");
			Assert.AreEqual(44.5,claimProcHeld.InsEstTotal);
			Assert.AreEqual("Synthetic note",claimProcHeld.EstimateNote);
			Assert.IsTrue(claimProcDropped.DoDelete,"A current estimate row the answer left out is marked, as saveToDb false marks it.");
			Assert.IsFalse(claimProcOther.DoDelete,"Another procedure's row is left alone.");
			B.ClaimProc claimProcNew=listClaimProcs.Single(x => x.ClaimProcNum==0);
			Assert.AreEqual(6L,claimProcNew.PlanNum);
			Assert.AreEqual(B.ClaimProcStatus.Estimate,claimProcNew.Status);
			Assert.AreEqual(12d,claimProcNew.InsEstTotal);
			Assert.AreEqual(PROC_NUM,claimProcNew.ProcNum);
		}

		[TestMethod]
		public void Preview_LoopListAndHistory_Cumulative_AnUnsavedProcedure() {
			Fake.AnswerJson("previewClaimEstimates",new ClaimEstimatePreview { Items=new List<ClaimEstimatePreviewItemsItem> {
				new ClaimEstimatePreviewItemsItem { ProcIndex=0,ProcNum=98,ClaimProcs=new List<ClaimProc>() },
				new ClaimEstimatePreviewItemsItem { ProcIndex=1,ProcNum=null,ClaimProcs=new List<ClaimProc> {
					new ClaimProc { ClaimProcNum=0,PlanNum=3,InsSubNum=4,Status="Estimate",InsEstTotal=9m } } } } });
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc>();
			B.ClaimEstimatesRouted.PreviewEstimates(Proc(0),PAT_NUM,listClaimProcs,true,false,false,MakePatPlans(),new List<B.ClaimProcHist>(),
				new List<B.ClaimProcHist> { new B.ClaimProcHist { ProcNum=98 } });
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			JsonArray jsonArrayProcs=body["Procedures"]!.AsArray();
			Assert.AreEqual(98L,(long)jsonArrayProcs[0]!["ProcNum"]!);
			Assert.IsNull(jsonArrayProcs[1]!["ProcNum"],"An unsaved procedure goes whole.");
			Assert.IsTrue((bool)jsonArrayProcs[1]!["IsInitialEntry"]!);
			Assert.IsTrue((bool)body["Cumulative"]!);
			Assert.IsTrue((bool)body["History"]!);
			Assert.AreEqual(9d,listClaimProcs.Single().InsEstTotal);
		}

		///<summary>FB-4e (staff report, 2026-12-19: Treatment Plan stopped with "The request is not valid"): a procedure and an estimate row with
		///empty keys (0: no appointment, clinic, priority, payment...) go with those keys left out, never as 0, which the API refuses ("a key, or
		///null"); the keys that are set go as they are.</summary>
		[TestMethod]
		public void Preview_EmptyKeys_LeftOut_NeverZero() {
			Fake.AnswerJson("previewClaimEstimates",new ClaimEstimatePreview { Items=new List<ClaimEstimatePreviewItemsItem>() });
			B.Procedure procedure=Proc(PROC_NUM);
			procedure.AptNum=0;
			procedure.PlannedAptNum=0;
			procedure.Priority=0;
			procedure.Dx=0;
			procedure.ClinicNum=0;
			procedure.ProvNum=5;
			B.ClaimProc claimProc=Row(11,PROC_NUM,10);
			claimProc.ClaimPaymentNum=0;
			claimProc.PayPlanNum=0;
			B.ClaimEstimatesRouted.PreviewEstimates(procedure,PAT_NUM,new List<B.ClaimProc> { claimProc },false,false,false,MakePatPlans(),null,null);
			JsonObject body=Fake.Calls.Single().BodyJson!.AsObject();
			JsonObject jsonProcedure=body["Procedures"]![0]!["Procedure"]!.AsObject();
			JsonObject jsonClaimProc=body["ClaimProcs"]![0]!.AsObject();
			foreach(string name in new[] { "AptNum","PlannedAptNum","Priority","Dx","ClinicNum" }) {
				Assert.IsFalse(jsonProcedure.ContainsKey(name),name+" is empty: left out.");
			}
			Assert.AreEqual(5L,(long)jsonProcedure["ProvNum"]!);
			Assert.IsFalse(jsonClaimProc.ContainsKey("ClaimPaymentNum"));
			Assert.IsFalse(jsonClaimProc.ContainsKey("PayPlanNum"));
			foreach(JsonObject jsonObject in new[] { jsonProcedure,jsonClaimProc }) {
				foreach(KeyValuePair<string,JsonNode?> pair in jsonObject) {
					bool isZeroKey=(pair.Key.EndsWith("Num",StringComparison.Ordinal) || pair.Key=="Priority" || pair.Key=="Dx" || pair.Key=="Prognosis")
						&& pair.Value is JsonValue jsonValue && jsonValue.TryGetValue(out long value) && value==0;
					Assert.IsFalse(isZeroKey,pair.Key+" is sent as 0.");
				}
			}
		}

		///<summary>A procedure read through the API says beside its columns whether its lingual surface is a Class V. The API refuses that in a preview: Edit Claim Procedure could then save nothing.</summary>
		[TestMethod]
		public void Preview_AProcedureReadThroughTheApi_WithoutItsClassVMark() {
			foreach(bool isLingualClassV in new[] { false,true }) {
				B.Procedure procedure=Proc(PROC_NUM);
				procedure.IsLingualClassV=isLingualClassV;
				ClaimEstimatePreviewRequest claimEstimatePreviewRequest=B.ClaimEstimatesRouted.MakePreviewRequest(procedure,PAT_NUM,new List<B.ClaimProc>(),false,false,null,null,out _);
				Assert.IsNull(claimEstimatePreviewRequest.Procedures.Single().Procedure.IsLingualClassV);
			}
		}

		///<summary>FB-4e: a refused preview (it saves nothing) leaves the caller's rows as they were, the estimates last saved, and the program goes
		///on: one notice in the API's words, never an exception (Treatment Plan closed the program).</summary>
		[TestMethod]
		public void Preview_Refused_TheRowsAsSaved_ANotice_NoException() {
			Fake.AnswerProblem("previewClaimEstimates",400,"validation_failed","The request is not valid");
			List<string> listShown=new List<string>();
			B.ClaimEstimatesRouted.ActionShowPreviewFailure=text => listShown.Add(text);
			try {
				B.ClaimProc claimProc=Row(11,PROC_NUM,10);
				List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProc };
				B.ClaimEstimatesRouted.PreviewEstimates(Proc(PROC_NUM),PAT_NUM,listClaimProcs,false,false,false,MakePatPlans(),null,null);
				Assert.AreEqual(1,listClaimProcs.Count);
				Assert.AreEqual(10d,claimProc.InsEstTotal,"The estimate as saved.");
				Assert.IsFalse(claimProc.DoDelete);
				Assert.AreEqual(1,listShown.Count);
				StringAssert.Contains(listShown[0],"The request is not valid");
			}
			finally {
				B.ClaimEstimatesRouted.ActionShowPreviewFailure=null;
			}
		}

		[TestMethod]
		public void Preview_NoCoverage_NothingSent_EstimatesMarked() {
			B.ClaimProc claimProc=Row(11,PROC_NUM,10);
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProc };
			B.Procedures.ComputeEstimates(Proc(PROC_NUM),PAT_NUM,ref listClaimProcs,false,new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),
				null,null,false,40,new List<B.InsSub>(),isClaimProcRemoveNeeded:true);
			Assert.AreEqual(0,Fake.Calls.Count);
			Assert.IsTrue(claimProc.DoDelete);
			Assert.AreEqual(0,listClaimProcs.Count,"Taken out with isClaimProcRemoveNeeded.");
		}

		[TestMethod]
		public void SaveBeforeEstimates_NotServed_NothingSaved() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(B.ClaimEstimatesRouted.SaveBeforeEstimates(Proc(PROC_NUM),Proc(PROC_NUM)));
		}
		#endregion CLAIMS-MOVE-8: the callers' arguments (G13) and the preview

		///<summary>The program's own code reads the preferences and the database, which this suite has none of: it may stop there; whatever it does, it
		///never calls the API.</summary>
		private static void RunsTheProgramsCode(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException)) {
				Console.WriteLine("The program's own estimate code stopped without a database: "+ex.GetType().Name);
			}
		}
	}
}
