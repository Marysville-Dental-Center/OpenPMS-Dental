// CLAIMS-MOVE-13 (docs/port-notes/CLAIMS-MOVE-13.md; docs/specs/claims-move-program.md, section 8): the claims move's parts that waited on the
// specification's answers S1 to S26, with the claims area served by the OpenPMS API (FakeClaimsApi): the payment entry's changed columns and
// the total row's date, the row updates' Contexts, saveClaimProc's questions and Edit Procedure's case, the deposit on the create and Edit
// Deposit's case, Resend's next-insurance question, the Retry's delivery, Procedures Not Billed's flags, a blank adjustment date, the
// pay-as-total clinic and splits, the plan repair's case; and, through the order of their source, the forms' wiring with the switch false
// (the program's own code in the else branch). No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ClaimsReviewFailureTests;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsMove13Tests {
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
			B.ClaimsOutsideRouted.FuncReadClaimProcOverride=null;
			B.ClaimsOutsideRouted.FuncReadPaySplitOverride=null;
			B.ClaimsOutsideRouted.FuncRefreshProcCodesOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		private static ProblemQuestion YesNoQuestion(string code) {
			return new ProblemQuestion { Code=code,Text="Remaining amount is negative for the following procedures:\r\nD0120 (synthetic)\r\nContinue?",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Yes",Value="Yes" },
					new ProblemQuestionChoicesItem { Label="No",Value="No" } } };
		}

		#region S1, S2, S3: the payment entry
		[TestMethod]
		public void EntryRow_S1_OnlyTheColumnsTheWindowChanged() {
			B.ClaimProc claimProcOld=new B.ClaimProc { ClaimProcNum=5,ProvNum=2,InsPayEst=40,ProcDate=new DateTime(2026,12,1),DateCP=new DateTime(2026,12,1),
				CodeSent="D0120",FeeBilled=60,DedEstOverride=-1,InsEstTotalOverride=-1,PaidOtherInsOverride=-1,WriteOffEstOverride=-1,Status=B.ClaimProcStatus.NotReceived };
			B.ClaimProc claimProc=claimProcOld.Copy();
			claimProc.InsPayEst=55;//the Deductible button
			claimProc.ProvNum=3;//the Claim Procedure window's provider
			claimProc.Status=B.ClaimProcStatus.Received;
			ClaimPaymentEntryProceduresItem row=B.ClaimsPaymentRouted.MakeEntryRow(claimProc,claimProcOld);
			Assert.AreEqual(55m,row.InsPayEst);
			Assert.AreEqual(3L,row.ProvNum);
			Assert.IsNull(row.ProcDate,"Unchanged: left out.");
			Assert.IsNull(row.DateCP);
			Assert.IsNull(row.CodeSent);
			Assert.IsNull(row.FeeBilled);
			Assert.IsNull(row.DedEstOverride);
			Assert.IsNull(row.InsEstTotalOverride);
			Assert.IsNull(row.WriteOffEstOverride);
			ClaimPaymentEntryProceduresItem rowNoOld=B.ClaimsPaymentRouted.MakeEntryRow(claimProc);
			Assert.IsNull(rowNoOld.InsPayEst,"No old row: as before (InsPayEst for a preauthorization only).");
			Assert.IsNull(rowNoOld.ProvNum);
		}

		[TestMethod]
		public void Entry_S1_RowsMatchedToTheirOldRow_ByNumberOrKey() {
			B.ClaimProc claimProcStored=new B.ClaimProc { ClaimProcNum=5,InsPayEst=40 };
			B.ClaimProc claimProcNew=B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { InsPayEst=0 },"supp-5",B.ClaimsPaymentRouted.NewRowSupplemental,5);
			List<B.ClaimProc> listOld=new List<B.ClaimProc> { claimProcStored.Copy(),claimProcNew.Copy() };
			claimProcStored.InsPayEst=45;
			claimProcNew.InsPayEst=12;
			ClaimPaymentEntry entry=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeSupplemental,new[] { claimProcStored,claimProcNew },
				listClaimProcsOld:listOld);
			Assert.AreEqual(45m,entry.Procedures![0].InsPayEst);
			Assert.AreEqual(12m,entry.Procedures[1].InsPayEst);
			Assert.AreEqual("supp-5",entry.Procedures[1].RowKey);
		}

		[TestMethod]
		public void Entry_S2_ByTotal_TheTotalRowsDateIsTheEntrysDate() {
			B.ClaimProc claimProcTotal=B.ClaimsPaymentRouted.TagNewRow(new B.ClaimProc { InsPayAmt=80,WriteOff=5,DateCP=new DateTime(2026,12,15) },"total",
				B.ClaimsPaymentRouted.NewRowTotal);
			B.ClaimProc claimProcOld=claimProcTotal.Copy();
			claimProcOld.DateCP=new DateTime(2026,12,17);
			ClaimPaymentEntry entry=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeByTotal,new[] { claimProcTotal },
				listClaimProcsOld:new[] { claimProcOld });
			Assert.AreEqual(new DateOnly(2026,12,15),entry.DateCP,"The date typed in the total row's window (F22).");
			Assert.IsNull(entry.Procedures!.Single().DateCP,"Sent once, as the entry's.");
			Assert.AreEqual(80m,entry.InsPayAmt);
		}

		///<summary>A date that was emptied there was not saved and nobody was told: the row kept the old one. The window asks for one instead; its other callers keep what they did.</summary>
		[TestMethod]
		public void ClaimProcWindow_OpenedFromAPayment_AsksForADateThatWasEmptied() {
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimProc.cs"),"private void butSave_Click(");
			AssertBefore(body,"if(IsLogTheApis && (ClaimsPaymentRouted.IsDateCleared(_claimProcOld.ProcDate,textProcDate.Text) || ClaimsPaymentRouted.IsDateCleared(_claimProcOld.DateCP,textDateCP.Text))) {",
				"_claimProc.DateCP=PIn.Date(textDateCP.Text);");
			foreach(string form in new[] { "FormClaimPayTotal","FormClaimPayPreAuth","FormEtrans835ClaimPay","FormClaimEdit" }) {
				StringAssert.Contains(ReadSource("OpenPmsDental","Forms",form+".cs"),"formClaimProc.IsLogTheApis=",form);
			}
		}

		[TestMethod]
		public void Entry_S3_TotalRowDeleted_ByTotalWithZeroAmountsAndNoRow() {
			ClaimPaymentEntry entry=B.ClaimsPaymentRouted.MakeByTotalWithoutTotalRow();
			Assert.AreEqual(B.ClaimsPaymentRouted.ModeByTotal,entry.Mode);
			Assert.AreEqual(0,entry.Procedures!.Count);
			Assert.AreEqual(0m,entry.InsPayAmt);
			Assert.AreEqual(0m,entry.WriteOff);
			Assert.AreEqual(0m,entry.DedApplied);
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.cs"),"private bool PayAsTotal(");
			AssertBefore(body,"if(claimProc.DoDelete) {","ReceivePaymentRouted(ClaimsPaymentRouted.MakeByTotalWithoutTotalRow())");
			AssertBefore(body,"else if(isServed) {","ClaimProcs.Update(_listClaimProcsForClaim[i]);");
		}

		[TestMethod]
		public void EraEntry_NoStatusOrPayPlan_TheOperationsRefuseThem() {
			B.ClaimProc claimProc=new B.ClaimProc { ClaimProcNum=5,Status=B.ClaimProcStatus.Received,PayPlanNum=9,InsPayAmt=30,ProvNum=2 };
			B.ClaimProc claimProcOld=claimProc.Copy();
			claimProc.ProvNum=4;
			ClaimPaymentEntry entry=B.ClaimsPaymentRouted.MakeEraPaymentEntry(new B.EraClaimPayRouted { ClaimNum=81 },new List<B.ClaimProc> { claimProc },
				new[] { claimProcOld });
			ClaimPaymentEntryProceduresItem row=entry.Procedures!.Single();
			Assert.IsNull(row.Status);
			Assert.IsNull(row.PayPlanNum);
			Assert.AreEqual(4L,row.ProvNum,"S1: the provider the Claim Procedure window changed.");
			Assert.AreEqual(B.ClaimsPaymentRouted.ModeByProcedure,entry.Mode);
		}
		#endregion S1, S2, S3

		#region S6, S11, S12: the row updates' cases
		[TestMethod]
		public void UpdateClaimProcFields_TheContextInTheQuery_OnlyTheFieldsSent() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=5 });
			foreach(string context in new[] { ApiClaims.ContextMarkAllReceived,ApiClaims.ContextOrthoAutoZero,ApiClaims.ContextProcEditNoBillIns }) {
				Assert.IsTrue(B.ClaimsEditRouted.UpdateClaimProcFields(5,new ClaimProcUpdate { NoBillIns=true },context,out string errorText),errorText);
				FakeClaimsApi.Call call=Fake.Calls.Last();
				Assert.AreEqual("?Context="+context,call.Query);
				Assert.AreEqual("\"3\"",call.IfMatch);
				Assert.AreEqual(1,call.BodyJson!.AsObject().Count,"Only the fields the case takes.");
			}
		}

		[TestMethod]
		public void UpdateClaimProcFields_Refused_TheApisWords() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerProblem("updateClaimProc",403,"forbidden","Not authorized for Insurance Write-off Edit.");
			Assert.IsFalse(B.ClaimsEditRouted.UpdateClaimProcFields(5,new ClaimProcUpdate { NoBillIns=true },ApiClaims.ContextProcEditNoBillIns,
				out string errorText));
			StringAssert.StartsWith(errorText,"Not authorized for");
		}

		[TestMethod]
		public void ProcFieldsToRows_OnlyWhatDiffersFromTheStoredRow_ThenNothingAgain() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=5 });
			B.ClaimProc claimProcStored=new B.ClaimProc { ClaimProcNum=5,ProcDate=new DateTime(2026,12,1),ProvNum=2,ClinicNum=1 };
			B.ClaimProc claimProc=claimProcStored.Copy();
			claimProc.ProvNum=3;
			Assert.IsTrue(B.ClaimsEditRouted.SendProcFieldsToRow(claimProc,claimProcStored,out _));
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("?Context=ProcFieldsToRows",call.Query);
			JsonObject body=call.BodyJson!.AsObject();
			Assert.AreEqual(3L,(long)body["ProvNum"]!);
			Assert.IsFalse(body.ContainsKey("ProcDate"));
			Assert.IsFalse(body.ContainsKey("ClinicNum"));
			int countCalls=Fake.Calls.Count;
			Assert.IsTrue(B.ClaimsEditRouted.SendProcFieldsToRow(claimProc,claimProcStored,out _));
			Assert.AreEqual(countCalls,Fake.Calls.Count,"Sent once: the stored row takes the values sent.");
		}

		[TestMethod]
		public void SaveClaimEdit_NextInsuranceRecalc_TheContextInTheQuery() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=82 },"\"4\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=82 });
			ApiClaims.SaveClaimEdit(82,new JsonObject { ["Recalculate"]=true },apiQuestion => null,ApiClaims.ContextNextInsuranceRecalc);
			Assert.AreEqual("?Context=NextInsuranceRecalc",Fake.Calls.Last().Query);
			ApiClaims.SaveClaimEdit(82,new JsonObject(),apiQuestion => null);
			Assert.AreEqual("",Fake.Calls.Last().Query.TrimStart('?'),"The save as published: no Context.");
		}

		///<summary>The API refuses this context's save with 422 when it brings more than the recalculation, and the estimates stayed old.</summary>
		[TestMethod]
		public void SaveClaim_NextInsuranceRecalc_SendsTheRecalculationOnly() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=82 },"\"4\"");
			Fake.AnswerJson("saveClaimEdit",new Claim { ClaimNum=82 });
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaim(new B.Claim { ClaimNum=82,ClaimIdentifier="1/82",Attachments=new List<B.ClaimAttach>() },null,null,null,null,
				apiQuestion => null,out _,isRecalculate:true,context:ApiClaims.ContextNextInsuranceRecalc));
			FakeClaimsApi.Call call=Fake.Calls.Last(x => x.OperationId=="saveClaimEdit");
			Assert.AreEqual("?Context=NextInsuranceRecalc",call.Query);
			CollectionAssert.AreEqual(new[] { "Recalculate" },call.BodyJson!.AsObject().Select(x => x.Key).ToArray());
		}

		///<summary>Staff read "The insurance payment cannot be deleted" and not why. A send's refusal keeps its title alone (ClaimsSendOutcomeTests).</summary>
		[TestMethod]
		public void ARefusalSaysWhy() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=5 },"\"4\"");
			Fake.AnswerProblem("deleteClaimPayment",409,"claimpayment_delete_refused","The insurance payment cannot be deleted",detail:"Not allowed to delete a payment attached to a deposit.");
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => B.ClaimPaymentsRouted.Delete(new B.ClaimPayment { ClaimPaymentNum=5 }));
			Assert.AreEqual("The insurance payment cannot be deleted\r\nNot allowed to delete a payment attached to a deposit.",applicationException.Message);
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=82 },"\"4\"");
			Fake.AnswerProblem("receiveClaimPayment",422,"payment_refused","The payment cannot be entered",detail:"Payment date cannot be for the future.");
			Assert.IsFalse(B.ClaimsPaymentRouted.ReceiveClaimPayment(82,new ClaimPaymentEntry { Mode="ByTotal" },x => null,out string errorText));
			Assert.AreEqual("The payment cannot be entered\r\nPayment date cannot be for the future.",errorText);
		}

		///<summary>The reason is for the screen alone: neither the client's log nor the exception's message holds it.</summary>
		[TestMethod]
		public void ARefusalsReason_NeverInTheLog() {
			Fake.AnswerProblem("cancelNewClaim",409,"payment_entered","An insurance payment was entered");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(82));
			Assert.AreEqual("An insurance payment was entered\r\n"+FakeClaimsApi.DetailUnnamed,B.ClaimsAreaRouted.GetUserText(ex));
			Assert.IsFalse(ex.ToLogLine().Contains("Synthetic detail") || ex.Message.Contains("Synthetic detail"),"The log: "+ex.ToLogLine());
		}

		///<summary>A failure of the server is no refusal: its detail is for the API's own log, in every area (ApiTransport.GetUserDetail). A code that is named there shows it all the same:
		///SecurityClinicsTests, OldEntries_AServerThatIsNotSetUp_SaysWhatHasToBeDone.</summary>
		[TestMethod]
		[DataRow(500,"internal")]
		[DataRow(503,"busy")]
		[DataRow(409,"")]
		public void AFailureOrAnAnswerWithoutACode_ItsDetailIsNotShown(int status,string code) {
			Fake.AnswerProblem("cancelNewClaim",status,code,"Not done");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiClaims.CancelNewClaim(82));
			Assert.AreEqual("",ex.UserDetail);
			Assert.AreEqual("Not done",B.ClaimsAreaRouted.GetUserText(ex));
		}

		///<summary>Every refused write of the window's claim is told by ShowRefusal, which knows a claim that somebody deleted (FB2Tests, ClaimEditReadOnlyTests).</summary>
		[TestMethod]
		public void EditClaim_Wiring_ARefusalIsToldInOnePlace() {
			string source=ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs");
			StringAssert.Contains(MethodBody(source,"private bool ReceivePaymentRouted(ClaimPaymentEntry"),"ShowRefusal(errorText);");
			AssertBefore(MethodBody(source,"private ClaimEdit.UpdateData? UpdateClaimRouted("),"_isClaimSaveRefused=true;","ShowRefusal(errorTextSave);");
			AssertBefore(MethodBody(source,"private bool SaveClaimRouted("),"if(isThisClaim) {","ShowRefusal(errorText);");
			StringAssert.Contains(MethodBody(source,"private bool DeleteClaimRouted("),"ShowRefusal(errorText);");
		}

		///<summary>The API refuses to work out the estimates of a deleted procedure (not_patients_procedure): Delete in Edit Procedure ended with that refusal, though the procedure was deleted.</summary>
		[TestMethod]
		public void EditProcedure_Wiring_Delete_WorksOutNoEstimatesOfTheDeletedProcedure() {
			string source=ReadSource("OpenPmsDental","Forms","FormProcEdit.cs");
			AssertBefore(MethodBody(source,"private void butDelete_Click("),"Procedures.DeleteProcedure(","_isDeleted=true;");
			string body=MethodBody(source,"private void FormProcEdit_FormClosing(");
			AssertBefore(body,"if(!_isDeleted) {","Procedures.ComputeEstimates(_procedure,");
			AssertBefore(body,"if(!_isDeleted) {","ClaimFeeForSecondary.UpdateForProcFeeChange(");
			AssertBefore(body,"Procedures.ComputeEstimates(_procedure,","Procedures.ComputeEstimates(procedureParent,");//a lab's parent is still worked out
		}

		///<summary>What the window writes itself must not look as if somebody else had changed the claim when a payment is refused: each write that leaves the window's rows on the screen as they were
		///goes through OwnRowsWrite; after any other the rows are read again. Create Check reads the rows only at the click, so it sends none.</summary>
		[TestMethod]
		public void EditClaim_Wiring_TheWindowsOwnWritesAreNotSomebodyElses() {
			string source=ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs");
			StringAssert.Contains(MethodBody(source,"private bool ReceivePaymentRouted(ClaimPaymentEntry"),"OwnRowsWrite(() => ClaimsPaymentRouted.ReceiveClaimPayment(");
			StringAssert.Contains(MethodBody(source,"private bool ReceivePaymentRouted(ClaimPaymentEntry"),"actionVersionRead:() => _claimSeen.BeforeOwnWrite(ReadClaimSeen())");
			AssertBefore(MethodBody(source,"private ClaimEdit.UpdateData? UpdateClaimRouted("),"bool isSaved=OwnRowsWrite(() => {","ProcedureSaves.SaveClaimWithPlace(");
			StringAssert.Contains(MethodBody(source,"private bool SaveClaimRouted("),"isThisClaim ? OwnRowsWrite(SaveClaim) : SaveClaim()");
			string sourceWindow=ReadSource("OpenPmsDental","Forms","FormClaimEdit.cs");
			StringAssert.Contains(MethodBody(sourceWindow,"private void butPayProc_Click("),"OwnRowsWrite(() => ClaimsEditRouted.UpdateClaimProcFields(");
			AssertBefore(MethodBody(sourceWindow,"private void butSplit_Click("),"OwnRowsWrite(() => {","ClaimsEditRouted.SplitClaim(");
			string bodyFinalize=MethodBody(sourceWindow,"private void FinalizePayment(");
			AssertBefore(bodyFinalize,"UpdateClaim();","listClaimProcsShown:GetClaimProcsShown()");
			Assert.IsFalse(bodyFinalize.Contains("ClaimProcs.Refresh"),"The times are those the window read, not read just before sending.");
			Assert.IsFalse(ReadSource("OpenPmsDental","Forms Reports","FormRpUnfinalizedInsPay.cs").Contains("listClaimProcsShown"));
		}

		///<summary>What the window writes itself (the place of service) before the next insurance's claims are printed or sent.</summary>
		[TestMethod]
		public void EditClaim_Wiring_ThePlaceOfServiceIsSavedBeforeTheNextClaimsArePrinted() {
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs"),"private ClaimEdit.UpdateData? UpdateClaimRouted(");
			StringAssert.Contains(body,"return SaveClaim(() => Procedures.UpdatePlaceServiceOfClaim(");
			StringAssert.Contains(body,"actionSaved:actionSaved");
		}

		[TestMethod]
		public void EditClaim_Wiring_MarkAllReceivedAtThePayment_OrthoAuto_NextInsurance_Split() {
			string source=ReadSource("OpenPmsDental","Forms","FormClaimEdit.cs");
			string bodyMark=MethodBody(source,"private void MarkAllReceived(");
			AssertBefore(bodyMark,"if(isServed && isAtPayment) {","MarkAllReceivedRouted(listClaimProcsMarked);");
			AssertBefore(bodyMark,"MarkAllReceivedRouted(listClaimProcsMarked);","_listClaimProcsReceivedPending.AddRange(listClaimProcsMarked);");
			StringAssert.Contains(bodyMark,"ClaimProcs.Update(listClaimProcsForLab[j]);","Legacy: written at once as before.");
			StringAssert.Contains(MethodBody(source,"private void butPayProc_Click("),"MarkAllReceived(isAtPayment:true);");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.PayInPlace.cs"),"private bool PayInPlace_Save("),
				"MarkAllReceived(isAtPayment:true);");
			StringAssert.Contains(MethodBody(source,"private void butSave_Click("),"MarkAllReceived();");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs"),"private void MarkAllReceivedRouted("),
				"ApiClaims.ContextMarkAllReceived");
			StringAssert.Contains(MethodBody(source,"private void butPayProc_Click("),"OpenPmsDentalBusiness.Api.ApiClaims.ContextOrthoAutoZero");
			StringAssert.Contains(source,"SaveClaimRouted(listClaims[i],isRecalculate:true,context:OpenPmsDentalBusiness.Api.ApiClaims.ContextNextInsuranceRecalc);");
			string bodySplit=MethodBody(source,"private void butSplit_Click(");
			Assert.IsFalse(bodySplit.Contains("SaveClaimRouted(claimSplit)"),"S13: splitClaim sets the new claim W itself.");
			AssertBefore(bodySplit,"if(!isServed) {\r\n\t\t\t\tClaims.Update(claimSplit);","ClaimStatus claimStatus=");
		}

		[TestMethod]
		public void ProcEdit_Wiring_NoBillIns_TheDateLoop_TheProviderAndClinic_EditAll() {
			string source=ReadSource("OpenPmsDental","Forms","FormProcEdit.cs");
			string bodySave=MethodBody(source,"private void SaveAndClose(");
			//With the window's own right (ReadClaimProcs).
			foreach(string file in new[] { "FormProcEdit.cs","FormProcEdit.Routed.cs","FormProcEdit.NoBillIns.cs" }) {
				string sourceOfPart=ReadSource("OpenPmsDental","Forms",file);
				Assert.IsFalse(sourceOfPart.Contains("ClaimProcs.RefreshForProc(_procedure.ProcNum)") || sourceOfPart.Contains("ClaimProcs.GetOneClaimProc"),file);
			}
			AssertBefore(bodySave,"List<ClaimProc> listClaimProcsStored=isServedRows ? ReadClaimProcs()",
				"ClaimProcs.TrySetProvFromProc(_procedure,_listClaimProcs);");
			AssertBefore(bodySave,"SendProcFieldsToRowsRouted(new List<ClaimProc> { _listClaimProcs[i] },new List<ClaimProc> { claimProcOld });",
				"ClaimProcs.Update(_listClaimProcs[i],claimProcOld);");
			AssertBefore(bodySave,"_listClaimProcs[i].ClinicNum=comboClinic.GetClinicNumToStore(_listClaimProcs[i].ClinicNum);","SendProcFieldsToRowsRouted(_listClaimProcs,listClaimProcsStored);");
			AssertBefore(bodySave,"SendProcFieldsToRowsRouted(_listClaimProcs,listClaimProcsStored);","Recalls.Synch(_procedure.PatNum);");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEdit.ClaimsMove.cs"),"private void SaveNoBillInsRouted("),
				"OpenPmsDentalBusiness.Api.ApiClaims.ContextProcEditNoBillIns");
			StringAssert.Contains(MethodBody(source,"private void gridIns_CellDoubleClick("),"formClaimProc.IsOpenedFromProcEdit=true;");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormProcEditAll.cs"),"private void SaveClaimProcsChangedRouted("),
				"ClaimsEditRouted.SendProcFieldsToRow(listClaimProcsChanged[i],claimProcRead,out string errorText)");
		}
		#endregion S6, S11, S12

		#region saveClaimProc's questions and Edit Procedure's case; deleteClaimProc's Opener; S5 logs
		[TestMethod]
		public void SaveClaimProc_TheOverpaidQuestion_AskedAndSentAgainWithTheAnswer_ProcEditInTheQuery() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerProblem("saveClaimProc",409,ApiClaims.CodeQuestion,"A question.",YesNoQuestion("overpaid_procedures"));
			Fake.AnswerJson("saveClaimProc",new ClaimProc { ClaimProcNum=5 });
			List<string> listAsked=new List<string>();
			Assert.IsTrue(B.ClaimsEditRouted.SaveClaimProc(new B.ClaimProc { ClaimProcNum=5,InsPayAmt=90 },out string errorText,apiQuestion => {
				listAsked.Add(apiQuestion.Code);
				return "Yes";
			},ApiClaims.ContextProcEdit),errorText);
			CollectionAssert.AreEqual(new[] { "overpaid_procedures" },listAsked);
			List<FakeClaimsApi.Call> listSaves=Fake.Calls.Where(x => x.OperationId=="saveClaimProc").ToList();
			Assert.AreEqual(2,listSaves.Count);
			Assert.IsNull(listSaves[0].BodyJson!["Answers"]);
			Assert.AreEqual("Yes",(string)listSaves[1].BodyJson!["Answers"]!["overpaid_procedures"]!);
			Assert.IsTrue(listSaves.All(x => x.Query=="?Context=ProcEdit"));
		}

		[TestMethod]
		public void SaveClaimProc_QuestionCancelled_FalseWithoutText_NoAsker_ARefusal() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.AnswerProblem("saveClaimProc",409,ApiClaims.CodeQuestion,"Remaining amount is negative.",YesNoQuestion("overpaid_procedures"));
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaimProc(new B.ClaimProc { ClaimProcNum=5 },out string errorText,apiQuestion => null));
			Assert.AreEqual("",errorText,"Staff cancelled: nothing written, nothing to show.");
			Assert.AreEqual(1,Fake.Calls.Count(x => x.OperationId=="saveClaimProc"));
			Assert.IsFalse(B.ClaimsEditRouted.SaveClaimProc(new B.ClaimProc { ClaimProcNum=5 },out errorText));
			Assert.AreNotEqual("",errorText,"Without an asker the question is a refusal, shown.");
			Assert.AreEqual("",Fake.Calls.Last(x => x.OperationId=="saveClaimProc").Query.TrimStart('?'),"No Context as published.");
		}

		[TestMethod]
		public void DeleteClaimProc_ClaimProcWindowFromEditProcedure_TheOpenerToo() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.Answer("deleteClaimProc",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=5 },out _,ApiClaims.ContextClaimProcWindow,ApiClaims.ContextProcEdit));
			Assert.AreEqual("?Context=ClaimProcWindow&Opener=ProcEdit",Fake.Calls.Last().Query);
		}

		///<summary>The delete says that the window was opened from an ERA's payment; from Edit Claim and the other payment windows it names no opener.</summary>
		[TestMethod]
		public void DeleteClaimProc_ClaimProcWindowFromAnErasPayment_TheOpener_NoneFromEditClaim() {
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=5 },"\"3\"");
			Fake.Answer("deleteClaimProc",call => new FakeAnswer { Status=204,Body="" });
			Assert.IsTrue(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=5 },out _,ApiClaims.ContextClaimProcWindow,ApiClaims.OpenerEraClaimPay));
			Assert.AreEqual("?Context=ClaimProcWindow&Opener=EraClaimPay",Fake.Calls.Last().Query);
			Assert.IsTrue(B.ClaimsEditRouted.DeleteClaimProc(new B.ClaimProc { ClaimProcNum=5 },out _,ApiClaims.ContextClaimProcWindow,null));
			Assert.AreEqual("?Context=ClaimProcWindow",Fake.Calls.Last().Query);
			string body=MethodBody(ReadSource("OpenPmsDental","Forms","FormEtrans835ClaimPay.cs"),"private void gridMain_CellDoubleClick(");
			AssertBefore(body,"formClaimProc.IsOpenedFromEraClaimPay=true;","formClaimProc.ShowDialog();");
			foreach(string form in new[] { "FormClaimEdit.cs","FormClaimPayPreAuth.cs","FormClaimPayTotal.cs","FormProcEdit.cs" }) {
				Assert.IsFalse(ReadSource("OpenPmsDental","Forms",form).Contains("IsOpenedFromEraClaimPay"),form);
			}
		}

		[TestMethod]
		public void ClaimProcWindow_Wiring_TheOutageCaught_TheApisChecks_TheLogsTheApis() {
			string source=ReadSource("OpenPmsDental","Forms","FormClaimProc.cs");
			string bodyServed=MethodBody(source,"private static bool IsClaimsAreaServedNow(");
			AssertBefore(bodyServed,"catch(OpenPmsDentalBusiness.Api.ApiException ex) {","return true;");
			string bodyDelete=MethodBody(source,"private void butDelete_Click(");
			StringAssert.Contains(bodyDelete,"if(IsClaimsAreaServedNow()) {");
			StringAssert.Contains(bodyDelete,"IsOpenedFromProcEdit ? OpenPmsDentalBusiness.Api.ApiClaims.ContextProcEdit");
			StringAssert.Contains(bodyDelete,": IsOpenedFromEraClaimPay ? OpenPmsDentalBusiness.Api.ApiClaims.OpenerEraClaimPay : null");
			Assert.IsFalse(bodyDelete.Contains("if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed())"),"Gap (a): no outage escapes the click.");
			string bodySave=MethodBody(source,"private void butSave_Click(");
			Assert.IsFalse(bodySave.Contains("ApiClaims.IsClaimsAreaServed()"),"Gap (a).");
			AssertBefore(bodySave,"bool isServedSave=_doSaveToDb && IsClaimsAreaServedNow();",
				"if(!isServedSave && !(IsReadThroughApi && IsLogTheApis) && IsProc && ClaimL.AreCreditsGreaterThanProcFee(GetListClaimProcHypothetical())) {");
			AssertBefore(bodySave,"ClaimsEditRouted.SaveClaimProc(_claimProc,out string errorText,ClaimsApiQuestionL.Ask,","ClaimProcs.Update(_claimProc,_claimProcOld);");
			AssertBefore(bodySave,"if(IsLogTheApis) {","SecurityLogs.MakeLogEntry(EnumPermType.InsPayEdit,");
			AssertBefore(bodySave,"if(IsLogTheApis) {","MakeAuditTrailEntries();");
			AssertBefore(bodySave,"if(IsLogTheApis) {","ClaimProcs.CreateAuditTrailEntryForOverrides(_claimProc,_claimProcOld);");
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimPayTotal.cs"),"private void gridMain_CellDoubleClick("),
				"formClaimProc.IsLogTheApis=IsServed;");
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormClaimPayPreAuth.cs"),"formClaimProc.IsLogTheApis=IsServed;");
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormEtrans835ClaimPay.cs"),"formClaimProc.IsLogTheApis=EraClaimPayRouted!=null;",
				"D23 (d4c17a0): served, receiveEraClaim writes the window's logs, so the ERA window writes none of its own.");
			string bodyAsk=MethodBody(ReadSource("OpenPmsDental","Logic","ClaimsApiQuestionL.cs"),"public static string? Ask(");
			StringAssert.Contains(bodyAsk,"There are ICD-9 codes attached to a procedure.  Would you like to send the claim without the ICD-9 codes? ");
			AssertBefore(bodyAsk,"if(apiQuestion.Code==CodeOverpaidProcedures) {","return null;");
		}
		#endregion saveClaimProc

		#region S7, S8: the deposit
		[TestMethod]
		public void UpdateDeposit_EditDepositsCase_DepositNumAlone() {
			Fake.AnswerJson("getClaimPayment",new ClaimPayment { ClaimPaymentNum=90 },"\"6\"");
			Fake.AnswerJson("updateClaimPayment",new ClaimPayment { ClaimPaymentNum=90,DepositNum=33 });
			B.ClaimPayment claimPayment=new B.ClaimPayment { ClaimPaymentNum=90,CheckAmt=80,DepositNum=33,CarrierName="Synthetic Dental Co" };
			B.ClaimPaymentsRouted.UpdateDeposit(claimPayment,isDepNew:true);
			FakeClaimsApi.Call call=Fake.Calls.Last();
			Assert.AreEqual("?Context=DepositEdit",call.Query);
			Assert.AreEqual(33L,(long)call.BodyJson!["DepositNum"]!);
			Assert.AreEqual(1,call.BodyJson!.AsObject().Count);
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormDepositEdit.cs"),"ClaimPaymentsRouted.UpdateDeposit(claimPaymentSelected,IsNew);");
		}
		#endregion S7, S8

		#region S14, S16, S18, S22: Resend, the Send answer's ICD-9 question, Procedures Not Billed, a blank date
		[TestMethod]
		public void Resend_TheNextInsurancesQuestion_AskedAndSentAgainWithTheAnswer() {
			Fake.AnswerJson("getClaim",new Claim { ClaimNum=81 },"\"3\"");
			ProblemQuestion problemQuestion=new ProblemQuestion { Code=B.ClaimsNextInsurance.CodeNextInsuranceClaims,
				Text="There is at least one unsent claim for the next insurance on the received procedures.",
				Choices=new List<ProblemQuestionChoicesItem> { new ProblemQuestionChoicesItem { Label="Waiting to send",Value=B.ClaimsNextInsurance.ChoiceWaitingToSend } } };
			Fake.AnswerProblem("resendClaim",409,ApiClaims.CodeQuestion,"A question.",problemQuestion);
			Fake.AnswerJson("resendClaim",new Claim { ClaimNum=81 });
			Claim? claim=ApiClaims.ResendClaim(81,true,apiQuestion => B.ClaimsNextInsurance.ChoiceWaitingToSend);
			Assert.AreEqual(81L,claim!.ClaimNum);
			List<FakeClaimsApi.Call> listResends=Fake.Calls.Where(x => x.OperationId=="resendClaim").ToList();
			Assert.AreEqual(2,listResends.Count);
			Assert.AreEqual(B.ClaimsNextInsurance.ChoiceWaitingToSend,
				(string)listResends[1].BodyJson!["Answers"]![B.ClaimsNextInsurance.CodeNextInsuranceClaims]!);
			Assert.IsTrue((bool)listResends[1].BodyJson!["AsReplacement"]!);
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs"),"private bool ResendClaimRouted("),
				"isSent=ClaimsSendRouted.Resend(_claim.ClaimNum,_isResendReplacement.Value,x => MessageBox.Show(this,x),ClaimsApiQuestionL.Ask,claimLaunchReport);");
		}

		[TestMethod]
		public void CreateRequest_S18_TheFlagsOnlyWhenSet() {
			CreateClaimsFromProceduresRequest request=ApiClaims.MakeCreateRequest(7,new List<long> { 31 },"P",0,0,null,ApiClaims.SourceProcNotBilled);
			ApiClaims.SetHasClaims(request,true,false,false);
			Assert.IsTrue(request.HasPriClaim==true);
			Assert.IsNull(request.HasSecClaim);
			Assert.IsNull(request.HasTertiaryClaim);
			ApiClaims.SetHasClaims(request,false,false,false);
			Assert.IsNull(request.HasPriClaim,"A request without them is as before.");
			string source=ReadSource("OpenPmsDental","Logic","ClaimL.cs");
			StringAssert.Contains(source,"return CreateClaimFromWrapperRouted(isVerbose,createClaimDataWrapper,hasPrimaryClaim,hasSecondaryClaim,hasTertiaryClaim);");
			StringAssert.Contains(MethodBody(source,"private static CreateClaimDataWrapper CreateClaimFromWrapperRouted("),
				"OpenPmsDentalBusiness.Api.ApiClaims.SetHasClaims(createClaimsFromProceduresRequest,hasPrimaryClaim,hasSecondaryClaim,hasTertiaryClaim);");
		}

		[TestMethod]
		public void InsuranceAdjustment_S22_ABlankDateIsNoDate_OnAddAndEdit() {
			Fake.AnswerJson("createInsuranceAdjustment",new ClaimProc { ClaimProcNum=50 });
			B.ClaimProc claimProc=new B.ClaimProc { PatNum=7,PlanNum=5,InsSubNum=6,ProcDate=DateTime.MinValue,InsPayAmt=20 };
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,isNew:true,out string errorText),errorText);
			Assert.AreEqual("0001-01-01",(string)Fake.Calls.Last().BodyJson!["ProcDate"]!);
			Fake.AnswerJson("getClaimProc",new ClaimProc { ClaimProcNum=50 },"\"2\"");
			Fake.AnswerJson("updateClaimProc",new ClaimProc { ClaimProcNum=50 });
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,isNew:false,out errorText),errorText);
			Assert.AreEqual("0001-01-01",(string)Fake.Calls.Last().BodyJson!["ProcDate"]!);
			claimProc.ProcDate=new DateTime(2026,12,10);
			Assert.IsTrue(B.ClaimsLeftoversRouted.SaveInsAdjustment(claimProc,isNew:false,out errorText),errorText);
			Assert.AreEqual("2026-12-10",(string)Fake.Calls.Last().BodyJson!["ProcDate"]!);
		}
		#endregion S14, S16, S18, S22

		#region S24, S26, gaps (b) and (c)
		[TestMethod]
		public void PayAsTotal_S24_TheCurrentClinicSent_TheSplitsReadBack() {
			B.ClaimsOutsideRouted.FuncReadClaimProcOverride=x => null;
			B.ClaimsOutsideRouted.FuncRefreshProcCodesOverride=() => { };
			B.ClaimsOutsideRouted.FuncReadPaySplitOverride=x => new B.PaySplit { SplitNum=x,SplitAmt=25,UnearnedType=3 };
			Fake.AnswerJson("transferClaimsPayAsTotal",new TransferClaimsPayAsTotalResponse { PaymentNums=new List<long> { 61 },PaySplitNums=new List<long> { 62 } });
			B.ClaimTransferResult claimTransferResult=B.ClaimsOutsideRouted.TransferClaimsPayAsTotal(7,"text");
			Assert.AreEqual(B.Clinics.ClinicNum,(long)Fake.Calls.Single().BodyJson!["ClinicNum"]!);
			Assert.AreEqual(62L,claimTransferResult.ListPaySplitsInserted.Single().SplitNum,"As the program's result holds them (Family Balancer counts them).");
			string body=ReadSource("OpenPmsDentalBusiness","Data Interface","ClaimProcs.cs");
			StringAssert.Contains(body,"payment.ClinicNum=Claims.GetClaim(claimNum)?.ClinicNum??0;");
			Assert.IsFalse(body.Contains("payment.ClinicNum=claimNum;"),"S24: the bug fixed on both paths.");
		}

		[TestMethod]
		public void PlanRepair_S26_TheContextInTheBody_OtherDeletesWithout() {
			Fake.AnswerJson("reassignClaimReferences",JsonNode.Parse("{\"RowsChanged\":{\"claimproc\":1}}")!);
			B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(6,"Not allowed to delete: ",isPlanRepair:true);
			Assert.AreEqual(ApiClaims.ContextPlanRepair,(string)Fake.Calls.Last().BodyJson!["Context"]!);
			B.ClaimsOutsideRouted.DeleteSubscriberClaimProcs(6,"Not allowed to delete: ");
			Assert.IsNull(Fake.Calls.Last().BodyJson!["Context"]);
			StringAssert.Contains(MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","InsSubs.cs"),"public static bool ValidatePlanNum("),
				"InsSubs.Delete(insSub.InsSubNum,isPlanRepair:true);");
		}

		[TestMethod]
		public void Gaps_TheDetachAtFinalization_TheUndoDuringAnOutage() {
			string bodyUi=MethodBody(ReadSource("OpenPmsDental","Logic","EtransL.cs"),"public static bool FinalizeBatchPayment(");
			AssertBefore(bodyUi,"listClaims=x835.GetClaimsForFinalization();","catch(OpenPmsDentalBusiness.Api.ApiException ex) {");
			AssertBefore(bodyUi,"MessageBox.Show(ClaimsAreaRouted.GetUserText(ex));","if(listClaims.Count==0) {");
			string sourceAuto=ReadSource("OpenPmsDentalBusiness","Data Interface","Etranss.cs");
			AssertBefore(sourceAuto,"listClaimsForFinalization=x835.GetClaimsForFinalization(listMatchedClaims);","automationResult.PaymentFinalizationError=ClaimsAreaRouted.GetUserText(ex);");
			string bodyDelete=MethodBody(ReadSource("OpenPmsDentalBusiness","Data Interface","Procedures.cs"),"public static void Delete(long procNum,bool forceDelete=false,bool hideGraphics=false) {");
			AssertBefore(bodyDelete,"if(isClaimsAreaServed && (!forceDelete || ClaimProcs.RefreshForProc(procNum).Count>0)) {",
				"ClaimsOutsideRouted.DeleteProcedureClaimProcs(procNum,forceDelete);");
			AssertBefore(bodyDelete,"if(!isClaimsAreaServed) {\r\n\t\t\t\tcommand=\"DELETE from claimproc","PayPlanCharges.DeleteForProc(procNum);");
		}
		#endregion S24, S26, gaps
	}
}
