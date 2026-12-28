// CLAIMS-MOVE-9 (docs/specs/claims-move-program.md, sections 4.1, 4.2, 4.5, 4.8 and 8): the claims area's writers outside the claim windows with the
// area served by the OpenPMS API (FakeClaimsApi): the merges and moves (reassignClaimReferences), a deleted procedure's rows, insurance history,
// multi-visit groups, income transfers, the family balancer's overpayments, a payment plan's delete, Database Maintenance's claim fixes, Ortho
// Auto Claims and repeat charges; with the area not served, the API is never called. No database exists in this suite: the writers whose
// program part reads the database are tested through ClaimsOutsideRouted, the others through the program's own methods. Synthetic data only.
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
	public class ClaimsOutsideApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private Dictionary<long,B.Claim> _dictClaimsDb=null!;
		private Dictionary<long,B.ClaimProc> _dictClaimProcsDb=null!;
		private int _countProcCodeRefreshes;
		private PrefsFilled _prefsFilled=null!;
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
			_dictClaimsDb=new Dictionary<long,B.Claim>();
			_dictClaimProcsDb=new Dictionary<long,B.ClaimProc>();
			_countProcCodeRefreshes=0;
			B.ClaimsAreaRouted.FuncReadClaimOverride=claimNum => _dictClaimsDb.TryGetValue(claimNum,out B.Claim? claim) ? claim : null;
			B.ClaimsOutsideRouted.FuncReadClaimProcOverride=claimProcNum => _dictClaimProcsDb.TryGetValue(claimProcNum,out B.ClaimProc? claimProc)
				? claimProc : null;
			B.ClaimsOutsideRouted.FuncRefreshProcCodesOverride=() => _countProcCodeRefreshes++;
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsOutsideRouted.FuncRefreshProcCodesOverride=null;
			B.ClaimsOutsideRouted.FuncReadClaimProcOverride=null;
			B.ClaimsAreaRouted.FuncReadClaimOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		private static long[] Nums(JsonNode? jsonNode) {
			return jsonNode!.AsArray().Select(x => (long)x!).ToArray();
		}

		private static JsonNode RowsChanged(int claims,int claimProcs,int etrans) {
			return JsonNode.Parse("{\"RowsChanged\":{\"claim\":"+claims+",\"claimproc\":"+claimProcs+",\"etrans\":"+etrans+"}}")!;
		}

		#region Merges and moves (G8)
		[TestMethod]
		public void Reassign_Served_TheKindAndNumbers_CountsClaimAndClaimProcRows() {
			Fake.AnswerJson("reassignClaimReferences",RowsChanged(2,5,1));
			long count=B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindProvider,11,12);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("Provider",(string)body["Kind"]!);
			Assert.AreEqual(11L,(long)body["FromNum"]!);
			Assert.AreEqual(12L,(long)body["IntoNum"]!);
			Assert.AreEqual(7L,count,"claim and claimproc, as Providers.Merge counts the rows of its own UPDATEs.");
		}

		[TestMethod]
		public void UpdatePlanNumForInsHist_Served_InsHistPlanWithThePatient() {
			Fake.AnswerJson("reassignClaimReferences",RowsChanged(0,1,0));
			B.ClaimProcs.UpdatePlanNumForInsHist(7,61,62);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("InsHistPlan",(string)body["Kind"]!);
			Assert.AreEqual(61L,(long)body["FromNum"]!);
			Assert.AreEqual(62L,(long)body["IntoNum"]!);
			Assert.AreEqual(7L,(long)body["PatNum"]!);
		}

		[TestMethod]
		public void SubscriberDeleted_409_TheProgramsWordsAfterItsPrefix() {
			Fake.AnswerProblem("reassignClaimReferences",409,"conflict","Subscriber has existing claims and so the subscriber cannot be deleted.");
			ApplicationException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(41,"Not allowed to delete: "));
			Assert.AreEqual("Not allowed to delete: Subscriber has existing claims and so the subscriber cannot be deleted.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("SubscriberDeleted",(string)body["Kind"]!);
			Assert.IsNull(body["IntoNum"],"No target for a deleted subscriber.");
		}
		#endregion Merges and moves (G8)

		#region Procedures (G4, G6, G7)
		[TestMethod]
		public void DeleteProcedureClaimProcs_ForcedSendsForce_RefusalIsTheProgramsException() {
			Fake.AnswerJson("deleteProcedureClaimProcs",new DeleteProcedureClaimProcsResponse { Deleted=new List<long> { 5,6 } });
			Fake.AnswerProblem("deleteProcedureClaimProcs",409,"conflict","Not allowed to delete a procedure that is attached to a claim.");
			B.ClaimsOutsideRouted.DeleteProcedureClaimProcs(31,isForce:true);
			Assert.IsTrue((bool)Fake.Calls.Single().BodyJson!["Force"]!);
			Exception ex=Assert.ThrowsExactly<Exception>(() => B.ClaimsOutsideRouted.DeleteProcedureClaimProcs(31,isForce:false));
			Assert.AreEqual("Not allowed to delete a procedure that is attached to a claim.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.IsNull(Fake.Calls[1].BodyJson!["Force"],"Not forced: the API's default, the checks run.");
		}

		[TestMethod]
		public void InsHist_Inserted_ThenDateChangedOncePerProcedure_RowsInMemoryAsTheProgramSetsThem() {
			Fake.AnswerJson("saveInsuranceHistoryClaimProcs",JsonNode.Parse("{\"Items\":[],\"Next\":null,\"ServerDateTime\":\"2026-12-17T00:00:00Z\"}")!);
			B.ClaimProcs.InsertClaimProcForInsHist(new B.Procedure { ProcNum=31,PatNum=7 },0,41);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("Inserted",(string)body["Action"]!);
			Assert.AreEqual(31L,(long)body["ProcNum"]!);
			Assert.AreEqual(41L,(long)body["InsSubNum"]!);
			DateTime date=new DateTime(2026,11,3);
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> {
				new B.ClaimProc { ClaimProcNum=5,ProcNum=31,InsSubNum=41,Status=B.ClaimProcStatus.Received },
				new B.ClaimProc { ClaimProcNum=6,ProcNum=31,InsSubNum=42,Status=B.ClaimProcStatus.Received } };
			B.ClaimProcs.UpdateClaimProcForInsHist(listClaimProcs,date,41);
			Assert.AreEqual(2,Fake.Calls.Count,"One DateChanged for the procedure.");
			Assert.AreEqual("DateChanged",(string)Fake.Calls[1].BodyJson!["Action"]!);
			Assert.AreEqual(B.ClaimProcStatus.InsHist,listClaimProcs[0].Status);
			Assert.AreEqual(B.ClaimProcStatus.Received,listClaimProcs[1].Status,"Only the subscriber's rows become InsHist.");
			Assert.IsTrue(listClaimProcs.All(x => x.ProcDate==date));
		}

		[TestMethod]
		public void MultiVisit_TheKindAndTheGroupsProcedures_NothingSentForAnEmptyGroup() {
			Fake.AnswerJson("updateMultiVisitClaims",new UpdateMultiVisitClaimsResponse { ClaimNums=new List<long> { 81 } });
			Assert.AreEqual(0,B.ClaimsOutsideRouted.UpdateMultiVisitClaims(ApiClaims.MultiVisitChanged,new long[0]).Count);
			Assert.AreEqual(0,Fake.Calls.Count);
			List<long> listClaimNums=B.ClaimsOutsideRouted.UpdateMultiVisitClaims(ApiClaims.MultiVisitUngrouped,new long[] { 31,32,31 });
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("Ungrouped",(string)body["Kind"]!);
			CollectionAssert.AreEqual(new long[] { 31,32 },Nums(body["ProcNums"]));
			CollectionAssert.AreEqual(new long[] { 81 },listClaimNums);
		}

		[TestMethod]
		public void EditAllProcedures_OnlyTheRowsChangedSinceRead() {
			List<B.ClaimProc> listClaimProcsRead=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=5,ProvNum=1,ClinicNum=2 },
				new B.ClaimProc { ClaimProcNum=6,ProvNum=1,ClinicNum=2 } };
			List<B.ClaimProc> listClaimProcs=listClaimProcsRead.Select(x => x.Copy()).ToList();
			listClaimProcs[1].ProvNum=3;
			CollectionAssert.AreEqual(new long[] { 6 },B.ClaimsOutsideRouted.GetChangedClaimProcs(listClaimProcs,listClaimProcsRead)
				.Select(x => x.ClaimProcNum).ToArray());
		}
		#endregion Procedures (G4, G6, G7)

		#region Account and payment plans (G11)
		[TestMethod]
		public void TransferClaimsPayAsTotal_Served_TheRowsMadeReadBack_ProcCodesRefreshedWhenAPlaceholderWasMade() {
			_dictClaimProcsDb[5]=new B.ClaimProc { ClaimProcNum=5,ClaimNum=81,IsTransfer=true };
			Fake.AnswerJson("transferClaimsPayAsTotal",new TransferClaimsPayAsTotalResponse {
				Inserted=new List<ClaimProc> { new ClaimProc { ClaimProcNum=5 } },ProcNumsMade=new List<long> { 31 } });
			B.ClaimTransferResult claimTransferResult=B.PaymentEdit.TransferClaimsPayAsTotal(7,new List<long> { 7,8 },"Automatic transfer of claims pay as total from income transfer.");
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual(7L,(long)body["PatNum"]!);
			Assert.AreEqual("Automatic transfer of claims pay as total from income transfer.",(string)body["LogText"]!);
			Assert.AreEqual(5L,claimTransferResult.ListClaimProcsInserted.Single().ClaimProcNum);
			Assert.AreEqual(1,_countProcCodeRefreshes);
		}

		[TestMethod]
		public void InsertInsOverpayResult_Served_TheFamilysPatientDateAndTypeSent_NumbersTaken() {
			Fake.AnswerJson("transferInsuranceOverpayments",new TransferInsuranceOverpaymentsResponse { Supplementals=new List<ClaimProc> {
				new ClaimProc { ClaimProcNum=91 } },ClaimPaymentNums=new List<long> { 71 },PayNums=new List<long> { 51 } });
			B.InsOverpayResult insOverpayResult=new B.InsOverpayResult();
			insOverpayResult.ListClaimProcSupplementals.Add(new B.ClaimProc { PatNum=8,ClaimNum=81 });
			B.Payment payment=new B.Payment { PatNum=7,PayDate=new DateTime(2026,12,1),PayType=44 };
			insOverpayResult.ListPayNumPaySplitsGroups.Add(new B.PayNumPaySplitsGroup(payment,new List<B.PaySplit>()));
			B.PaymentEdit.InsertInsOverpayResult(insOverpayResult,"Created via Insurance Overpayments within the Family Balancer tool.");
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual(8L,(long)body["PatNum"]!);
			Assert.AreEqual("2026-12-01",(string)body["PayDate"]!);
			Assert.AreEqual(44L,(long)body["PayType"]!);
			Assert.AreEqual(91L,insOverpayResult.ListClaimProcSupplementals[0].ClaimProcNum);
			Assert.AreEqual(51L,payment.PayNum);
		}

		[TestMethod]
		public void InsertInsOverpayResult_NothingToInsert_NothingSent() {
			B.PaymentEdit.InsertInsOverpayResult(new B.InsOverpayResult());
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void DetachFromPayPlan_409_TheProgramsWordsAsApplicationException() {
			Fake.AnswerProblem("detachClaimProcsFromPayPlan",409,"conflict","You cannot delete a payment plan with insurance payments attached.  Unattach the payments first.");
			ApplicationException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.DetachClaimProcsFromPayPlan(21));
			Assert.AreEqual("You cannot delete a payment plan with insurance payments attached.  Unattach the payments first.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.AreEqual(21L,(long)Fake.Calls.Single().BodyJson!["PayPlanNum"]!);
		}
		#endregion Account and payment plans (G11)

		#region Database maintenance (G12)
		[TestMethod]
		public void Maintenance_FixServed_TheChecksNameModeAndPatient_TheApisLog() {
			Fake.AnswerJson("runClaimsMaintenanceCheck",new ClaimsMaintenanceCheckResult { Check="ClaimDeleteWithNoClaimProcs",Mode="Fix",NumberFound=2,
				Log="Claims deleted due to no claimprocs: 2\r\n" });
			string log=B.DatabaseMaintenances.ClaimDeleteWithNoClaimProcs(false,B.DbmMode.Fix,7);
			Assert.AreEqual("Claims deleted due to no claimprocs: 2\r\n",log);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("ClaimDeleteWithNoClaimProcs",(string)body["Check"]!);
			Assert.AreEqual("Fix",(string)body["Mode"]!);
			Assert.AreEqual(7L,(long)body["PatNum"]!);
		}

		[TestMethod]
		public void Maintenance_Refused_ALineNamingTheCheck() {
			Fake.AnswerProblem("runClaimsMaintenanceCheck",409,"claims_owned_by_program","The program owns the claims area.");
			string log=B.DatabaseMaintenances.ClaimProcWithInvalidSubNum(true,B.DbmMode.Fix);
			StringAssert.StartsWith(log,"ClaimProcWithInvalidSubNum: ");
			StringAssert.Contains(log,"The program owns the claims area.");
		}

		[TestMethod]
		public void Maintenance_AreaTables_TheSectionOnesList() {
			Assert.IsTrue(B.ClaimsMaintenanceRouted.IsAreaTable("claimproc"));
			Assert.IsTrue(B.ClaimsMaintenanceRouted.IsAreaTable("Etrans835Attach"));
			Assert.IsFalse(B.ClaimsMaintenanceRouted.IsAreaTable("procedurelog"));
			Assert.IsFalse(B.ClaimsMaintenanceRouted.IsAreaTable("clearinghouse"),"Only LastBatchNumber is the area's.");
		}
		#endregion Database maintenance (G12)

		#region Ortho Auto Claims and repeat charges (G5)
		[TestMethod]
		public void OrthoAuto_Served_TheWindowsRowAsTheRequest_TheClaimReadBack() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=81 } } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			B.Claim claim=B.Claims.CreateClaimForOrthoProc("S",new B.PatPlan { PatPlanNum=51,PatNum=7,Relationship=B.Relat.Child },
				new B.InsPlan { PlanNum=61 },new B.InsSub { InsSubNum=62 },null!,new B.Procedure { ProcNum=31,PatNum=7 },120,new DateTime(2026,2,10),24,14);
			Assert.AreEqual(81L,claim.ClaimNum);
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("OrthoAuto",(string)body["Source"]!);
			Assert.AreEqual("S",(string)body["ClaimType"]!);
			CollectionAssert.AreEqual(new long[] { 31 },Nums(body["ProcNums"]));
			Assert.AreEqual(51L,(long)body["PatPlanNum"]!);
			Assert.AreEqual(61L,(long)body["PlanNum"]!);
			Assert.AreEqual(62L,(long)body["InsSubNum"]!);
			Assert.AreEqual("Child",(string)body["PatRelat"]!);
			Assert.AreEqual("2026-02-10",(string)body["OrthoDateBanding"]!);
			Assert.AreEqual(24,(int)body["OrthoMonthsTreat"]!);
		}

		[TestMethod]
		public void OrthoAuto_NoBandingDate_IsSaid() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=81 } } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			B.Claims.CreateClaimForOrthoProc("S",new B.PatPlan { PatPlanNum=51,PatNum=7,Relationship=B.Relat.Child },new B.InsPlan { PlanNum=61 },new B.InsSub { InsSubNum=62 },null!,
				new B.Procedure { ProcNum=31,PatNum=7 },120,DateTime.MinValue,24,14);
			JsonObject jsonObject=Fake.Calls.Single().BodyJson!.AsObject();
			Assert.IsTrue(jsonObject.TryGetPropertyValue("OrthoDateBanding",out JsonNode? jsonNode));
			Assert.IsNull(jsonNode);
		}

		///<summary>The procedure of each automatic claim kept a second estimate, without a claim: the window worked it out, and then the API again.</summary>
		[TestMethod]
		public void OrthoAuto_Served_TheEstimateIsLeftToTheApi() {
			B.ClaimProc claimProc=B.Claims.ComputeOrthoAutoEstimate(new B.Procedure { ProcNum=31,PatNum=7,ProcStatus=B.ProcStat.C },new B.Patient { PatNum=7 },new B.PatPlan { PatPlanNum=51,PatNum=7,Ordinal=1 },
				new B.InsPlan { PlanNum=61 },new B.InsSub { InsSubNum=62,PlanNum=61 },new List<B.Benefit>());
			Assert.IsNull(claimProc);
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void OrthoAuto_Refused_ApplicationExceptionInTheApisWords() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,"claim_not_made","No claim was made.");
			B.OrthoAutoClaimException ex=Assert.ThrowsExactly<B.OrthoAutoClaimException>(() => CreateOrthoClaim(NewOrthoProcedure()));
			Assert.IsTrue(ex.IsSurelyNotMade);
			StringAssert.Contains(ex.GetUserText(),"No claim was made.");
		}

		private static B.Procedure NewOrthoProcedure() {
			return new B.Procedure { ProcNum=31,PatNum=7 };
		}

		private static void CreateOrthoClaim(B.Procedure procedure) {
			B.Claims.CreateClaimForOrthoProc("P",new B.PatPlan { PatPlanNum=51 },new B.InsPlan { PlanNum=61 },new B.InsSub { InsSubNum=62 },null!,procedure,120,new DateTime(2026,2,10),24,14);
		}

		///<summary>The claim was refused: the completed procedure made for it stayed on the account, and each try added one more.</summary>
		[TestMethod]
		public void OrthoAuto_Refused_TheProcedureJustMadeIsTakenBack_OneOfAnEarlierTryStays() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,"claim_not_made","No claim was made.");
			List<long> listRemoved=new List<long>();
			bool Remove(B.Procedure procedure) {
				listRemoved.Add(procedure.ProcNum);
				return true;
			}
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,false),NewOrthoProcedure,CreateOrthoClaim,Remove);
			Assert.IsFalse(orthoAutoMade.IsMade);
			Assert.IsFalse(orthoAutoMade.IsUnknown);
			CollectionAssert.AreEqual(new long[] { 31 },listRemoved);
			string text=B.OrthoAutoClaims.GetText(new List<(string,B.OrthoAutoMade)> { ("Example, Avery",orthoAutoMade) });
			StringAssert.Contains(text,"Example, Avery: ");
			StringAssert.Contains(text,"No claim was made.");
			orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(NewOrthoProcedure(),false),() => throw new AssertFailedException("A second procedure."),CreateOrthoClaim,
				Remove);
			Assert.IsFalse(orthoAutoMade.IsMade);
			Assert.AreEqual(1,listRemoved.Count,"The one that was there before stays.");
		}

		///<summary>The procedure turns out to be on a claim when it is taken back: nobody can say that no claim was made.</summary>
		[TestMethod]
		public void OrthoAuto_Refused_TheProcedureIsOnAClaimAllTheSame_IsNotSurelyNotMade() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,"claim_not_made","No claim was made.");
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,false),NewOrthoProcedure,CreateOrthoClaim,x => false);
			Assert.IsTrue(orthoAutoMade.IsUnknown);
			Assert.IsFalse(orthoAutoMade.IsMade);
		}

		[TestMethod]
		public void OrthoAuto_Refused_AProcedureThatCannotGoStays_TheReasonIsTheClaims() {
			Fake.AnswerProblem("createClaimsFromProcedures",422,"claim_not_made","No claim was made.");
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,false),NewOrthoProcedure,CreateOrthoClaim,x => throw new ApplicationException("On a claim."));
			Assert.IsFalse(orthoAutoMade.IsUnknown);
			StringAssert.Contains(orthoAutoMade.Reason,"No claim was made.");
		}

		///<summary>The answer got lost: the claim may exist, so the procedure stays, and the next try sends the same request with the same key before it makes anything new.</summary>
		[TestMethod]
		public void OrthoAuto_TheAnswerIsLost_TheProcedureStays_TheSameRequestGoesAgain() {
			Fake.Answer("createClaimsFromProcedures",call => new FakeAnswer { IsAbort=true });
			int countMade=0;
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,false),() => { countMade++; return NewOrthoProcedure(); },CreateOrthoClaim,
				x => throw new AssertFailedException("The procedure may be on a claim."));
			Assert.IsTrue(orthoAutoMade.IsUnknown);
			StringAssert.Contains(B.OrthoAutoClaims.GetText(new List<(string,B.OrthoAutoMade)> { ("Example, Avery",orthoAutoMade) }),"may have been made");
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=81 } } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			//The first answer stays the fake's while it is the only one left: asked until the second one comes.
			orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(NewOrthoProcedure(),false),() => { countMade++; return NewOrthoProcedure(); },CreateOrthoClaim,
				x => throw new AssertFailedException("The procedure is on a claim."));
			Assert.IsTrue(orthoAutoMade.IsMade,orthoAutoMade.Reason);
			Assert.AreEqual(1,countMade);
			Assert.IsTrue(Fake.Calls.Count>=2);
			Assert.AreEqual(1,Fake.Calls.Select(x => x.Body).Distinct().Count());
			CollectionAssert.AreEqual(new[] { "opms-orthoauto31-51" },Fake.Calls.Select(x => x.IdempotencyKey).Distinct().ToList());
		}

		[TestMethod]
		public void OrthoAuto_AnEarlierTryMadeTheClaim_NothingIsMadeAgain() {
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,true),() => throw new AssertFailedException("A second procedure."),CreateOrthoClaim,
				x => throw new AssertFailedException("The procedure is on a claim."));
			Assert.IsTrue(orthoAutoMade.IsMade);
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		///<summary>What is no refusal of the API's leaves the procedure: the claim may exist.</summary>
		[DataTestMethod]
		[DataRow(422,"claim_not_made",true)]
		[DataRow(403,"forbidden",true)]
		[DataRow(409,"record_busy",false)]
		[DataRow(409,"idempotency_in_progress",false)]
		[DataRow(422,"idempotency_mismatch",false)]
		[DataRow(404,"",false)]
		[DataRow(500,"internal",false)]
		public void OrthoAuto_SurelyNotMade_OnlyAfterARefusalOfTheApis(int status,string code,bool isSurelyNotMade) {
			Fake.AnswerProblem("createClaimsFromProcedures",status,code,"Example");
			B.OrthoAutoClaimException ex=Assert.ThrowsExactly<B.OrthoAutoClaimException>(() => CreateOrthoClaim(NewOrthoProcedure()));
			Assert.AreEqual(isSurelyNotMade,ex.IsSurelyNotMade);
		}

		[TestMethod]
		public void OrthoAuto_AnAnswerWithoutAClaim_IsNotSurelyNotMade() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim>() });
			B.OrthoAutoClaimException ex=Assert.ThrowsExactly<B.OrthoAutoClaimException>(() => CreateOrthoClaim(NewOrthoProcedure()));
			Assert.IsFalse(ex.IsSurelyNotMade);
		}

		[TestMethod]
		public void RepeatCharge_TheSourceAndType_TheClaimsReadBack() {
			Fake.AnswerJson("createClaimsFromProcedures",new ClaimCreateResult { Claims=new List<Claim> { new Claim { ClaimNum=81 },new Claim { ClaimNum=82 } } });
			_dictClaimsDb[81]=new B.Claim { ClaimNum=81,ClaimStatus="W" };
			_dictClaimsDb[82]=new B.Claim { ClaimNum=82,ClaimStatus="H" };
			List<B.Claim> listClaims=B.ClaimsOutsideRouted.CreateRepeatChargeClaims(new B.Procedure { ProcNum=31,PatNum=7 },"Med");
			CollectionAssert.AreEqual(new long[] { 81,82 },listClaims.Select(x => x.ClaimNum).ToArray());
			JsonNode body=Fake.Calls.Single().BodyJson!;
			Assert.AreEqual("RepeatCharge",(string)body["Source"]!);
			Assert.AreEqual("Med",(string)body["ClaimType"]!);
		}
		#endregion Ortho Auto Claims and repeat charges (G5)

		[TestMethod]
		public void NotServed_TheProgramsCodeRuns_TheApiIsNeverCalled() {
			_isServed=false;
			//The program's own code needs the database, which this suite does not have: only that it never reaches the API is checked here.
			TryProgram(() => B.ClaimProcs.UpdatePlanNumForInsHist(7,61,62));
			TryProgram(() => B.ClaimProcs.InsertClaimProcForInsHist(new B.Procedure { ProcNum=31,PatNum=7 },61,41));
			TryProgram(() => B.ClaimProcs.UpdateClaimProcForInsHist(new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=5,ProcNum=31 } },DateTime.Today,41));
			TryProgram(() => B.PaymentEdit.TransferClaimsPayAsTotal(7,new List<long> { 7 },"text"));
			TryProgram(() => B.DatabaseMaintenances.ClaimDeleteWithNoClaimProcs(false,B.DbmMode.Fix,7));
			TryProgram(() => B.Claims.CreateClaimForOrthoProc("P",new B.PatPlan { PatPlanNum=51 },new B.InsPlan { PlanNum=61 },new B.InsSub { InsSubNum=62 },
				null!,new B.Procedure { ProcNum=31,PatNum=7 },120,new DateTime(2026,2,10),24,14));
			Assert.IsFalse(B.ClaimsMaintenanceRouted.IsFixServed(B.DbmMode.Fix));
			Assert.AreEqual(0,Fake.Calls.Count);
		}

		[TestMethod]
		public void Served_CheckModeStaysThePrograms() {
			Assert.IsFalse(B.ClaimsMaintenanceRouted.IsFixServed(B.DbmMode.Check));
			Assert.IsTrue(B.ClaimsMaintenanceRouted.IsFixServed(B.DbmMode.Fix));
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
