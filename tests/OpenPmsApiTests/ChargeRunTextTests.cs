// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): a run of finance, billing or late charges that did not get to its end, in words; whom it lists; what can be done; and where its alert opens.
// Without a window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ChargeRunTextTests {
		private static readonly string _date=new DateTime(2026,12,1).ToShortDateString();

		private static WorkflowBillingChargeRun MakeRun(string state="PartlySucceeded",string? kind="Finance",bool isUndo=false,bool canContinue=true) {
			return new WorkflowBillingChargeRun { RunNum=501,JobNum=7,JobType=kind==null ? "LateCharges" : "FinanceCharges",Kind=kind,State=state,Total=120,Done=120,ChargeDate=new DateOnly(2026,12,1),IsUndo=isUndo,
				CanContinue=canContinue,AdjustmentsMade=118,AdjustmentsDeleted=40 };
		}

		[TestMethod]
		[DataRow("PartlySucceeded","Finance",false,true,"The finance charges of {0} are not finished.",true,true)]
		[DataRow("Cancelled","Billing",false,true,"The billing charges of {0} are not finished.",true,true)]
		[DataRow("Failed",null,false,true,"The late charges of {0} are not finished.",true,true)]
		[DataRow("Failed","Finance",true,false,"The finance charges of {0} were not all deleted.",false,true)]
		[DataRow("Cancelled",null,true,false,"The late charges of {0} were not all deleted.",false,true)]
		[DataRow("Failed","Finance",false,false,"The finance charges of {0} are not finished.",false,false)]
		[DataRow("Succeeded","Finance",false,false,"The finance charges of {0} were made.",false,false)]
		[DataRow("Succeeded",null,true,false,"The late charges of {0} were deleted.",false,false)]
		[DataRow("Running","Billing",false,false,"The billing charges of {0} are being made at the moment.",false,false)]
		public void EveryRun_InWords(string state,string? kind,bool isUndo,bool canContinue,string first,bool canGoOn,bool canUndo) {
			WorkflowBillingChargeRun workflowBillingChargeRun=MakeRun(state,kind,isUndo,canContinue);
			Assert.AreEqual(string.Format(first,_date),ChargeRunText.GetFirst(workflowBillingChargeRun));
			Assert.AreEqual(canGoOn,ChargeRunText.CanGoOn(workflowBillingChargeRun));
			Assert.AreEqual(canUndo,ChargeRunText.CanUndo(workflowBillingChargeRun));
			Assert.IsTrue(ChargeRunText.GetLines(workflowBillingChargeRun).All(x => x!=""));
		}

		///<summary>How far it came, and what can be done; the undo of finance charges also takes those that were entered by hand.</summary>
		[TestMethod]
		public void TheLines_SayWhatCanBeDone() {
			WorkflowBillingChargeRun workflowBillingChargeRun=MakeRun();
			workflowBillingChargeRun.Failed=2;
			CollectionAssert.AreEqual(new[] { "Charges made: 118. Could not be made: 2.","Go On makes those that are missing, with the settings that the run was started with. No family is charged twice.",
				"Undo deletes all finance charges of this date, also those that were entered by hand." },ChargeRunText.GetLines(workflowBillingChargeRun));
			StringAssert.EndsWith(ChargeRunText.GetLines(MakeRun(kind:null)).Last(),"late charges of this date.");
			CollectionAssert.AreEqual(new[] { "Charges deleted: 40. It was stopped before its end.",
				"Undo Again deletes the rest. Until then no new ones can be made with this date, and the run that made them can't go on." },ChargeRunText.GetLines(MakeRun("Cancelled",isUndo:true,canContinue:false)));
			workflowBillingChargeRun=MakeRun("Failed",canContinue:false);
			workflowBillingChargeRun.Message="The database was not there.";
			CollectionAssert.Contains(ChargeRunText.GetLines(workflowBillingChargeRun),"The database was not there.");
			StringAssert.StartsWith(ChargeRunText.GetLines(workflowBillingChargeRun).Last(),"This run can't go on any more");
			Assert.AreEqual("Undo all finance charges for "+_date+"?",ChargeRunText.GetUndoQuestion(MakeRun()));
		}

		///<summary>The API's list is untrusted: no patient, no row; a reason of one line and bounded. After an undo, those whose charge stays are listed too.</summary>
		[TestMethod]
		public void TheRows_AreThePatientsWhoAreMissing() {
			WorkflowBillingChargeRun workflowBillingChargeRun=MakeRun();
			workflowBillingChargeRun.Failures=new List<WorkflowBillingChargeRunFailuresItem> { new WorkflowBillingChargeRunFailuresItem { PatNum=5,Code="save_unfinished",Reason="It was saved in part.",LedgerSaveNum=33 },
				new WorkflowBillingChargeRunFailuresItem { PatNum=0,Code="x",Reason="x" },new WorkflowBillingChargeRunFailuresItem { PatNum=6,Code="record_busy",Reason=new string('a',900)+"\n",LedgerSaveNum=null } };
			workflowBillingChargeRun.SkippedPatNums=new List<long> { 7 };
			List<ChargeRunRow> listRows=ChargeRunText.GetRows(workflowBillingChargeRun);
			CollectionAssert.AreEqual(new[] { (5L,33L),(6L,0L) },listRows.Select(x => (x.PatNum,x.LedgerSaveNum)).ToArray());
			Assert.AreEqual(500,listRows[1].Reason.Length);
			Assert.IsTrue(ChargeRunText.IsUnfinished(workflowBillingChargeRun));
			workflowBillingChargeRun=MakeRun("Succeeded",isUndo:true,canContinue:false);
			workflowBillingChargeRun.SkippedPatNums=new List<long> { 7 };
			Assert.AreEqual(7,ChargeRunText.GetRows(workflowBillingChargeRun).Single().PatNum);
			Assert.IsFalse(ChargeRunText.IsUnfinished(workflowBillingChargeRun),"Everything that could be deleted was.");
		}

		///<summary>The alert has no action and its resource is the run, as of any job: its code says that it is of charges. With the area off it opens the run.</summary>
		[TestMethod]
		public void AnAlert_OpensChargesNotFinished() {
			WorkflowAlert make(string code) => new WorkflowAlert { AlertNum=1,State="Open",Resource="/workflow/runs/501",Code=code,RunNum=501 };
			using(LedgerApiKit ledgerApiKit=new LedgerApiKit()) {
				AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(make("charges_stopped.501"));
				Assert.AreEqual(AlertOpenKind.ChargeRun,alertOpenTarget.Kind);
				Assert.AreEqual(501,alertOpenTarget.Num);
				Assert.AreEqual("Charges Not Finished",alertOpenTarget.WindowName);
				foreach(string code in new[] { "charges_stopped","charges_stopped.","charges_stopped.0","charges_stopped.501x","charges_stopped.501\n","x.charges_stopped.501" }) {
					Assert.AreEqual(AlertOpenKind.WorkflowRuns,AlertList.GetOpenTarget(make(code)).Kind,code);
				}
				ApiRouting.FuncIsRoutedOverride=x => false;
				Assert.AreEqual(AlertOpenKind.WorkflowRuns,AlertList.GetOpenTarget(make("charges_stopped.501")).Kind);
			}
		}
	}
}
