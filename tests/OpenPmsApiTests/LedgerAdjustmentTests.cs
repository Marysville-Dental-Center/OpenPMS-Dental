// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.10 to 4.13): adjustments through the OpenPMS API against the fake one: the request, what the window's row holds afterwards, the questions, a refusal,
// someone else's change and an answer lost. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerAdjustmentTests {
		private const string ADJUSTMENTS="adjustments";
		private const long ADJ=81;
		private static readonly string[] _arrayNone=Array.Empty<string>();
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.Adjustment MakeAdjustment(Action<B.Adjustment>? action=null) {
			B.Adjustment adjustment=new B.Adjustment { AdjDate=new DateTime(2026,12,1),AdjAmt=-25.5,PatNum=5,AdjType=31,ProvNum=2,AdjNote="Courtesy",ProcDate=new DateTime(2026,11,30),ProcNum=41,
				ClinicNum=3 };
			action?.Invoke(adjustment);
			return adjustment;
		}

		///<summary>The adjustment stored, and the window's copy of it.</summary>
		private (B.Adjustment adjustment,B.Adjustment adjustmentOld) Open(Action<B.Adjustment>? action=null) {
			B.Adjustment adjustmentOld=MakeAdjustment(x => { x.AdjNum=ADJ; x.DateEntry=new DateTime(2026,12,1); });
			action?.Invoke(adjustmentOld);
			_kit.Store(ADJUSTMENTS,ADJ,adjustmentOld);
			_kit.ServeUpdate(ApiOperations.UpdateAdjustment,ADJUSTMENTS);
			_kit.ServeDelete(ApiOperations.DeleteAdjustment,ADJUSTMENTS);
			return (adjustmentOld.Clone(),adjustmentOld);
		}

		#region The area
		[TestMethod]
		public void TheArea_IsOff_WithItsFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Ledger,"Switched on in a later release.");
			Assert.AreEqual(("/payments","LedgerArea"),ApiRouting.GetFeature(ApiArea.Ledger));
			Assert.AreEqual("payments, adjustments and payment plans",ApiRouting.GetAreaText(ApiArea.Ledger));
			CollectionAssert.IsSubsetOf(new[] { "getAdjustment","createAdjustment","updateAdjustment","deleteAdjustment","createAdjustments","createSalesTaxAdjustments" },
				ApiRouting.GetOperationIds(ApiArea.Ledger).ToList());
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			ApiRouting.FuncIsRoutedOverride=null;//as in the program: the area is not in AreasInThisBuild
			Assert.IsFalse(LedgerCalls.IsOn());
			Assert.IsFalse(LedgerCalls.IsRouted());
			foreach(Action action in new Action[] { () => B.Adjustments.Insert(MakeAdjustment()),() => B.Adjustments.Update(MakeAdjustment()),() => B.Adjustments.Delete(MakeAdjustment()) }) {
				Exception? exception=null;
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"The direct code writes to a database, and this suite has none.");
				Assert.IsNotInstanceOfType<ApiException>(exception);
				Assert.IsNotInstanceOfType<InvalidOperationException>(exception,"The guard is for the area on.");
			}
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			AssertStops("Adjustments.Insert",() => B.Adjustments.Insert(MakeAdjustment()));
			AssertStops("Adjustments.Delete",() => B.Adjustments.Delete(MakeAdjustment()));
			AssertStops("Adjustments.DeleteForProcedure",() => B.Adjustments.DeleteForProcedure(41));
			AssertStops("Adjustments.UndoFinanceOrBillingCharges",() => B.Adjustments.UndoFinanceOrBillingCharges(DateTime.Today,false));
			AssertStops("Adjustments.UndoLateCharges",() => B.Adjustments.UndoLateCharges(DateTime.Today));
			_kit.AssertRequests();
		}
		#endregion The area

		#region Add Adjustment
		[TestMethod]
		public void Create_SendsTheWindowsAdjustment_AndTakesWhatIsStored() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS,x => x["SecUserNumEntry"]=7);
			B.Adjustment adjustment=MakeAdjustment();
			AdjustmentSaves.Create(adjustment,10.5m,true,new[] { AdjustmentSaves.CodeOverpaidProcedure },_kit.Yes);
			AssertJson("{'AdjDate':'2026-12-01','AdjAmt':-25.5,'PatNum':5,'AdjType':31,'ProvNum':2,'AdjNote':'Courtesy','ProcDate':'2026-11-30','ProcNum':41,'ClinicNum':3,"
				+"'PercentOfFee':10.5,'IsFromCollections':true,'Answers':{'overpaid_procedure':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /adjustments");
			Assert.IsTrue(_kit.IsStored(ADJUSTMENTS,adjustment.AdjNum));
			Assert.AreEqual(7,adjustment.SecUserNumEntry);
			Assert.AreEqual(-25.5,adjustment.AdjAmt);
			Assert.AreEqual(0,_kit.ListAsked.Count);
		}

		///<summary>The other sign is stored as it is typed, and one without a procedure or an amount goes too.</summary>
		[TestMethod]
		public void Create_KeepsTheSign_AndNoneIsNull() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			B.Adjustment adjustment=MakeAdjustment(x => { x.AdjAmt=0; x.ProcNum=0; x.ProcDate=DateTime.MinValue; x.ClinicNum=0; });
			AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes);
			AssertJson("{'AdjDate':'2026-12-01','AdjAmt':0,'PatNum':5,'AdjType':31,'ProvNum':2,'AdjNote':'Courtesy','ProcDate':null,'ProcNum':null,'ClinicNum':null}",_kit.GetBody());
			Assert.AreEqual(0,adjustment.ProcNum);
			Assert.AreEqual(DateTime.MinValue,adjustment.ProcDate);
		}

		[TestMethod]
		public void Create_AQuestionTheWindowDidNotAsk_IsAsked_AndTheAnswerIsSent() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			_kit.Api.RefusalNext=ProceduresApiKit.Question(AdjustmentSaves.CodeOverpaidProcedure,"Remaining amount is negative.  Continue?");
			B.Adjustment adjustment=MakeAdjustment();
			AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes);
			CollectionAssert.AreEqual(new[] { "overpaid_procedure" },_kit.ListAsked);
			AssertJson("{'overpaid_procedure':'Yes'}",_kit.GetBody()["Answers"]);
			List<string> listKeys=_kit.GetKeys();
			Assert.AreEqual(2,listKeys.Distinct().Count(),"The answered request is another request.");
			_kit.AssertRequests("POST /adjustments","POST /adjustments");
			//and Cancel saves nothing
			_kit.Api.RefusalNext=ProceduresApiKit.Question(AdjustmentSaves.CodeOverpaidProcedure,"Remaining amount is negative.  Continue?");
			B.Adjustment adjustment2=MakeAdjustment();
			ApiException apiException=Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => AdjustmentSaves.Create(adjustment2,null,false,_arrayNone,_kit.Cancel));
			Assert.AreEqual("",LedgerCalls.GetUserText(apiException));
			Assert.AreEqual(0,adjustment2.AdjNum);
			_kit.AssertRequests("POST /adjustments");
		}

		///<summary>Save pressed again after an answer that never came: the same request with the same key, and one adjustment.</summary>
		[TestMethod]
		public void Create_AfterALostAnswer_IsTheSameSave() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			_kit.Api.CountAnswersToLose=10;//the transport tries some times itself
			B.Adjustment adjustment=MakeAdjustment();
			ApiException apiException=Assert.Throws<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"nothing is saved twice");
			Assert.IsTrue(LedgerCalls.IsUnfinished(adjustment));
			_kit.Api.CountAnswersToLose=0;
			AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			Assert.IsTrue(_kit.IsStored(ADJUSTMENTS,adjustment.AdjNum));
			Assert.IsFalse(LedgerCalls.IsUnfinished(adjustment));
		}

		///<summary>save_stopped: something was written. The text says so, and the same button finishes it.</summary>
		[TestMethod]
		public void Create_StoppedPartWay_SaysSo_AndTheSameSaveGoesOn() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(500,"save_stopped","The save stopped");
			B.Adjustment adjustment=MakeAdjustment();
			ApiException apiException=Assert.Throws<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"saved only in part");
			AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.IsTrue(_kit.IsStored(ADJUSTMENTS,adjustment.AdjNum));
		}

		///<summary>Stopped part-way, and what it wrote was changed or the save was closed by a person since: every further Save keeps its key, or a second adjustment would be made.</summary>
		[TestMethod]
		public void Create_StoppedAndThenChanged_NeverMakesASecondOne() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			B.Adjustment adjustment=MakeAdjustment();
			foreach((int status,string code) in new[] { (500,"save_stopped"),(409,"record_changed"),(409,"save_closed"),(409,"record_changed") }) {
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(status,code,"The record was changed since");
				Assert.Throws<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes));
			}
			Assert.AreEqual(4,_kit.GetKeys().Count);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
		}

		[TestMethod]
		public void Create_Refused_ShowsTheWords_AndLogsNone() {
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,ADJUSTMENTS);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"overpaid_procedure","Cannot create a negative adjustment exceeding the remaining amount on the procedure.");
			B.Adjustment adjustment=MakeAdjustment();
			ApiException apiException=Assert.Throws<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,_kit.Yes));
			Assert.AreEqual("Cannot create a negative adjustment exceeding the remaining amount on the procedure.",LedgerCalls.GetUserText(apiException));
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("Cannot create")));
			Assert.AreEqual(0,adjustment.AdjNum);
			Assert.AreEqual(0,_kit.Api.Documents.Count);
		}
		#endregion Add Adjustment

		#region Edit Adjustment
		[TestMethod]
		public void Update_SendsWhatChanged_WithTheETag() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			adjustment.AdjAmt=-30;
			adjustment.ProvNum=4;
			AdjustmentSaves.Update(adjustment,adjustmentOld,null,new[] { AdjustmentSaves.CodeSplitProviderChanged },_kit.Yes);
			AssertJson("{'AdjAmt':-30,'ProvNum':4,'Answers':{'split_provider_changed':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("GET /adjustments/81","PUT /adjustments/81");
			Assert.AreEqual(-30,(double)_kit.GetStored(ADJUSTMENTS,ADJ)["AdjAmt"]!);
		}

		///<summary>The API refuses a save without a change (400), so none is sent, and Edit Adjustment has no line in the Audit Trail of what nobody changed.</summary>
		[TestMethod]
		public void Update_WithNothingChanged_SendsNothing_AndThereIsNoLine() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			Assert.IsFalse(AdjustmentSaves.Update(adjustment,adjustmentOld,20,new[] { AdjustmentSaves.CodeCollectionsSynched },_kit.Yes));
			_kit.AssertRequests();
			adjustment.AdjNote="Changed";
			Assert.IsTrue(AdjustmentSaves.Update(adjustment,adjustmentOld,null,_arrayNone,_kit.Yes));
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormAdjust.cs");
			int index=source.IndexOf("private void SaveRouted(",StringComparison.Ordinal);
			string method=source.Substring(index,source.IndexOf("private void ShowSame(",StringComparison.Ordinal)-index);
			StringAssert.Contains(method,"AdjustmentSaves.Update(");
			Assert.IsFalse(method.Contains("MakeLogEntry"),"The API writes the line of what it saves.");
			StringAssert.Contains(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormInstallmentPlanEdit.cs"),"ApiRows.Update(InstallmentPlanCur,_installmentPlanOld);");
		}

		///<summary>Number 79: a discount plan's adjustment is stored as negative, so the window's check of a dynamic payment plan counts it as one.</summary>
		[TestMethod]
		public void EditAdjustment_ADiscountPlansTypeIsNegative_OnADynamicPlanToo() {
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormAdjust.cs");
			int index=source.IndexOf("if(isDPP) {",StringComparison.Ordinal);
			StringAssert.Contains(source.Substring(index,500),"if(listTypeNeg.SelectedIndex!=-1 || isDiscountPlanAdj) {");
		}

		[TestMethod]
		public void Update_OfWhatSomeoneElseChanged_IsRefused_AndNothingIsSent() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			_kit.GetStored(ADJUSTMENTS,ADJ)["AdjNote"]="Another note";
			adjustment.AdjAmt=-30;
			ApiPreconditionFailedException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AdjustmentSaves.Update(adjustment,adjustmentOld,null,_arrayNone,_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(exception),"adjustment");
			_kit.AssertRequests("GET /adjustments/81");
			//changed between the read and the save: the API's own 412
			(adjustment,adjustmentOld)=Open();
			adjustment.AdjAmt=-30;
			_kit.Api.ActionBeforeWrite=() => _kit.GetStored(ADJUSTMENTS,ADJ)["AdjNote"]="Another note";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AdjustmentSaves.Update(adjustment,adjustmentOld,null,_arrayNone,_kit.Yes));
			Assert.AreEqual(-25.5,(double)_kit.GetStored(ADJUSTMENTS,ADJ)["AdjAmt"]!);
		}

		///<summary>READS-PAYMENTS: the version that the window read goes with the save, without a read. One that is no longer the stored one is looked at: another change than of the adjustment stops nothing.</summary>
		[TestMethod]
		public void Update_WithTheVersionTheWindowRead_ReadsNothing() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			adjustment.AdjAmt=-30;
			AdjustmentSaves.Update(adjustment,adjustmentOld,null,_arrayNone,_kit.Yes,FakeSetupListsApi.ETagOf(_kit.GetStored(ADJUSTMENTS,ADJ)));
			_kit.AssertRequests("PUT /adjustments/81");
			(adjustment,adjustmentOld)=Open();
			adjustment.AdjAmt=-35;
			AdjustmentSaves.Update(adjustment,adjustmentOld,null,_arrayNone,_kit.Yes,"\"before\"");
			_kit.AssertRequests("PUT /adjustments/81","GET /adjustments/81","PUT /adjustments/81");
			Assert.AreEqual(-35,(double)_kit.GetStored(ADJUSTMENTS,ADJ)["AdjAmt"]!);
			AdjustmentSaves.Delete(adjustment,adjustment.Clone(),"\"before\"");
			_kit.AssertRequests("DELETE /adjustments/81","GET /adjustments/81","DELETE /adjustments/81");
		}

		///<summary>Procedure Info puts an adjustment that was there before on its procedure.</summary>
		[TestMethod]
		public void Update_WithoutTheOldRow_SendsWhatDiffersFromWhatIsStored() {
			(B.Adjustment adjustment,B.Adjustment _)=Open(x => { x.ProcNum=0; x.ProcDate=DateTime.MinValue; });
			adjustment.ProcNum=42;
			adjustment.ProcDate=new DateTime(2026,12,2);
			B.Adjustments.Update(adjustment);
			AssertJson("{'ProcDate':'2026-12-02','ProcNum':42}",_kit.GetBody());
			_kit.TakeRequests();
			B.Adjustments.Update(adjustment);
			_kit.AssertRequests("GET /adjustments/81");
		}

		[TestMethod]
		public void Delete_IsKnownByItsETag_AlsoAfterALostAnswer() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			_kit.Api.CountAnswersToLose=1;
			Exception? exception=null;
			try {
				AdjustmentSaves.Delete(adjustment,adjustmentOld);
			}
			catch(ApiException ex) {
				exception=ex;
			}
			if(exception!=null) {
				AdjustmentSaves.Delete(adjustment,adjustmentOld);//gone already: no failure
			}
			Assert.IsFalse(_kit.IsStored(ADJUSTMENTS,ADJ));
			Assert.IsFalse(LedgerCalls.IsUnfinished(adjustment));
		}

		[TestMethod]
		public void Delete_Refused_KeepsIt() {
			(B.Adjustment adjustment,B.Adjustment adjustmentOld)=Open();
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"in_use","Cannot delete adjustment while a payment split is attached.");
			ApiException apiException=Assert.Throws<ApiException>(() => AdjustmentSaves.Delete(adjustment,adjustmentOld));
			Assert.AreEqual("Cannot delete adjustment while a payment split is attached.",LedgerCalls.GetUserText(apiException));
			Assert.IsTrue(_kit.IsStored(ADJUSTMENTS,ADJ));
		}
		#endregion Edit Adjustment

		#region Several at once
		private void ServeMany(ApiOperation apiOperation,params JsonNode[] arraySkipped) {
			_kit.Api.Serve(apiOperation,call => {
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNode in call.Body["Items"] as JsonArray??new JsonArray()) {
					jsonArray.Add(_kit.Add<B.Adjustment>(ADJUSTMENTS,jsonNode!.AsObject()).DeepClone());
				}
				return new JsonObject { ["Items"]=jsonArray,["Skipped"]=new JsonArray(arraySkipped),["LedgerSaveNum"]=1 };
			});
		}

		[TestMethod]
		public void CreateMany_IsOneSave_InTheListsOrder() {
			ServeMany(ApiOperations.CreateAdjustments);
			List<B.Adjustment> listAdjustments=new List<B.Adjustment> { MakeAdjustment(),MakeAdjustment(x => { x.AdjAmt=0; x.ProcNum=42; }) };
			AdjustmentSaves.CreateMany(new object(),5,listAdjustments,false,new[] { AdjustmentSaves.CodeCollectionsSynched },_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Allocated",(string?)body["CountCredits"]);
			Assert.AreEqual(2,body["Items"]!.AsArray().Count);
			AssertJson("{'collections_synched':'Yes'}",body["Answers"]);
			_kit.AssertRequests("POST /adjustments/Many");
			CollectionAssert.AreEqual(new[] { -25.5,0d },listAdjustments.Select(x => (double)_kit.GetStored(ADJUSTMENTS,x.AdjNum)["AdjAmt"]!).ToArray());
		}

		[TestMethod]
		public void SalesTax_ReturnsWhichHadItAlready() {
			ServeMany(ApiOperations.CreateSalesTaxAdjustments,new JsonObject { ["ProcNum"]=41,["Reason"]="AlreadyTaxed" },new JsonObject { ["ProcNum"]=43,["Reason"]="IsSalesTax" });
			CollectionAssert.AreEqual(new List<long> { 41 },AdjustmentSaves.CreateSalesTax(new object(),new List<long> { 41,42,43 }));
			AssertJson("{'ProcNums':[41,42,43]}",_kit.GetBody());
			_kit.AssertRequests("POST /adjustments/SalesTax");
		}
		#endregion Several at once
	}
}
