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
			B.Procedures.ComputeEstimates(procedure,PAT_NUM,ref listClaimProcs,isInitialEntry,new List<B.InsPlan>(),new List<B.PatPlan>(),new List<B.Benefit>(),
				null,null,saveToDb,40,new List<B.InsSub>(),isClaimProcRemoveNeeded:isClaimProcRemoveNeeded,useProcDateOnProc:useProcDateOnProc);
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
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			RunsTheProgramsCode(() => ComputeEstimates(Proc(PROC_NUM),ref listClaimProcs,false,false,false,saveToDb:false));
			Assert.AreEqual(0,Fake.Calls.Count,"The program's own code ran: the API was not called.");
		}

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
