// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): Charges Not Finished off screen, against the fake API and a scratch database: whom it lists, the way to a save that stopped, Go On, Undo Again, and
// that Billing/Finance Charges opens it instead of starting beside a run that did not get to its end. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private static JsonObject MakeChargeRun(long runNum,string state,bool isUndo=false,bool canContinue=false,params (long patNum,long? ledgerSaveNum)[] arrayFailures) {
			return new JsonObject { ["RunNum"]=runNum,["JobNum"]=7,["JobType"]="FinanceCharges",["Kind"]="Finance",["State"]=state,["Total"]=3,["Done"]=3,["ChargeDate"]="2026-12-01",["IsUndo"]=isUndo,
				["CanContinue"]=canContinue,["AdjustmentsMade"]=1,["AdjustmentsDeleted"]=1,["Failed"]=arrayFailures.Length,
				["Failures"]=new JsonArray(arrayFailures.Select(x => (JsonNode?)new JsonObject { ["PatNum"]=x.patNum,["Code"]="record_busy",["Reason"]="The account was being saved by someone else.",
					["LedgerSaveNum"]=x.ledgerSaveNum }).ToArray()) };
		}

		private static WorkflowBillingChargeRun ToRun(JsonObject jsonObject) {
			return System.Text.Json.JsonSerializer.Deserialize<WorkflowBillingChargeRun>(jsonObject.ToJsonString())!;
		}

		///<summary>The patients by name, with the reason; one whose charge was saved in part opens Card Transactions on that save. Go On makes the rest, says so and closes.</summary>
		[TestMethod]
		public void ChargesNotFinished_ListsWhoIsMissing_AndGoesOn() {
			Patient patient=BPayDb.CreatePatient("Missing");
			Patient patientInPart=BPayDb.CreatePatient("InPart");
			WithApi(kit => {
				ServeList(kit);
				kit.Api.Documents["/cardtransactions"]["UnfinishedSaveCount"]=1;
				kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(MakeSave(33,patientInPart,"createAdjustment")) };
				kit.Api.Serve(ApiOperations.RunFinanceCharges,call => MakeChargeRun(502,"Succeeded"));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormChargeRun formChargeRun=new FormChargeRun(ToRun(MakeChargeRun(501,"PartlySucceeded",canContinue:true,arrayFailures:new[] { (patient.PatNum,(long?)null),(patientInPart.PatNum,(long?)33) })));
					LedgerWindowRig.WithOpen(formChargeRun,() => {
						StringAssert.StartsWith(LedgerWindowRig.Get<Control>(formChargeRun,"labelWhat").Text,"The finance charges of");
						OpenPmsDental.UI.GridOD gridMain=LedgerWindowRig.Get<OpenPmsDental.UI.GridOD>(formChargeRun,"gridMain");
						CollectionAssert.AreEquivalent(new[] { patient.GetNameLF()+"|","" +patientInPart.GetNameLF()+"|X" },gridMain.ListGridRows.Select(x => x.Cells[0].Text+"|"+x.Cells[2].Text).ToArray());
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formChargeRun,"butOpenSave").Enabled,"The first was not saved at all.");
						gridMain.SetSelected(1,true);
						LedgerWindowRig.Call(formChargeRun,"butOpenSave_Click");
						Application.DoEvents();
						using(FormCardTransactions formCardTransactions=Application.OpenForms.OfType<FormCardTransactions>().Single()) {
							StringAssert.StartsWith(GetBox(formCardTransactions),"This adjustment was not saved.");
						}
						LedgerWindowRig.Call(formChargeRun,"butGoOn_Click");
						Assert.IsTrue(formChargeRun.IsDisposed,"It is done.");
					});
				});
				Assert.AreEqual(501,(long)GetBodies(kit,"/FinanceCharges").Single()["ContinueRunNum"]!);
				Assert.IsTrue(listMessages.Single().Contains("were made."),string.Join("\n",listMessages));
			});
		}

		///<summary>An undo that stopped is undone again, asked first; and while it stays unfinished the window says who is left.</summary>
		[TestMethod]
		public void ChargesNotFinished_UndoesAgain() {
			Patient patient=BPayDb.CreatePatient("Undo");
			WithApi(kit => {
				kit.Api.Serve(ApiOperations.UndoFinanceCharges,call => MakeChargeRun(504,"PartlySucceeded",isUndo:true,arrayFailures:new[] { (patient.PatNum,(long?)null) }));
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormChargeRun formChargeRun=new FormChargeRun(ToRun(MakeChargeRun(503,"Failed",isUndo:true)));
					LedgerWindowRig.WithOpen(formChargeRun,() => {
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formChargeRun,"butGoOn").Enabled);
						Assert.AreEqual("Undo Again",LedgerWindowRig.Get<Control>(formChargeRun,"butUndo").Text);
						LedgerWindowRig.Call(formChargeRun,"butUndo_Click");
						Assert.IsFalse(formChargeRun.IsDisposed);
						Assert.AreEqual(504,formChargeRun.RunNum);
						Assert.AreEqual(patient.GetNameLF(),LedgerWindowRig.Get<OpenPmsDental.UI.GridOD>(formChargeRun,"gridMain").ListGridRows.Single().Cells[0].Text);
					});
				},text => text.Contains("Undo all finance charges for") ? DialogResult.OK : (DialogResult?)null);
				Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
				JsonObject body=GetBodies(kit,"/Undo").Single();
				Assert.AreEqual("Finance 2026-12-01",body["Kind"]+" "+body["ChargeDate"]);
			});
		}

		///<summary>A new run, or an undo, of a day whose undo did not get to its end starts nothing: the user is told so, the window closes and Charges Not Finished opens on what is left.</summary>
		[TestMethod]
		public void FinanceCharges_BesideAnUndoThatStopped_StartsNothing() {
			WithApi(kit => {
				kit.Api.Documents["/workflow/billingchargeruns/499"]=MakeChargeRun(499,"Cancelled",isUndo:true);
				kit.Api.Serve(ApiOperations.RunFinanceCharges,call => throw new AssertFailedException("Nothing may start."));
				kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"run_stopped","An undo did not get to its end",
					x => x["references"]=new JsonArray(new JsonObject { ["kind"]="WorkflowRun",["num"]=499,["text"]="Run 499" }));
				List<string> listTexts=new List<string>();
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();
					LedgerWindowRig.Get<RadioButton>(formFinanceCharges,"radioFinanceCharge").Checked=true;
					LedgerWindowRig.Call(formFinanceCharges,"RunRouted",new DateTime(2026,12,1),"Finance",new List<string>());
					Assert.AreEqual(DialogResult.OK,formFinanceCharges.DialogResult,"It closes. "+string.Join(" | ",listTexts.Concat(GetRequests(kit)).Concat(kit.ListLog)));
					DateTime dateTimeMax=DateTime.Now.AddSeconds(10);
					while(!Application.OpenForms.OfType<FormChargeRun>().Any() && DateTime.Now<dateTimeMax) {
						Application.DoEvents();
						System.Threading.Thread.Sleep(10);
					}
					using FormChargeRun formChargeRun=Application.OpenForms.OfType<FormChargeRun>().Single();
					Assert.AreEqual(499,formChargeRun.RunNum);
					Assert.IsTrue(LedgerWindowRig.Get<Control>(formChargeRun,"butUndo").Enabled);
				},text => {
					listTexts.Add(text);
					return null;
				});
				StringAssert.Contains(listMessages.Single(),"Nothing new was started.");
				StringAssert.Contains(listMessages.Single(),"were not all deleted.");
			});
		}
	}
}
