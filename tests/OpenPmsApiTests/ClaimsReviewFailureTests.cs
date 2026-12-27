// CLAIMS-MOVE-12 (docs/port-notes/CLAIMS-MOVE-12.md; docs/specs/claims-move-program.md, section 8): the claims move's step-by-step review, group
// (a), failure handling: with the claims area served by the OpenPMS API (FakeClaimsApi), an outage (no answer) or a refusal (422 and others) of
// the API's part ends as the program's own code ends on its own failure: nothing half-written, the message in the API's words, logged with IDs
// only. The provider and referral merges and a subscriber's delete call the API first; Retry is offered only for no answer, 5xx, 408 and 429; a
// carrier the API did not move is kept. The writers whose program part needs the database are checked through their routed helpers and the
// order of their source. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsReviewFailureTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private bool _isServed;
		private bool _isOutage;
		private List<string> _listShown=null!;
		private List<string> _listAsked=null!;
		private Action<string>? _actionShowProgramOld;
		private Func<string,bool>? _funcAskRetryProgramOld;
		private FakeClaimsApi Fake => _server.Claims!;

		///<summary>What the outage says (the API not answering).</summary>
		private static readonly string _textOutage=ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,"").Message;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			_isOutage=false;
			ApiClaims.FuncGetSessionOverride=() => _isOutage ? throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,"") : _session;
			_isServed=true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isServed;
			_listShown=new List<string>();
			_listAsked=new List<string>();
			_actionShowProgramOld=B.ClaimsOutsideRouted.ActionShowProgram;
			_funcAskRetryProgramOld=B.ClaimsOutsideRouted.FuncAskRetryProgram;
			B.ClaimsOutsideRouted.ActionShowProgram=_listShown.Add;
			B.ClaimsOutsideRouted.FuncAskRetryProgram=text => throw new InvalidOperationException("No Retry question expected: "+text);
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ClaimsOutsideRouted.ActionShowProgram=_actionShowProgramOld;
			B.ClaimsOutsideRouted.FuncAskRetryProgram=_funcAskRetryProgramOld;
			B.ClaimEstimatesRouted.FuncReadForProcsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private Func<string,bool> Asker(bool isYes) {
			return text => {
				_listAsked.Add(text);
				return isYes;
			};
		}

		private void Answer422(string operationId) {
			Fake.AnswerProblem(operationId,422,"unprocessable","The claims could not be changed for this record.");
		}

		private static JsonNode RowsChanged(int claims,int claimProcs,int etrans) {
			return JsonNode.Parse("{\"RowsChanged\":{\"claim\":"+claims+",\"claimproc\":"+claimProcs+",\"etrans\":"+etrans+"}}")!;
		}

		#region Source order (the writers whose own part needs the database)
		internal static string ReadSource(params string[] arrayParts) {
			return File.ReadAllText(Path.Combine(new[] { FrontDeskTests.FindRoot() }.Concat(arrayParts).ToArray()));
		}

		///<summary>The text of one method: from its signature to the first closing brace at the method's own indent (two tabs).</summary>
		internal static string MethodBody(string source,string signature) {
			int idxStart=source.IndexOf(signature,StringComparison.Ordinal);
			Assert.IsTrue(idxStart>=0,signature+" not found.");
			Match match=new Regex(@"\r?\n\t\t\}").Match(source,idxStart);
			Assert.IsTrue(match.Success,signature+" has no closing brace.");
			return source.Substring(idxStart,match.Index-idxStart);
		}

		internal static void AssertBefore(string body,string before,string after) {
			int idxBefore=body.IndexOf(before,StringComparison.Ordinal);
			int idxAfter=body.IndexOf(after,StringComparison.Ordinal);
			Assert.IsTrue(idxBefore>=0,before+" not found.");
			Assert.IsTrue(idxAfter>=0,after+" not found.");
			Assert.IsTrue(idxBefore<idxAfter,before+" must come before "+after);
		}
		#endregion Source order

		#region F1: a subscriber's delete
		[TestMethod]
		public void SubscriberDeleted_Outage_NotRetried_TheApisWords_NoPrefix() {
			_isOutage=true;
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(
				() => B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(41,"Not allowed to delete: ",funcAsk:Asker(false)));
			Assert.AreEqual(_textOutage,ex.Message,"The API's words; the prefix is the program's heading for a refusal only.");
			Assert.IsInstanceOfType<ApplicationException>(ex,"What the Insurance Plan window catches and shows.");
			Assert.AreEqual(1,_listAsked.Count,"An outage is offered to retry.");
		}

		[TestMethod]
		public void SubscriberDeleted_422_ThePrefixAndTheApisWords_NotAsked() {
			Answer422("reassignClaimReferences");
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(
				() => B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(41,"Not allowed to delete: ",funcAsk:Asker(true)));
			Assert.AreEqual("Not allowed to delete: The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(1,Fake.Calls.Count);
		}

		[TestMethod]
		public void SubscriberDelete_TheApiBeforeTheCoverageIsDropped_TheProgramsDeleteOnlyWhenNotServed() {
			string body=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsSubs.cs"),"public static void Delete(long insSubNum,bool isPlanRepair=false)");
			AssertBefore(body,"ThrowIfInUse(insSubNum);","ClaimsOutsideRouted.DeleteSubscriberClaimProcs(");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsSubs.cs"),"public static void ThrowIfInUse(long insSubNum)"),
				"ValidateNoKeys(insSubNum,true);");
			AssertBefore(body,"ClaimsOutsideRouted.DeleteSubscriberClaimProcs(","PatPlans.Delete(");
			AssertBefore(body,"if(!isClaimsAreaServed) {","DELETE FROM claimproc WHERE InsSubNum");
			AssertBefore(body,"PatPlans.Delete(","if(!isClaimsAreaServed) {");
		}

		[TestMethod]
		public void PlanRepair_StopsOnTheApisFailure_NoBlankPlan() {
			string body=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsSubs.cs"),"public static bool ValidatePlanNum(");
			AssertBefore(body,"catch(ClaimsAreaFailedException ex) {","catch(Exception ex) {");
			string catchApi=body.Substring(body.IndexOf("catch(ClaimsAreaFailedException ex) {",StringComparison.Ordinal));
			catchApi=catchApi.Substring(0,catchApi.IndexOf("catch(Exception ex) {",StringComparison.Ordinal));
			StringAssert.Contains(catchApi,"return false;");
			Assert.IsFalse(catchApi.Contains("AssignBlankPlanToInsSub"),"The program's own refusal (ValidateNoKeys) still attaches the blank plan.");
		}
		#endregion F1

		#region F2: merges
		[TestMethod]
		public void ProviderMergeFirst_Refused_ThrownInTheApisWords_NotAsked() {
			Answer422("reassignClaimReferences");
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(
				() => B.ClaimsOutsideRouted.ReassignReferencesFirst(ApiClaims.ReferenceKindProvider,11,12,Asker(true)));
			Assert.AreEqual("The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(0,_listShown.Count,"Thrown for the merge window to show; nothing shown twice.");
		}

		[TestMethod]
		public void ReferralMergeFirst_OutageNotRetried_Thrown_Success_Counted() {
			_isOutage=true;
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(
				() => B.ClaimsOutsideRouted.ReassignReferencesFirst(ApiClaims.ReferenceKindReferral,21,22,Asker(false)));
			Assert.AreEqual(_textOutage,ex.Message);
			_isOutage=false;
			Fake.AnswerJson("reassignClaimReferences",RowsChanged(2,0,0));
			Assert.AreEqual(2L,B.ClaimsOutsideRouted.ReassignReferencesFirst(ApiClaims.ReferenceKindReferral,21,22,Asker(true)));
			Assert.AreEqual("Referral",(string)Fake.Calls.Single().BodyJson!["Kind"]!);
		}

		[TestMethod]
		public void ProviderAndReferralMerges_TheApiFirst_TheProgramsWritesOnlyAfter_TheWindowsShowTheFailure() {
			string bodyProvider=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","Providers.cs"),"public static long Merge(");
			AssertBefore(bodyProvider,"ClaimsOutsideRouted.ReassignReferencesFirst(Api.ApiClaims.ReferenceKindProvider","Db.NonQ(command)");
			Assert.IsFalse(bodyProvider.Contains("ClaimsOutsideRouted.ReassignReferences(Api"),"No call after the program's writes.");
			string bodyReferral=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","Referrals.cs"),"public static bool MergeReferrals(");
			AssertBefore(bodyReferral,"ClaimsOutsideRouted.ReassignReferencesFirst(Api.ApiClaims.ReferenceKindReferral","Db.NonQ(command)");
			AssertBefore(bodyReferral,"ClaimsOutsideRouted.ReassignReferencesFirst(","Crud.ReferralCrud.Delete(refNumFrom);");
			string formProvider=ReadSource("OpenPmsDental","Forms","FormProviderMerge.cs");
			AssertBefore(formProvider,"catch(ClaimsAreaFailedException ex) {","SecurityLogs.MakeLogEntry(EnumPermType.ProviderMerge");
			string formReferral=ReadSource("OpenPmsDental","Forms","FormReferralMerge.cs");
			AssertBefore(formReferral,"catch(ClaimsAreaFailedException ex) {","SecurityLogs.MakeLogEntry(EnumPermType.ReferralMerge");
		}

		[TestMethod]
		public void PlanMerge_Refused_ShownCaught_TheCallerGoesOn() {
			Fake.AnswerProblem("reassignClaimReferences",409,"conflict","The plan's claims are being changed by another user.");
			Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindPlan,61,62,funcAsk:Asker(true)));
			CollectionAssert.AreEqual(new[] { "The plan's claims are being changed by another user.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown);
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void CarrierCombine_ARefusedCarrierAndANotRetriedOneAreKept_TheMovedOneGoes() {
			Fake.AnswerJson("reassignClaimReferences",RowsChanged(0,0,3));
			Answer422("reassignClaimReferences");
			Fake.AnswerProblem("reassignClaimReferences",503,"unavailable","The server is busy.");
			List<long> listMoved=B.ClaimsOutsideRouted.ReassignCarriers(new List<long> { 31,32,33 },30,Asker(false));
			CollectionAssert.AreEqual(new long[] { 31 },listMoved);
			Assert.AreEqual(3,Fake.Calls.Count);
			CollectionAssert.AreEqual(new[] { "The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown,"The refusal shown; No is staff's choice.");
			Assert.AreEqual(1,_listAsked.Count,"The 503 is offered to retry.");
			string body=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","Carriers.cs"),"public static void Combine(");
			AssertBefore(body,"ClaimsOutsideRouted.ReassignCarriers(","InsEditLogs.InsertMany(listInsEditLogs);");
			AssertBefore(body,"listCarrierNumsToCombine=listCarrierNumsMoved;","DELETE FROM carrier WHERE CarrierNum IN");
			AssertBefore(body,"if(listCarrierNumsToCombine.Count==0) {","DELETE FROM carrier WHERE CarrierNum IN");
		}
		#endregion F2

		#region F3: which failures a merge offers to retry
		[TestMethod]
		public void Retryable_OnlyNoAnswer5xx408And429() {
			foreach(int status in new[] { 0,500,502,503,408,429 }) {
				Assert.IsTrue(B.ClaimsOutsideRouted.IsRetryable(new ApiException("reassignClaimReferences",status,"x","","t")),status.ToString());
			}
			foreach(int status in new[] { 400,401,403,404,409,412,422 }) {
				Assert.IsFalse(B.ClaimsOutsideRouted.IsRetryable(new ApiException("reassignClaimReferences",status,"x","","t")),status.ToString());
			}
			//The API can't say whether it saved: the same change once more is safe, and ends the doubt.
			Assert.IsTrue(B.ClaimsOutsideRouted.IsRetryable(new ApiException("reassignClaimReferences",409,"save_in_doubt","","t")));
		}

		[TestMethod]
		public void Reassign_403And404_NotOffered_ShownInTheApisWords() {
			Fake.AnswerProblem("reassignClaimReferences",403,"forbidden","You are not allowed to change these claims.");
			Fake.AnswerProblem("reassignClaimReferences",404,"not_found","The plan is gone.");
			Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindPlan,61,62,funcAsk:Asker(true)));
			Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindPlan,61,62,funcAsk:Asker(true)));
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(2,_listShown.Count);
			Assert.AreNotEqual("",_listShown[0],"The 403 in the transport's words for a permission refusal.");
			Assert.AreEqual("The plan is gone.\r\n"+FakeClaimsApi.DetailUnnamed,_listShown[1]);
			Assert.AreEqual(2,Fake.Calls.Count,"Each asked once.");
		}

		[TestMethod]
		public void Reassign_503ThenYes_CalledAgain_OutageThenNo_NothingCounted() {
			Fake.AnswerProblem("reassignClaimReferences",503,"unavailable","The server is busy.");
			Fake.AnswerJson("reassignClaimReferences",RowsChanged(1,2,0));
			Assert.AreEqual(3L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindInsHistPlan,61,62,7,Asker(true)));
			Assert.AreEqual(2,Fake.Calls.Count);
			_isOutage=true;
			Assert.AreEqual(0L,B.ClaimsOutsideRouted.ReassignReferences(ApiClaims.ReferenceKindInsHistPlan,61,62,7,Asker(false)));
			Assert.AreEqual(2,_listAsked.Count);
			Assert.AreEqual(0,_listShown.Count,"No is staff's choice: logged, not shown.");
		}
		#endregion F3

		#region F4: Edit Insurance Plan's save
		[TestMethod]
		public void PlanSave_PlanUnchanged_Outage_NothingAskedOrShown() {
			_isOutage=true;
			Assert.IsFalse(B.ClaimsOutsideRouted.TryReassignReferences(ApiClaims.ReferenceKindSubscriberPlan,41,61,null,out long count,Asker(true),
				isOutageQuiet:true));
			Assert.AreEqual(0L,count);
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void PlanSave_Refused_ShownInTheApisWords_TheSaveGoesOn() {
			Answer422("reassignClaimReferences");
			Assert.IsFalse(B.ClaimsOutsideRouted.TryReassignReferences(ApiClaims.ReferenceKindSubscriberPlan,41,61,null,out _,Asker(true),
				isOutageQuiet:true));
			CollectionAssert.AreEqual(new[] { "The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown);
			string bodySynch=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsSubs.cs"),"public static void SynchPlanNumsForNewPlan(");
			StringAssert.Contains(bodySynch,"isOutageQuiet:!isPlanChanged");
			string formInsPlan=ReadSource("OpenPmsDental","Forms","FormInsPlan.cs");
			AssertBefore(formInsPlan,"InsSubs.SynchPlanNumsForNewPlan(_insSub,isPlanChanged:_insSub.PlanNum!=_insSubOld.PlanNum);",
				"InsPlans.ComputeEstimatesForSubscriber(_insSub.Subscriber);");
		}
		#endregion F4

		#region F5: multi-visit groups
		[TestMethod]
		public void MultiVisit_OutageAnd422_NoException_Shown_TheClaimsAsTheyWere() {
			foreach(string kind in new[] { ApiClaims.MultiVisitChanged,ApiClaims.MultiVisitGrouped,ApiClaims.MultiVisitUngrouped }) {
				_listShown.Clear();
				_isOutage=true;
				Assert.AreEqual(0,B.ClaimsOutsideRouted.UpdateMultiVisitClaims(kind,new long[] { 31,32 }).Count,kind);
				CollectionAssert.AreEqual(new[] { _textOutage },_listShown,kind);
				_isOutage=false;
				_listShown.Clear();
				Answer422("updateMultiVisitClaims");
				Assert.AreEqual(0,B.ClaimsOutsideRouted.UpdateMultiVisitClaims(kind,new long[] { 31 }).Count,kind);
				CollectionAssert.AreEqual(new[] { "The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown,kind);
			}
		}
		#endregion F5

		#region F6: the appointment's fee update and the Treatment Plan module
		[TestMethod]
		public void SecondaryFeeUpdate_OutageAnd422_NoException_Shown() {
			using PrefsFilled prefsFilled=new PrefsFilled();//a new Procedure reads a preference
			List<(B.Procedure procedure,double procFeeOld)> listProcedures=new List<(B.Procedure,double)> {
				(new B.Procedure { ProcNum=31,PatNum=7,ProcFee=120,ProcStatus=B.ProcStat.C },100) };
			_isOutage=true;
			Assert.AreEqual(0,B.ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChangeShown(7,listProcedures).Count);
			_isOutage=false;
			Answer422("updateSecondaryClaimFees");
			Assert.AreEqual(0,B.ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChangeShown(7,listProcedures).Count);
			CollectionAssert.AreEqual(new[] { _textOutage,"The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown);
			string body=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","Procedures.cs"),"public static void SetProvidersInAppointment(");
			AssertBefore(body,"Sync(listProcNew,listProcOrig);","ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChangeShown(");
		}

		[TestMethod]
		public void TreatPlanSave_OutageAnd422_TheModuleKeepsThePreviewsValues() {
			using PrefsFilled prefsFilled=new PrefsFilled();//a new Procedure reads a preference
			B.ClaimProc claimProcKept=new B.ClaimProc { ClaimProcNum=0,ProcNum=31,InsEstTotal=55 };
			B.ClaimProc claimProcDeleted=new B.ClaimProc { ClaimProcNum=5,ProcNum=31,DoDelete=true };
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { claimProcKept,claimProcDeleted };
			List<B.Procedure> listProcedures=new List<B.Procedure> { new B.Procedure { ProcNum=31,PatNum=7 } };
			_isOutage=true;
			B.ClaimEstimatesRouted.SaveTreatPlanEstimatesShown(7,listClaimProcs,listProcedures);
			CollectionAssert.AreEqual(new[] { claimProcKept },listClaimProcs,"As Synch leaves the list; the preview's values shown.");
			Assert.AreEqual(55,claimProcKept.InsEstTotal);
			_isOutage=false;
			Answer422("recomputeClaimEstimates");
			B.ClaimEstimatesRouted.SaveTreatPlanEstimatesShown(7,listClaimProcs,listProcedures);
			CollectionAssert.AreEqual(new[] { _textOutage,"The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed },_listShown);
			string source=ReadSource("OpenPmsDentalBusiness","Db Multi Table","TreatmentPlanModules.cs");
			Assert.AreEqual(2,Regex.Matches(source,Regex.Escape("ClaimEstimatesRouted.SaveTreatPlanEstimatesShown(")).Count,"Both branches.");
			Assert.IsFalse(source.Contains("ClaimEstimatesRouted.SaveTreatPlanEstimates("),"No call that throws.");
		}
		#endregion F6

		#region F7: insurance history
		[TestMethod]
		public void InsHist_InsertedFailing_TheNewProcedureDeleted_TheApisWordsThrown() {
			using PrefsFilled prefsFilled=new PrefsFilled();//a new Procedure reads a preference
			Answer422("saveInsuranceHistoryClaimProcs");
			List<long> listProcNumsUndone=new List<long>();
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.SaveInsHistOrUndo(
				() => B.ClaimProcs.InsertClaimProcForInsHist(new B.Procedure { ProcNum=31,PatNum=7 },0,41),31,"inserted",listProcNumsUndone.Add));
			Assert.AreEqual("The claims could not be changed for this record.\r\n"+FakeClaimsApi.DetailUnnamed,ex.Message);
			Assert.IsFalse(ex.GetLogText().Contains("Synthetic detail"),"The reason is shown and never logged: "+ex.GetLogText());
			StringAssert.Contains(ex.GetLogText(),"422");
			StringAssert.Contains(ReadSource("OpenPmsDentalBusiness","X12","EB271.cs"),"dateInsHist,ex.Message,ex.GetLogText());","An eligibility answer's list shows it, its log does not.");
			CollectionAssert.AreEqual(new long[] { 31 },listProcNumsUndone);
		}

		[TestMethod]
		public void InsHist_DateChangedFailing_Thrown_NothingUndone_TheCallersReportAndGoOn() {
			_isOutage=true;
			List<B.ClaimProc> listClaimProcs=new List<B.ClaimProc> { new B.ClaimProc { ClaimProcNum=5,ProcNum=31,InsSubNum=41 } };
			B.ClaimsAreaFailedException ex=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.SaveInsHistOrUndo(
				() => B.ClaimProcs.UpdateClaimProcForInsHist(listClaimProcs,new DateTime(2026,11,3),41),31,"date changed",null));
			Assert.AreEqual(_textOutage,ex.Message);
			string sourceCategories=ReadSource("OpenPmsDentalBusiness","Data Interface","InsHistCategories.cs");
			string bodySave=MethodBody(sourceCategories,"public static InsHistSaveResult InsertOrUpdateProcedure(");
			AssertBefore(bodySave,"Procedures.Insert(procedureNew);","ClaimsOutsideRouted.SaveInsHistOrUndo(");
			AssertBefore(bodySave,"claimsAreaFailedException=ex;","throw claimsAreaFailedException;");
			string bodyApply=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsHistDates.cs"),"public static List<string> ApplyActions(");
			Assert.AreEqual(2,Regex.Matches(bodyApply,Regex.Escape("catch(ClaimsAreaFailedException ex) {")).Count);
			AssertBefore(bodyApply,"the date was saved, but not on the insurance claim procedures","LogDateChanged(");//its line under Edit EO or EC Procedures
			string bodyEb271=MethodBody(ReadSource("OpenPmsDentalBusiness","X12","EB271.cs"),"public static int SetInsuranceHistoryDates(");
			AssertBefore(bodyEb271,"catch(ClaimsAreaFailedException ex) {","countValidInsHist++;");
		}
		#endregion F7

		#region F8: a payment plan's delete and Income Transfer
		[TestMethod]
		public void PayPlanDeleteAndPayAsTotal_Outage_ApplicationExceptionInTheApisWords() {
			_isOutage=true;
			ApplicationException exPayPlan=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.DetachClaimProcsFromPayPlan(21));
			Assert.AreEqual(_textOutage,exPayPlan.Message);
			ApplicationException exTransfer=Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => B.ClaimsOutsideRouted.TransferClaimsPayAsTotal(7,
				"Automatic transfer of claims pay as total from income transfer."));
			Assert.AreEqual(_textOutage,exTransfer.Message);
		}
		#endregion F8

		#region F9: Batch Insurance Payment's row order
		[TestMethod]
		public void RowOrder_FailingAfterAttach_TheCountKept_AtLoad_NothingThrown() {
			B.ClaimsEditRouted.FuncReadClaimProcsOverride=claimNum => new List<B.ClaimProc> { new B.ClaimProc { ClaimNum=81,ClaimPaymentNum=90 },
				new B.ClaimProc { ClaimNum=81,ClaimPaymentNum=90 } };
			try {
				Fake.AnswerJson("attachClaimsToClaimPayment",new ClaimPayment { ClaimPaymentNum=90 });
				Fake.AnswerProblem("setClaimPaymentRowOrder",412,"precondition_failed","The payment changed.");
				Assert.AreEqual(2L,B.ClaimsEditRouted.AttachToPayment(81,90,3));
				B.ClaimProcs.SetPaymentRow(81,90,4);
				B.ClaimProcs.SetPaymentRow(new List<long> { 81,82 },90,new List<int> { 1,2 });
				_isOutage=true;
				B.ClaimProcs.SetPaymentRow(81,90,4);
				Assert.AreEqual(0,_listShown.Count,"The order is cosmetic: logged only.");
			}
			finally {
				B.ClaimsEditRouted.FuncReadClaimProcsOverride=null;
			}
		}
		#endregion F9

		#region F11 and F12: Send Claims' Undo and the prints
		[TestMethod]
		public void Undo_TwoTransactions_OneCall_A422InTheApisWords() {
			Fake.AnswerProblem("undoClaimSends",422,"undo_one_at_a_time","That type of transaction cannot be undone as a group.  Please undo one at a time.");
			Assert.IsFalse(B.ClaimsSendRouted.Undo(new List<long> { 71,72 },out string errorText));
			Assert.AreEqual("That type of transaction cannot be undone as a group.  Please undo one at a time.\r\n"+FakeClaimsApi.DetailUnnamed,errorText);
			FakeClaimsApi.Call call=Fake.Calls.Single();
			CollectionAssert.AreEqual(new long[] { 71,72 },call.BodyJson!["EtransNums"]!.AsArray().Select(x => (long)x!).ToArray());
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimsSend.cs"),"private void Undo_Click(");
			AssertBefore(body,"if(!UndoRouted(listEtransNumsUndo)) {","Etranss.Undo(");
			AssertBefore(body,"Etranss.Undo(","FillGrid();");
		}

		[TestMethod]
		public void Print_SecondClaimRefused_FirstMarked_Shown_TheLoopCompletes() {
			List<string> listShownWindow=new List<string>();
			List<long> listMarked=new List<long>();
			int countCalls=0;
			foreach(long claimNum in new long[] { 81,82,83 }) {
				bool isMarked=B.ClaimsSendRouted.SetClaimPrintedShown(() => {
					countCalls++;
					if(claimNum==82) {
						throw new ApiException("markClaimsPrinted",409,"conflict","","The claim was changed by another user.");
					}
					listMarked.Add(claimNum);
				},claimNum,listShownWindow.Add);
				Assert.AreEqual(claimNum!=82,isMarked);
			}
			Assert.AreEqual(3,countCalls);
			CollectionAssert.AreEqual(new long[] { 81,83 },listMarked);
			CollectionAssert.AreEqual(new[] { "The claim was changed by another user." },listShownWindow);
			string sourceSend=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimsSend.cs"),"private void toolBarButPrint_Click(");
			AssertBefore(sourceSend,"ClaimsSendRouted.SetClaimPrintedShown(() => Etranss.SetClaimSentOrPrinted(","FillGrid();");
			string sourcePrint=ReadSource("OpenPmsDental","Forms","FormClaimPrint.cs");
			Assert.AreEqual(2,Regex.Matches(sourcePrint,Regex.Escape("ClaimsSendRouted.SetClaimPrintedShown(() => Etranss.SetClaimSentOrPrinted(")).Count);
		}

		///<summary>The API writes the lines of a claim's receipt while it marks the claim printed, so the print's own line is written first.</summary>
		[TestMethod]
		public void Print_FromThePreview_IsInTheAuditTrail_BeforeTheClaimIsMarked() {
			AssertBefore(MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimPrint.cs"),"private void butPrint_Click("),"\"Claim printed from Claim Preview window.\"","ClaimsSendRouted.SetClaimPrintedShown(");
		}
		#endregion F11 and F12

		#region F10 and F13: the ERA window
		[TestMethod]
		public void EraWindow_MatchAndDetach_StopAtTheFirstRefusal_TheGridFilledAgain_BatchStopsAfterAnOutage() {
			string source=ReadSource("OpenPmsDental","Forms","FormEtrans835Edit.cs");
			string bodyDoubleClick=MethodBody(source,"private void gridClaimDetails_CellDoubleClick(");
			Assert.AreEqual(2,Regex.Matches(bodyDoubleClick,Regex.Escape("RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(")).Count);
			AssertBefore(bodyDoubleClick,"RunEraClaimWrite(","formClaimEdit.ShowDialog();");
			string bodyDetach=MethodBody(source,"private void DetachClaimHelper(");
			AssertBefore(bodyDetach,"if(!RunEraClaimWrite(() => Etrans835Attaches.DetachEraClaim(hx835_Claim)","FillClaimDetailsFromDb();");
			AssertBefore(bodyDetach,"FillClaimDetailsFromDb();","SetClaimDetailRows(listRows,listHx835_Claims,isRefreshNeeded:true);");
			string bodyFind=MethodBody(source,"private void buttonFindClaimMatch_Click(");
			AssertBefore(bodyFind,"RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(","FillClaimDetailsFromDb();");
			string bodyBatch=MethodBody(source,"private void butBatch_Click(");
			AssertBefore(bodyBatch,"if(isServedShown==null) {","FinalizeBatchRouted()");
			string bodyAuto=MethodBody(source,"private void butAutoProcess_Click(");
			AssertBefore(bodyAuto,"if(isServedShown==null) {","AutoProcessRouted();");
			string sourceMove=ReadSource("OpenPmsDental","Forms","FormEtrans835Edit.ClaimsMove.cs");
			StringAssert.Contains(MethodBody(sourceMove,"private bool? IsClaimsAreaServedShown("),"return null;");
		}
		#endregion F10 and F13
	}
}
