// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14, 4.24 and 4.28): repeating charges, a pending recurring charge, and the runs of finance, billing and late charges through the OpenPMS API against
// the fake one: the request, what is stored, the run's progress until its end, and a refusal. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerChargeTests {
		private const string REPEATCHARGES="repeatcharges";
		private const long REPEAT=61;
		private static readonly string[] _arrayNone=Array.Empty<string>();
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			AccountChargeRuns.IntervalForTests=TimeSpan.FromMilliseconds(5);
			_kit.Api.Serve(ApiOperations.SaveRepeatCharge,call => {
				JsonObject body=call.Body.DeepClone().AsObject();
				body["UnearnedTypes"]=string.Join(",",body["UnearnedTypes"]!.AsArray().Select(x => x!.ToJsonString()));
				if(call.Body["RepeatChargeNum"]==null) {
					return _kit.Add<B.RepeatCharge>(REPEATCHARGES,body).DeepClone();
				}
				JsonObject jsonObject=_kit.GetStored(REPEATCHARGES,(long)call.Body["RepeatChargeNum"]!);
				Merge(jsonObject,body);
				return jsonObject.DeepClone();
			},call => call.Body["RepeatChargeNum"]==null ? "" : PathOf(REPEATCHARGES,(long)call.Body["RepeatChargeNum"]!));
			_kit.ServeDelete(ApiOperations.DeleteRepeatCharge,REPEATCHARGES);
		}

		[TestCleanup]
		public void TestCleanup() {
			AccountChargeRuns.IntervalForTests=null;
			_kit.Dispose();
		}

		private static B.RepeatCharge MakeRepeatCharge(Action<B.RepeatCharge>? action=null) {
			B.RepeatCharge repeatCharge=new B.RepeatCharge { PatNum=5,ProcCode="D9999",ChargeAmt=45,DateStart=new DateTime(2026,12,1),Note="Monthly",IsEnabled=true,UsePrepay=true,UnearnedTypes="77,78" };
			action?.Invoke(repeatCharge);
			return repeatCharge;
		}

		#region Repeating charges
		[TestMethod]
		public void Save_SendsTheChargeAndThePatientsBillingDay() {
			B.RepeatCharge repeatCharge=MakeRepeatCharge();
			RepeatChargeSaves.Save(repeatCharge,null,15,new[] { RepeatChargeSaves.CodeStartAfterStop },_kit.Yes);
			AssertJson("{'PatNum':5,'ProcCode':'D9999','ChargeAmt':45,'DateStart':'2026-12-01','DateStop':null,'Frequency':'Monthly','Note':'Monthly','CopyNoteToProc':false,'CreatesClaim':false,"
				+"'IsEnabled':true,'UsePrepay':true,'UnearnedTypes':[77,78],'BillingCycleDay':15,'Answers':{'start_after_stop':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /repeatcharges/Save");
			Assert.IsTrue(_kit.IsStored(REPEATCHARGES,repeatCharge.RepeatChargeNum));
			Assert.AreEqual("77,78",repeatCharge.UnearnedTypes);
			//without a window
			B.RepeatCharge repeatCharge2=MakeRepeatCharge(x => { x.UsePrepay=false; x.UnearnedTypes=""; });
			long repeatChargeNum2=B.RepeatCharges.Insert(repeatCharge2);
			Assert.AreEqual(repeatCharge2.RepeatChargeNum,repeatChargeNum2);
			Assert.IsFalse(_kit.GetBody().ContainsKey("BillingCycleDay"));
			AssertJson("[]",_kit.GetBody()["UnearnedTypes"]);
		}

		///<summary>The software distributor's fields: only in its database, the eRx ones only of an eRx code, and no other amount when it is -1.</summary>
		[TestMethod]
		public void Save_SendsTheDistributorsFields_OnlyInItsDatabase() {
			JsonObject send(string procCode,double chargeAmtAlt) {
				B.RepeatCharge repeatCharge=MakeRepeatCharge(x => { x.ProcCode=procCode; x.Npi="1999999984"; x.ErxAccountId="100-EXAMPLE"; x.ProviderName="Example, Pat"; x.ChargeAmtAlt=chargeAmtAlt; });
				RepeatChargeSaves.Save(repeatCharge,null,null,Array.Empty<string>(),_kit.Yes);
				return _kit.GetBody();
			}
			string[] arrayErx={ "Npi","ErxAccountId","ProviderName" };
			JsonObject body=send("Z100",12);
			Assert.IsFalse(arrayErx.Append("ChargeAmtAlt").Any(x => body.ContainsKey(x)),"A practice.");
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName="DistributorKey",ValueString="1" });
			try {
				body=send("Z100",12);
				Assert.AreEqual("1999999984",(string?)body["Npi"]);
				Assert.AreEqual("100-EXAMPLE",(string?)body["ErxAccountId"]);
				Assert.AreEqual("Example, Pat",(string?)body["ProviderName"]);
				Assert.AreEqual(12m,(decimal)body["ChargeAmtAlt"]!);
				body=send("D9999",-1);
				Assert.IsFalse(arrayErx.Append("ChargeAmtAlt").Any(x => body.ContainsKey(x)));
			}
			finally {
				B.Prefs.UpdateValueForKey(new B.Pref { PrefName="DistributorKey",ValueString="0" });
			}
		}

		[TestMethod]
		public void Save_AndDelete_AStoredOne_TakeTheETag() {
			B.RepeatCharge repeatChargeOld=MakeRepeatCharge(x => x.RepeatChargeNum=REPEAT);
			_kit.Store(REPEATCHARGES,REPEAT,repeatChargeOld);
			B.RepeatCharge repeatCharge=repeatChargeOld.Copy();
			repeatCharge.ChargeAmt=50;
			RepeatChargeSaves.Save(repeatCharge,repeatChargeOld,null,_arrayNone,_kit.Yes);
			_kit.AssertRequests("GET /repeatcharges/61","POST /repeatcharges/Save");
			Assert.AreEqual(50,(double)_kit.GetStored(REPEATCHARGES,REPEAT)["ChargeAmt"]!);
			_kit.GetStored(REPEATCHARGES,REPEAT)["Note"]="Another";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => RepeatChargeSaves.Delete(repeatCharge,repeatCharge.Copy()));
			_kit.GetStored(REPEATCHARGES,REPEAT)["Note"]="Monthly";
			_kit.TakeRequests();
			RepeatChargeSaves.Delete(repeatCharge,repeatCharge.Copy());
			_kit.AssertRequests("GET /repeatcharges/61","DELETE /repeatcharges/61");
			Assert.IsFalse(_kit.IsStored(REPEATCHARGES,REPEAT));
		}

		[TestMethod]
		public void AddNow_AndChangeAmounts_AreOneSaveEach() {
			_kit.Api.Serve(ApiOperations.AddRepeatChargeNow,call => new JsonObject { ["ProcNum"]=41,["PayNum"]=71,["LedgerSaveNum"]=1 });
			RepeatChargeSaves.AddNow(new object(),MakeRepeatCharge(x => x.RepeatChargeNum=REPEAT),null);
			AssertJson("{'ChargeAmt':45,'Note':'Monthly','CopyNoteToProc':false,'UsePrepay':true,'UnearnedTypes':[77,78]}",_kit.GetBody());
			_kit.AssertRequests("POST /repeatcharges/61/AddNow");
			_kit.Api.Serve(ApiOperations.UpdateRepeatChargeAmounts,call => new JsonObject { ["Changed"]=new JsonArray(new JsonObject { ["RepeatChargeNum"]=REPEAT,["PatNum"]=5,["IsEnabled"]=true }),
				["LedgerSaveNum"]=1 });
			CollectionAssert.AreEqual(new[] { REPEAT },RepeatChargeSaves.ChangeAmounts(new object(),"D9999",45,50,0,DateTime.MinValue,true).ToArray());
			AssertJson("{'ProcCode':'D9999','ChargeAmt':45,'NewChargeAmt':50,'SuperFamilyHead':null,'DateStartFrom':null,'Which':'Enabled'}",_kit.GetBody());
			RepeatChargeSaves.ChangeAmounts(new object(),"D9999",45,50,9,new DateTime(2026,1,1),null);
			AssertJson("{'ProcCode':'D9999','ChargeAmt':45,'NewChargeAmt':50,'SuperFamilyHead':9,'DateStartFrom':'2026-01-01','Which':'Both'}",_kit.GetBody());
		}

		[TestMethod]
		public void DeletePending_SaysWhenItIsNoLongerPending() {
			_kit.Api.Serve(ApiOperations.DeletePendingRecurringCharge,call => null);
			Assert.IsTrue(B.RecurringCharges.DeletePending(31));
			_kit.AssertRequests("POST /workflow/billingcharges/recurringcharges/31/DeletePending");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"not_pending","It is not pending.");
			Assert.IsFalse(B.RecurringCharges.DeletePending(31));
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"card_busy","A run holds the card.");
			Assert.Throws<ApiException>(() => B.RecurringCharges.DeletePending(31));
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			AssertStops("RepeatCharges.Update",() => B.RepeatCharges.Update(MakeRepeatCharge()));
			AssertStops("RepeatCharges.UpdateChargeAmt",() => B.RepeatCharges.UpdateChargeAmt(REPEAT,5));
			AssertStops("RepeatCharges.Delete",() => B.RepeatCharges.Delete(MakeRepeatCharge()));
			AssertStops("RecurringCharges.Insert",() => B.RecurringCharges.Insert(new B.RecurringCharge()));
			AssertStops("RecurringCharges.Update",() => B.RecurringCharges.Update(new B.RecurringCharge()));
			AssertStops("RecurringCharges.Delete",() => B.RecurringCharges.Delete(31));
			_kit.AssertRequests();
		}
		#endregion Repeating charges

		#region Finance, billing and late charges
		private JsonObject MakeRun(string state,int done,Action<JsonObject>? action=null) {
			JsonObject jsonObject=new JsonObject { ["RunNum"]=501,["JobNum"]=7,["JobType"]="FinanceCharges",["State"]=state,["Total"]=10,["Done"]=done };
			action?.Invoke(jsonObject);
			return jsonObject;
		}

		[TestMethod]
		public void RunFinance_SendsTheWindowsSettings_AndIsWatchedToItsEnd() {
			_kit.Api.Serve(ApiOperations.RunFinanceCharges,call => MakeRun("Queued",0));
			WorkflowFinanceChargeRequest workflowFinanceChargeRequest=new WorkflowFinanceChargeRequest { Kind=AccountChargeRuns.KindFinance,ChargeDate=new DateOnly(2026,12,1),AgeOfAccount="Over30",
				BillingTypes=new List<long> { 40,41 },APR=18,AtLeast=2,OnlyIfOver=0.5m,IsCompound=false };
			WorkflowBillingChargeRun workflowBillingChargeRun=AccountChargeRuns.RunFinance(new object(),workflowFinanceChargeRequest,new[] { AccountChargeRuns.CodeChargedRecently },_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Finance",(string?)body["Kind"]);
			Assert.AreEqual("2026-12-01",(string?)body["ChargeDate"]);
			AssertJson("[40,41]",body["BillingTypes"]);
			AssertJson("{'charged_recently':'Yes'}",body["Answers"]);
			Assert.IsFalse(body.ContainsKey("BillingChargeAmount"));
			_kit.AssertRequests("POST /workflow/billingcharges/FinanceCharges");
			const string PATH="/workflow/billingchargeruns/501";
			_kit.Api.Documents[PATH]=MakeRun("Running",3);
			List<int> listDone=new List<int>();
			WorkflowBillingChargeRun runEnded=AccountChargeRuns.WaitForEnd(workflowBillingChargeRun,x => {
				listDone.Add(x.Done);
				if(listDone.Count==2) {
					_kit.Api.Documents[PATH]=MakeRun("Succeeded",10,y => y["AdjustmentsMade"]=4);
				}
			},CancellationToken.None);
			CollectionAssert.AreEqual(new[] { 0,3 },listDone);
			Assert.AreEqual(4,runEnded.AdjustmentsMade);
			//Stop: no longer watched, and asked to stop
			_kit.Api.Documents[PATH]=MakeRun("Running",3);
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			Assert.ThrowsExactly<OperationCanceledException>(() => AccountChargeRuns.WaitForEnd(workflowBillingChargeRun,x => cancellationTokenSource.Cancel(),cancellationTokenSource.Token));
			_kit.Api.Serve(ApiOperations.CancelWorkflowRun,call => new JsonObject { ["RunNum"]=501,["JobNum"]=1,["JobType"]="FinanceCharges",["State"]="Running",["Trigger"]="Manual",
				["Counts"]=new JsonObject() });
			_kit.TakeRequests();
			AccountChargeRuns.Stop(501);
			Assert.AreEqual(1,_kit.TakeRequests().Count(x => x.StartsWith("POST /workflow/runs/501",StringComparison.Ordinal)));
		}

		///<summary>A run that stopped goes on by its number alone, by the job it is of.</summary>
		[TestMethod]
		public void Continue_Undo_AndLateCharges() {
			_kit.Api.Serve(ApiOperations.RunFinanceCharges,call => MakeRun("Queued",0));
			_kit.Api.Serve(ApiOperations.RunLateCharges,call => MakeRun("Queued",0,x => x["JobType"]="LateCharges"));
			_kit.Api.Serve(ApiOperations.UndoFinanceCharges,call => MakeRun("Queued",0));
			_kit.Api.Serve(ApiOperations.UndoLateCharges,call => MakeRun("Queued",0));
			WorkflowBillingChargeRun runLate=AccountChargeRuns.RunLate(new object(),new WorkflowLateChargeRequest { ChargeDate=new DateOnly(2026,12,1),DaysFrom=30,DaysTo=60,BillingTypes=new List<long> { 40 },
				Percent=5,MinCharge=1,MaxCharge=20 });
			AssertJson("[40]",_kit.GetBody()["BillingTypes"]);
			AccountChargeRuns.Continue(new object(),runLate);
			AssertJson("{'ContinueRunNum':501}",_kit.GetBody());
			Assert.AreEqual(0,AccountChargeRuns.GetRunNumStopped(new ApiException("runLateCharges",409,"run_in_progress","","Running.")));
			//The refusal of a new run names the one that stopped, whoever started it.
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"run_stopped","A run did not get to its end",x => {
				x["detail"]="Run 499 did not get to its end.";
				x["references"]=new JsonArray(new JsonObject { ["kind"]="WorkflowRun",["num"]=499,["text"]="Run 499" });
			});
			ApiException apiException=Assert.Throws<ApiException>(() => AccountChargeRuns.RunLate(new object(),new WorkflowLateChargeRequest { ChargeDate=new DateOnly(2026,12,1),DaysFrom=30,DaysTo=60,
				BillingTypes=new List<long> { 40 },Percent=5,MinCharge=1,MaxCharge=20 }));
			Assert.AreEqual(499,AccountChargeRuns.GetRunNumStopped(apiException));
			_kit.TakeRequests();
			AccountChargeRuns.UndoFinance(new object(),AccountChargeRuns.KindBilling,new DateTime(2026,12,1));
			AssertJson("{'Kind':'Billing','ChargeDate':'2026-12-01'}",_kit.GetBody());
			AccountChargeRuns.UndoLate(new object(),new DateTime(2026,12,1));
			_kit.AssertRequests("POST /workflow/billingcharges/FinanceCharges/Undo",
				"POST /workflow/billingcharges/LateCharges/Undo");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"run_stopped","A run of December 1 did not get to its end. Undo it first.");
			Assert.AreEqual("A run of December 1 did not get to its end. Undo it first.",
				LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => AccountChargeRuns.UndoLate(new object(),new DateTime(2026,12,1)))));
		}

		[TestMethod]
		public void TheArea_NeedsTheTwoJobs() {
			CollectionAssert.AreEqual(new[] { ("/workflow/jobs","FinanceCharges"),("/workflow/jobs","LateCharges") },ApiRouting.GetJobFeatures(ApiArea.Ledger).ToArray());
		}
		#endregion Finance, billing and late charges
	}
}
