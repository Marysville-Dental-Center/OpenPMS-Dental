// CLAIMS-MOVE-12 (docs/port-notes/CLAIMS-MOVE-12.md; docs/specs/claims-move-program.md, section 8): the claims move's step-by-step review, group
// (b), wrong calls and lost values: with the claims area served by the OpenPMS API (FakeClaimsApi) each writer sends what the program's code
// writes. deleteClaimProc's two cases (G32), the automatic deposit of a new insurance payment, Claims to Send's Retry key, Request Benefits'
// Cancel and the Treatment Plan's frequency branch through the fakes; Edit Procedure's previews, Do Not Bill to Ins, the ERA window's Batch, the
// later claims' heading, a tracking entry's refusal and Edit Claim's log through the order of their source (switch false: the program's own code
// in the else branch). No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ClaimsReviewFailureTests;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsReviewCallsTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private List<string> _listShown=null!;
		private Action<string>? _actionShowProgramOld;
		private PrefsFilled _prefsFilled=null!;
		private FakeClaimsApi Fake => _server.Claims!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();//a new Procedure asks for one, also when this class runs first
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
			_listShown=new List<string>();
			_actionShowProgramOld=B.ClaimsOutsideRouted.ActionShowProgram;
			B.ClaimsOutsideRouted.ActionShowProgram=_listShown.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			_prefsFilled.Dispose();
			B.ClaimsOutsideRouted.ActionShowProgram=_actionShowProgramOld;
			B.ClaimsLeftoversRouted.FuncReadEtransOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		#region F14 to F16: Edit Procedure
		[TestMethod]
		public void ProcEdit_CodeChangeRevert_APreviewWhenServed_TheRefreshOnlyWhenSaved() {
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEdit.cs"),"private void butChange_Click(");
			string revert=body.Substring(body.IndexOf("_procedure=procedureOld;",StringComparison.Ordinal));
			revert=revert.Substring(0,revert.IndexOf("#endregion",StringComparison.Ordinal));
			StringAssert.Contains(revert,"null,null,IsEstimateSavedWhileOpen(),","F14: no saving recompute after the served ClearClaimProcs.");
			Assert.IsFalse(revert.Contains("null,null,true,"),"F14");
			AssertBefore(revert,"if(IsEstimateSavedWhileOpen()) {","_listClaimProcs=ReadClaimProcs();");
			AssertBefore(body,"if(IsEstimateSavedWhileOpen()) {//CLAIMS-MOVE-12 (F15)","double sumWriteoff=ClaimProcs.ProcWriteoff(_listClaimProcs");
			StringAssert.Contains(body,"FillIns(IsEstimateSavedWhileOpen());");
		}

		[TestMethod]
		public void ProcEdit_EveryPreviewRefill_KeepsTheWindowsList_WhenServed() {
			string source=ReadSource("OpenPmsDental","Forms","FormProcEdit.cs");
			foreach(string signature in new[] { "private void textProcFee_Validating(","private void butChange_Click(","private void checkNoBillIns_Click(" }) {
				string body=MethodBody(source,signature);
				StringAssert.Contains(body,"FillIns(IsEstimateSavedWhileOpen());",signature);
				Assert.IsFalse(Regex.IsMatch(body,@"\tFillIns\(\);"),signature+" refills from the database only through FillIns(true) when saved.");
			}
			string bodyDoubleClick=MethodBody(source,"private void gridIns_CellDoubleClick(");
			StringAssert.Contains(bodyDoubleClick,"IsClaimProcWindowSaved(claimProc)","F15: a preview's row edited in memory.");
			AssertBefore(bodyDoubleClick,"if(!IsEstimateSavedWhileOpen() && !formClaimProc.IsChangedElsewhere) {","FillIns(false);");
			string sourceMove=ReadSource("OpenPmsDental","Forms","FormProcEdit.ClaimsMove.cs");
			StringAssert.Contains(MethodBody(sourceMove,"private static bool IsClaimProcWindowSaved("),
				"return !IsClaimsAreaServedNow() || claimProc.ClaimProcNum!=0;");
		}

		[TestMethod]
		public void ProcEdit_DoNotBillIns_ServedSavesTheStoredEstimates_TheProgramsOrderKept() {
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEdit.cs"),"private void checkNoBillIns_Click(");
			AssertBefore(body,"_procedureOld.NoBillIns=_procedure.NoBillIns;","Procedures.ComputeEstimates(_procedure,");
			AssertBefore(body,"Procedures.ComputeEstimates(_procedure,","RecomputeAfterNoBillInsRouted();");
			AssertBefore(body,"RecomputeAfterNoBillInsRouted();","FillIns(IsEstimateSavedWhileOpen());");
			AssertBefore(body,"SaveNoBillInsRouted(_listClaimProcs[i]);","ClaimProcs.Update(_listClaimProcs[i]);");//CLAIMS-MOVE-13 (S11)
			string bodyRecompute=MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEdit.ClaimsMove.cs"),"private void RecomputeAfterNoBillInsRouted(");
			AssertBefore(bodyRecompute,"if(!IsClaimsAreaServedNow()) {","ClaimEstimatesRouted.ComputeEstimates(");
			StringAssert.Contains(bodyRecompute,"_listClaimProcs.Where(x => x.ClaimProcNum!=0).Select(x => x.Copy())","The window's list keeps the preview.");
			StringAssert.Contains(bodyRecompute,"catch(OpenPmsDentalBusiness.Api.ApiException ex) {");
		}

		[TestMethod]
		public void ProcEdit_TheStoredEstimatesRecompute_OneCall_TheProcedureAsTheClickComputes() {
			Fake.AnswerJson("recomputeClaimEstimates",new RecomputeClaimEstimatesResponse());
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=x => new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=5,ProcNum=31,NoBillIns=true } };
			try {
				List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=5,ProcNum=31,NoBillIns=true } };
				B.ClaimEstimatesRouted.ComputeEstimates(new B.Procedure { ProcNum=31,PatNum=7,ProcStatus=B.ProcStat.C },7,ref listClaimProcs,false,false,false,
					new List<B.PatPlan>(),new List<B.InsSub>());
				FakeClaimsApi.Call call=Fake.Calls.Single();
				Assert.AreEqual("recomputeClaimEstimates",call.OperationId);
				CollectionAssert.AreEqual(new long[] { 31 },call.BodyJson!["ProcNums"]!.AsArray().Select(x => (long)x!).ToArray());
			}
			finally {
				B.ClaimEstimatesRouted.FuncReadForProcsOverride=null;
			}
		}
		#endregion F14 to F16

		#region F17: deleteClaimProc's two cases (G32)
		[TestMethod]
		public void DeleteClaimProc_TheCallersCase_InTheQuery() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.Answer("deleteClaimProc",call => new FakeAnswer { Status=204,Body="" });
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=6 },"\"4\"");
			Fake.Answer("deleteClaimProc",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=5 },out _,ApiClaims.ContextNewProcedureCancel));
			Assert.IsTrue(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=6 },out _,ApiClaims.ContextClaimProcWindow));
			List<FakeClaimsApi.Call> listDeletes=Fake.Calls.Where(x => x.OperationId=="deleteClaimProc").ToList();
			Assert.AreEqual("?Context=NewProcedureCancel",listDeletes[0].Query);
			Assert.AreEqual("?Context=ClaimProcWindow",listDeletes[1].Query);
		}

		[TestMethod]
		public void DeleteClaimProc_ClaimProcWindow_Refused_TheApisWords_TheWindowStaysOpen() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerProblem("deleteClaimProc",409,"conflict","Not allowed to delete the last procedure from a claim.  The entire claim would have to be deleted.");
			Assert.IsFalse(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=5 },out string errorText,ApiClaims.ContextClaimProcWindow));
			Assert.AreEqual("Not allowed to delete the last procedure from a claim.  The entire claim would have to be deleted.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimProc.cs"),"private void butDelete_Click(");
			AssertBefore(body,"ClaimProcs.IsInsWriteOffEditAuthorized(_claimProc","OpenPmsDentalBusiness.Api.ApiClaims.ContextClaimProcWindow");
			AssertBefore(body,"OpenPmsDentalBusiness.Api.ApiClaims.ContextClaimProcWindow","MessageBox.Show(errorText);\r\n\t\t\t\t\treturn;");
			AssertBefore(body,"MessageBox.Show(errorText);","ClaimProcs.DeleteAfterValidating(_claimProc);");
			string bodyCancel=MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEdit.ClaimsMove.cs"),"private static void DeleteClaimProcRouted(");
			StringAssert.Contains(bodyCancel,"OpenPmsDentalBusiness.Api.ApiClaims.ContextNewProcedureCancel");
		}
		#endregion F17

		#region F21: the Treatment Plan module's frequency branch
		[TestMethod]
		public void TreatPlan_FrequencyBranch_EveryProcedureAsOfItsDate_UseProcDateOnProc() {
			List<B.Procedure> listProcedures=new List<B.Procedure> { new B.Procedure { ProcNum=31,PatNum=7 },new B.Procedure { ProcNum=32,PatNum=7 } };
			Dictionary<long,DateTime> dictDates=new Dictionary<long,DateTime> { { 31,new DateTime(2026,12,17) },{ 32,new DateTime(2027,1,5) } };
			RecomputeClaimEstimatesRequest request=B.ClaimEstimatesRouted.MakeTreatPlanRequest(7,listProcedures,x => dictDates[x.ProcNum],
				useProcDateOnProc:true);
			Assert.IsTrue(request.UseProcDateOnProc==true);
			CollectionAssert.AreEqual(new[] { "2026-12-17","2027-01-05" },request.ProcedureOptions!.Select(x => x.EstimateDate!.Value.ToString("yyyy-MM-dd",
				System.Globalization.CultureInfo.InvariantCulture)).ToArray());
			RecomputeClaimEstimatesRequest requestOther=B.ClaimEstimatesRouted.MakeTreatPlanRequest(7,listProcedures,x => null);
			Assert.IsNull(requestOther.UseProcDateOnProc,"The other branch as before.");
			Assert.IsNull(requestOther.ProcedureOptions);
			string source=ReadSource("OpenPmsDentalBusiness","Db Multi Table","TreatmentPlanModules.cs");
			StringAssert.Contains(source,"x => tpEstimateDates.GetDateAsOf(x),useProcDateOnProc:true);");
			StringAssert.Contains(source,"x => tpEstimateDates.IsOnScheduledAppointment(x) ? tpEstimateDates.GetDateAsOf(x) : (DateTime?)null);");
		}
		#endregion F21

		#region F25: a new insurance payment's automatic deposit (CLAIMS-MOVE-13, S7: on the create)
		[TestMethod]
		public void ClaimPaymentInsert_OnADeposit_OneCreateWithTheDeposit() {
			Fake.AnswerJson("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90,DepositNum=33 });
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,17),CheckAmt=80,DepositNum=33 };
			Assert.AreEqual(90L,B.ClaimPaymentsRouted.Insert(claimPayment));
			CollectionAssert.AreEqual(new[] { "createClaimPayment" },Fake.Calls.Select(x => x.OperationId).ToArray());
			Assert.AreEqual(33L,(long)Fake.Calls.Single().BodyJson!["DepositNum"]!);
			Assert.AreEqual(33L,claimPayment.DepositNum);
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void ClaimPaymentInsert_NoDeposit_NoUpdate() {
			Fake.AnswerJson("createClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
			Assert.AreEqual(90L,B.ClaimPaymentsRouted.Insert(new B.ClaimPayment { CheckAmt=80 }));
			Assert.AreEqual(1,Fake.Calls.Count);
		}

		[TestMethod]
		public void ClaimPaymentInsert_OnADeposit_Refused_NothingMade_TheProgramsException() {
			Fake.AnswerProblem("createClaimPayment",422,"unprocessable","The deposit's amount no longer matches.");
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckAmt=80,DepositNum=33 };
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Insert(claimPayment));
			Assert.AreEqual("The deposit's amount no longer matches.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.AreEqual(0L,claimPayment.ClaimPaymentNum);
			Assert.AreEqual(1,Fake.Calls.Count,"No follow-up update.");
		}
		#endregion F25

		#region F26: Claims to Send's Retry key
		[TestMethod]
		public void Retry_TheRowsOwnKey_AsTheIdempotencyKey() {
			Fake.AnswerJson("retryClaim",new Claim { ClaimNum=81 });
			_server.ClearRequests();
			Assert.IsTrue(B.ClaimsSendRouted.Retry(81,null,out string message,"retry-81-501-1"));
			Assert.AreEqual("",message);
			RecordedRequest recordedRequest=_server.GetRequests().Single(x => x.PathAndQuery.Contains("/Retry",StringComparison.Ordinal));
			Assert.AreEqual("retry-81-501-1",recordedRequest.GetHeader("Idempotency-Key"));
			string source=ReadSource("OpenPmsDentalBusiness","Eclaims","OpenPmsApiClaimsToSend.Retry.cs");
			StringAssert.Contains(source,"ClaimsSendRouted.Retry(claimNum,claimRetry.ChannelSent,out message,claimRetry.Key,claimRetry.DeliveryNum);");
			Assert.IsNull(Fake.Calls.Single().BodyJson!["DeliveryNum"],"No delivery named: the claim's latest.");
			Assert.IsTrue(B.ClaimsSendRouted.Retry(81,null,out _,"retry-81-501-2",deliveryNum:501));
			Assert.AreEqual(501L,(long)Fake.Calls.Last().BodyJson!["DeliveryNum"]!,"CLAIMS-MOVE-13 (S15): the delivery the window showed.");
		}
		#endregion F26

		#region F27: the ERA window's Batch
		[TestMethod]
		public void EraBatch_Served_FindsTheClaimWithoutDetachingAgain() {
			string bodyBatch=MethodBody(ReadSource("OpenPmsDental","Forms","FormEtrans835Edit.ClaimsMove.cs"),"private bool FinalizeBatchRouted(");
			AssertBefore(bodyBatch,"ClaimsEraRouted.FinalizeBatchPartial(","_x835.GetClaimsForFinalization(isDetachingSkippedPreauths:false)");
			Assert.AreEqual(1,bodyBatch.Split("GetClaimsForFinalization(").Length-1,"Nothing else that would detach them; with the ERA read through the API its claims are in the answer.");
			string bodyFind=MethodBody(ReadSource("OpenPmsDentalBusiness","X12","X835.cs"),"public List<Claim> GetClaimsForFinalization(");
			StringAssert.Contains(bodyFind,"i<listSkippedPreauths.Count && isDetachingSkippedPreauths;i++");
		}
		#endregion F27

		#region F28: Request Benefits' Cancel
		[TestMethod]
		public void RequestBenefits_Cancelled_NoReadBack_ThePendingNote() {
			int countReads=0;
			B.ClaimsLeftoversRouted.FuncReadEtransOverride=x => {
				countReads++;
				return null;
			};
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			Fake.AnswerJson("requestEligibility",new RequestEligibilityResponse { EtransNum=801,AckEtransNum=802,X12="ISA*00*synthetic~" });
			Assert.IsNull(B.ClaimsLeftoversRouted.RequestBenefits(12,new B.InsPlan { PlanNum=5 },new B.InsSub { InsSubNum=6 },null,0,out string error,
				cancellationTokenSource.Token));
			Assert.AreEqual(B.Eclaims.OpenPmsApiClearinghouse.MessagePending,error);
			Assert.AreEqual(0,countReads,"No database command after a Cancel.");
		}

		[TestMethod]
		public void RequestBenefits_CancelledWhileWaiting_NoReadBack_NotCancelled_ReadBack() {
			int countReads=0;
			B.ClaimsLeftoversRouted.FuncReadEtransOverride=x => {
				countReads++;
				return null;
			};
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			Fake.Answer("requestEligibility",call => {
				cancellationTokenSource.Cancel();
				return new FakeAnswer { Status=200,Body="{\"EtransNum\":801,\"AckEtransNum\":802,\"Pending\":false,\"X12\":\"ISA*00*synthetic~\"}" };
			});
			Assert.IsNull(B.ClaimsLeftoversRouted.RequestBenefits(12,new B.InsPlan { PlanNum=5 },new B.InsSub { InsSubNum=6 },null,0,out string error,
				cancellationTokenSource.Token));
			Assert.AreEqual(B.Eclaims.OpenPmsApiClearinghouse.MessagePending,error);
			Assert.AreEqual(0,countReads);
			Fake.AnswerJson("requestEligibility",new RequestEligibilityResponse { EtransNum=801,AckEtransNum=802,X12="ISA*00*synthetic~" });
			Assert.IsNotNull(B.ClaimsLeftoversRouted.RequestBenefits(12,new B.InsPlan { PlanNum=5 },new B.InsSub { InsSubNum=6 },null,0,out _));
			Assert.AreEqual(2,countReads,"The 270 and its answer read back, as before.");
			StringAssert.Contains(ReadSource("OpenPmsDentalBusiness","Eclaims","x270Controller.cs"),
				"ClaimsLeftoversRouted.RequestBenefits(patNum,plan,insSub,carrier,clearinghouseClin?.ClinicNum??0,out error,cancellationToken);");
		}
		#endregion F28

		#region F29 to F31: the later claims' heading, a tracking entry's refusal, Edit Claim's log
		[TestMethod]
		public void LaterClaims_Refused_HeadedByTheClaimItNames() {
			string source=ReadSource("OpenPmsDental","Logic","ClaimL.cs");
			string bodyRouted=MethodBody(source,"private static CreateClaimDataWrapper CreateClaimFromWrapperRouted(");
			//CLAIMS-MOVE-13 (gap d): a secondary the refused call made names the tertiary as the refused claim.
			AssertBefore(bodyRouted,"List<long> listSecondaryClaimNumsBefore=GetSecondaryClaimNums(","ClaimsAreaRouted.CreateClaimsAsking(createClaimsFromProceduresRequest,");
			AssertBefore(bodyRouted,".Except(listSecondaryClaimNumsBefore).Any();","GetLaterOrdinalErrorHeading(createClaimDataWrapper,isSecondaryMade));");
			string bodyHeading=MethodBody(source,"private static string GetLaterOrdinalErrorHeading(");
			AssertBefore(bodyHeading,"if(!isSecondaryMade","PatPlans.GetOrdinal(PriSecMed.Secondary,");
			AssertBefore(bodyHeading,"PatPlans.GetOrdinal(PriSecMed.Secondary,","return Lan.g(\"ClaimL\",\"Secondary Claim Error\");");
			AssertBefore(bodyHeading,"return Lan.g(\"ClaimL\",\"Secondary Claim Error\");","return Lan.g(\"ClaimL\",\"Tertiary Claim Error\");");
		}

		[TestMethod]
		public void TrackingEntry_Refused_TheApisWordsWithTheDetail_EditClaimsLog_TheApis() {
			string tracking=ReadSource("OpenPmsDental","Forms","FormClaimCustomTrackingUpdate.cs");
			Assert.AreEqual(2,Regex.Matches(tracking,Regex.Escape("MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));")).Count);
			Assert.IsFalse(tracking.Contains("MessageBox.Show(this,ex.Message);"));
			string bodySave=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.cs"),"private void SaveCleanup(");
			AssertBefore(bodySave,"if(!OpenPmsApiClearinghouse.IsClaimsAreaTheApis()) {//CLAIMS-MOVE-12 (F31)","\"Claim saved for \"");
			AssertBefore(bodySave,"\"Claim saved for \"","Delivery_LogOnSave(dateTimeClaimSecEdit);");
		}
		#endregion F29 to F31

		#region (c) Guards: F32 Canadian Reverse, F33 the 270 window's Delete
		[TestMethod]
		public void CanadianReverse_Served_Disabled_TheClickRefusesBeforeAnythingIsSent() {
			string source=ReadSource("OpenPmsDental","Forms","FormClaimEdit.cs");
			StringAssert.Contains(source,"butReverse.Enabled=(_claim.CanadaTransRefNum!=null && _claim.CanadaTransRefNum.Trim()!=\"\")\r\n"
				+"\t\t\t\t\t\t&& !IsReverseRefusedServed();");
			string body=MethodBody(source,"private void butReverse_Click(");
			AssertBefore(body,"if(IsReverseRefusedServed()) {","CanadianOutput.SendClaimReversal(");
			AssertBefore(body,"if(IsReverseRefusedServed()) {","Claims.Update(_claim);");
			string bodyGuard=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs"),"private static bool IsReverseRefusedServed(");
			AssertBefore(bodyGuard,"return ApiClaims.IsClaimsAreaServed();","catch(ApiException) {\r\n\t\t\t\treturn true;");
		}

		[TestMethod]
		public void EligibilityDelete_Outage_ShownTheWindowOpen_NothingDeleted() {
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormEtrans270Edit.cs"),"private void butDelete_Click(");
			AssertBefore(body,"try {\r\n\t\t\t\tisServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();","catch(OpenPmsDentalBusiness.Api.ApiException ex) {");
			string catchOutage=body.Substring(body.IndexOf("catch(OpenPmsDentalBusiness.Api.ApiException ex) {",StringComparison.Ordinal));
			catchOutage=catchOutage.Substring(0,catchOutage.IndexOf("if(isServed &&",StringComparison.Ordinal));
			StringAssert.Contains(catchOutage,"MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));\r\n\t\t\t\treturn;");
			Assert.IsFalse(catchOutage.Contains("Etranss.Delete") || catchOutage.Contains("DialogResult"),"Nothing deleted; the window stays open.");
			AssertBefore(body,"catch(OpenPmsDentalBusiness.Api.ApiException ex) {","Etranss.Delete(EtransCur.EtransNum);");
		}
		#endregion (c) Guards
	}
}
