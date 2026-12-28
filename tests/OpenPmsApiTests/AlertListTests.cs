// ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11, "one alert list, in the Alerts menu"): the one alert list as logic with
// no window: Alerts (n) (the program's unread plus the API's open, "99+", "?" when the API's cannot be read, the window's line after the session
// ended), the rows merged and ordered (the program's first, then the workflow alerts open first, Read "Ack" once acknowledged), each button per kind
// and permission, where Open goes for each Resource (the API session's answer A4), the detail, and the read, acknowledge and resolve against the
// fake API (FakeWorkflowApi). Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AlertListTests {
		private static readonly WorkflowTime _workflowTime=WorkflowTime.FromZoneName("America/Los_Angeles");

		private static WorkflowAlertStatus Status(WorkflowAlertMonitorState workflowAlertMonitorState,int count=0,bool isMore=false,string message="") {
			return new WorkflowAlertStatus(workflowAlertMonitorState,count,isMore,message);
		}

		private static WorkflowAccess Access(bool isSetup,bool isServed=true) {
			HashSet<string> hashSetServed=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			if(!isServed) {
				hashSetServed.Remove(ApiOperations.AcknowledgeWorkflowAlert.OperationId);
				hashSetServed.Remove(ApiOperations.ResolveWorkflowAlert.OperationId);
			}
			return new WorkflowAccess(hashSetServed,x => isSetup && x==EnumPermType.WorkflowSetup);
		}

		private static WorkflowAlert Alert(long alertNum,string state,string? resource=null,long? jobNum=null,long? runNum=null,string severity="Warning") {
			return new WorkflowAlert { AlertNum=alertNum,Kind="DeliveryFailed",Severity=severity,State=state,Title="Alert "+alertNum,Resource=resource,
				JobNum=jobNum,RunNum=runNum,Occurrences=1,DateTimeRaised=new DateTimeOffset(2026,12,11,16,0,0,TimeSpan.Zero) };
		}

		private static AlertListRow WorkflowRow(WorkflowAlert workflowAlert) {
			return AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),new[] { workflowAlert },x => x.Description).Single();
		}

		[TestMethod]
		public void MenuText_SumsBoth_99Plus_QuestionMark_AndTheProgramsAlone() {
			AlertMenuText alertMenuText=AlertList.GetMenuText(2,Status(WorkflowAlertMonitorState.Counted,3));
			Assert.AreEqual(" (5)",alertMenuText.Suffix,"the user's unread program alerts plus the API's open ones");
			Assert.IsTrue(alertMenuText.IsRed);
			Assert.AreEqual("",alertMenuText.WindowLine);
			alertMenuText=AlertList.GetMenuText(0,Status(WorkflowAlertMonitorState.Counted,0));
			Assert.AreEqual(" (0)",alertMenuText.Suffix);
			Assert.IsFalse(alertMenuText.IsRed,"red only when n is above 0");
			Assert.AreEqual(" (99+)",AlertList.GetMenuText(1,Status(WorkflowAlertMonitorState.Counted,99)).Suffix);
			Assert.AreEqual(" (99+)",AlertList.GetMenuText(0,Status(WorkflowAlertMonitorState.Counted,100,isMore:true)).Suffix,"a full page of the API's");
			Assert.AreEqual(" (99+)",AlertList.GetMenuText(120,Status(WorkflowAlertMonitorState.Off)).Suffix);
			alertMenuText=AlertList.GetMenuText(2,Status(WorkflowAlertMonitorState.Failed,message:"The OpenPMS API is not answering."));
			Assert.AreEqual(" (2?)",alertMenuText.Suffix,"the program's, then ? when the API's cannot be read");
			Assert.IsTrue(alertMenuText.IsRed);
			Assert.AreEqual(AlertList.LineCouldNotRead+"The OpenPMS API is not answering.",alertMenuText.WindowLine,"the window says why");
			alertMenuText=AlertList.GetMenuText(0,Status(WorkflowAlertMonitorState.Ended,message:ApiSession.MessageEnded));
			Assert.AreEqual(" (0?)",alertMenuText.Suffix);
			Assert.AreEqual(ApiSession.MessageEnded,alertMenuText.WindowLine,"after the session ended: sign in again");
			StringAssert.Contains(alertMenuText.WindowLine,"sign in again");
			Assert.AreEqual(" (1)",AlertList.GetMenuText(1,Status(WorkflowAlertMonitorState.NotServed)).Suffix,"no workflow: the program's alone");
			Assert.AreEqual(" (0)",AlertList.GetMenuText(-3,Status(WorkflowAlertMonitorState.Off)).Suffix,"never below 0");
			Assert.AreEqual(0,AlertList.GetProgramUnread(2,5));
			Assert.AreEqual(3,AlertList.GetProgramUnread(5,2));
		}

		[TestMethod]
		public void Rows_ProgramFirst_ThenWorkflowOpenFirst_ReadAck_NoResolved() {
			List<AlertItem> listAlertItems=new List<AlertItem> {
				new AlertItem { AlertItemNum=41,Description="Maintenance due: sterilizer spore test",Actions=ActionType.MarkAsRead },
				new AlertItem { AlertItemNum=42,Description="Low stock: prophy paste",Actions=ActionType.Delete },
			};
			List<AlertRead> listAlertReads=new List<AlertRead> { new AlertRead(41,7) };
			List<WorkflowAlert> listWorkflowAlerts=new List<WorkflowAlert> {
				Alert(9,"Acknowledged"),
				Alert(7,"Open",severity:"Error"),
				Alert(8,"Resolved"),
				Alert(6,"Open"),
			};
			listWorkflowAlerts[1].Title="Claim delivery failed";
			listWorkflowAlerts[1].Occurrences=3;
			List<AlertListRow> listRows=AlertList.GetRows(listAlertItems,listAlertReads,listWorkflowAlerts,x => "P: "+x.Description);
			CollectionAssert.AreEqual(new[] { "1","2","W7","W6","W9" },listRows.Select(x => x.Number).ToArray(),
				"the program's in their order, then open workflow alerts (the API's order kept), then acknowledged; a resolved one is not listed");
			CollectionAssert.AreEqual(new[] { "X","","","","Ack" },listRows.Select(x => x.Read).ToArray());
			CollectionAssert.AreEqual(new[] { "Program","Program","Workflow","Workflow","Workflow" },listRows.Select(x => x.From).ToArray());
			Assert.AreEqual("P: Maintenance due: sterilizer spore test",listRows[0].Description);
			Assert.AreEqual("Claim delivery failed (Error, 3 times)",listRows[2].Description);
			Assert.AreEqual("Alert 9 (Warning)",listRows[4].Description);
			Assert.IsTrue(listRows[2].IsDanger,"an open error");
			Assert.IsFalse(listRows[3].IsDanger);
			Assert.AreEqual(2,AlertList.GetRows(listAlertItems,listAlertReads,null,x => x.Description).Count,"the API's not read: the program's alone");
		}

		///<summary>Equal alerts are shown as one. When the first was read and an equal one came later, the row still said Read and was not counted.</summary>
		[TestMethod]
		public void EqualAlerts_AreReadWhenAllOfThemAre() {
			AlertItem alertItemEqual=new AlertItem { AlertItemNum=51,TagOD=new List<long> { 51,53 } };
			AlertItem alertItemOther=new AlertItem { AlertItemNum=52,TagOD=new List<long> { 52 } };
			AlertItem alertItemNoTag=new AlertItem { AlertItemNum=54 };
			List<AlertItem> listAlertItems=new List<AlertItem> { alertItemEqual,alertItemOther,alertItemNoTag };
			CollectionAssert.AreEqual(new long[] { 51,53,52,54 },listAlertItems.SelectMany(x => AlertList.GetAlertItemNums(x)).ToList(),"the marks to read");
			long[] GetRead(params long[] arrayAlertItemNumsRead) {
				return AlertList.GetReadsOfShown(listAlertItems,arrayAlertItemNumsRead.Select(x => new AlertRead(x,7)).ToList()).Select(x => x.AlertItemNum).ToArray();
			}
			CollectionAssert.AreEqual(new long[] { 51,52,54 },GetRead(51,52,53,54));
			CollectionAssert.AreEqual(new long[] { 52 },GetRead(51,52),"the equal one that came later is unread");
			CollectionAssert.AreEqual(new long[] { },GetRead(53),"the first of the two is unread");
			CollectionAssert.AreEqual(new long[] { 51 },GetRead(51,51,53),"marked twice, as an old database can have it: one row, one mark");
			AlertList.GetAlertItemNums(alertItemEqual).Clear();
			Assert.AreEqual(2,((List<long>)alertItemEqual.TagOD).Count,"the caller's list is its own");
		}

		[TestMethod]
		public void WorkflowDescription_TextIsCleanedAndBounded() {
			WorkflowAlert workflowAlert=Alert(1,"Open");
			workflowAlert.Title="Line\u0007one"+new string('x',400);
			string description=AlertList.GetWorkflowDescription(workflowAlert);
			Assert.IsFalse(description.Contains('\u0007'),"control characters removed");
			Assert.IsTrue(description.Length<=200+" (Warning)".Length);
		}

		[TestMethod]
		public void Actions_ProgramAlert_AsOpenDental_PlusAcknowledge() {
			AlertListRow alertListRow=AlertList.GetRows(new List<AlertItem> { new AlertItem { AlertItemNum=1,Actions=ActionType.MarkAsRead|ActionType.OpenForm } },
				new List<AlertRead>(),null,x => "").Single();
			Assert.AreEqual(AlertListActions.MarkRead|AlertListActions.Open|AlertListActions.Acknowledge,AlertList.GetActions(alertListRow,Access(true)));
			alertListRow.AlertItem!.Actions=ActionType.Delete|ActionType.ShowItemValue;
			Assert.AreEqual(AlertListActions.Delete|AlertListActions.ViewDetails|AlertListActions.Acknowledge,AlertList.GetActions(alertListRow,null));
		}

		[TestMethod]
		public void Actions_WorkflowAlert_PerStateAndWhatIsServed_NeverDelete() {
			AlertListRow alertListRowOpen=WorkflowRow(Alert(7,"Open","/clearinghouse/deliveries/31"));
			Assert.AreEqual(AlertListActions.Open|AlertListActions.ViewDetails|AlertListActions.MarkRead|AlertListActions.Acknowledge|AlertListActions.Resolve,
				AlertList.GetActions(alertListRowOpen,Access(true)));
			Assert.AreEqual(AlertList.GetActions(alertListRowOpen,Access(true)),AlertList.GetActions(alertListRowOpen,Access(false)),
				"enabled without Workflow Setup too: the click says it is missing");
			Assert.AreEqual(AlertListActions.Open|AlertListActions.ViewDetails,AlertList.GetActions(alertListRowOpen,Access(true,isServed:false)),
				"not served: no acknowledge or resolve");
			Assert.AreEqual(AlertListActions.Open|AlertListActions.ViewDetails,AlertList.GetActions(alertListRowOpen,null),"what the user may do not known yet");
			AlertListRow alertListRowAck=WorkflowRow(Alert(9,"Acknowledged"));
			Assert.AreEqual(AlertListActions.ViewDetails|AlertListActions.Resolve,AlertList.GetActions(alertListRowAck,Access(true)),
				"acknowledged: resolve only; nothing to open");
			Assert.IsFalse(AlertList.GetActions(alertListRowOpen,Access(true)).HasFlag(AlertListActions.Delete),"a workflow alert is resolved, not deleted");
			Assert.AreEqual("",AlertList.GetRefusal(Access(true),false,new[] { Alert(7,"Open") },null));
			Assert.AreEqual(AlertList.RefusalAcknowledge,AlertList.GetRefusal(Access(false),false,new[] { Alert(7,"Open") },null));
			Assert.AreEqual(AlertList.RefusalResolve,AlertList.GetRefusal(Access(false),true,new[] { Alert(7,"Open") },null));
		}

		[TestMethod]
		public void Acknowledge_ActsOnTheOpenWorkflowRows_AndItsNoteFollowsTheSelection() {
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem> { new AlertItem { AlertItemNum=1 } },new List<AlertRead>(),
				new[] { Alert(7,"Open"),Alert(9,"Acknowledged") },x => "");
			CollectionAssert.AreEqual(new long[] { 7 },AlertList.GetToAcknowledge(listRows).Select(x => x.AlertNum).ToArray());
			Assert.AreEqual(AlertList.NoteAcknowledge,AlertList.GetAcknowledgeNote(listRows),"with a program alert: delete or mark read");
			Assert.AreEqual(AlertList.NoteAcknowledgeWorkflow,AlertList.GetAcknowledgeNote(listRows.Skip(1)));
			Assert.AreEqual(AlertList.NoteAcknowledge,AlertList.GetAcknowledgeNote(new List<AlertListRow>()));
		}

		[TestMethod]
		public void OpenTarget_FromEachResource() {
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/clearinghouse/interventions/5"));
			Assert.AreEqual(AlertOpenKind.Intervention,alertOpenTarget.Kind,"CH-INTERVENE's Respond");
			Assert.AreEqual(5,alertOpenTarget.Num);
			Assert.AreEqual("Payer Site Needs a Person",alertOpenTarget.WindowName);
			Assert.AreEqual(AlertOpenKind.Intervention,AlertList.GetOpenTarget(Alert(1,"Acknowledged","/clearinghouse/interventions/5")).Kind,
				"answered until it is resolved");
			Assert.AreEqual(AlertOpenKind.ClaimsToSendFailed,AlertList.GetOpenTarget(Alert(1,"Open","/clearinghouse/deliveries/31")).Kind,"A4: a delivery");
			Assert.AreEqual(AlertOpenKind.ClaimsToSendFailed,AlertList.GetOpenTarget(Alert(1,"Open","/api/v1/clearinghouse/batches/4")).Kind,"A4: a batch");
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/clearinghouse/payers/12"));
			Assert.AreEqual(AlertOpenKind.Payer,alertOpenTarget.Kind);
			Assert.AreEqual(12,alertOpenTarget.Num);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/workflow/runs/40",jobNum:3));
			Assert.AreEqual(AlertOpenKind.WorkflowRuns,alertOpenTarget.Kind,"A4: a run, on Runs");
			Assert.AreEqual(40,alertOpenTarget.Num);
			Assert.AreEqual(3,alertOpenTarget.JobNum);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/workflow/jobs/3"));
			Assert.AreEqual(AlertOpenKind.WorkflowRuns,alertOpenTarget.Kind,"A4: a job, on Runs (its newest run)");
			Assert.AreEqual(0,alertOpenTarget.Num);
			Assert.AreEqual(3,alertOpenTarget.JobNum);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open",null,jobNum:3));
			Assert.AreEqual(AlertOpenKind.WorkflowJob,alertOpenTarget.Kind,"only its job: the job in Workflow Setup (the Alerts tab's Open job)");
			Assert.AreEqual(3,alertOpenTarget.Num);
			Assert.AreEqual(AlertOpenKind.WorkflowRuns,AlertList.GetOpenTarget(Alert(1,"Open",null,jobNum:3,runNum:40)).Kind,"its run first");
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,"Open")).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,"Resolved","/clearinghouse/deliveries/31")).Kind);
			foreach(string resource in new[] { "/clearinghouse/deliveries/0","/clearinghouse/deliveries/031","/clearinghouse/deliveries/x"," /workflow/runs/4",
				"/workflow/runs/4/items","/clearinghouse/claims/4","https://example.com/workflow/runs/4","/workflow/runs/99999999999999999999",
				"/workflow/runs/"+new string('1',90) })
			{
				Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,"Open",resource)).Kind,"refused whole: "+resource);
			}
			Assert.IsTrue(AlertList.GetActions(WorkflowRow(Alert(1,"Open",null,jobNum:3)),Access(true)).HasFlag(AlertListActions.Open));
		}

		[TestMethod]
		public void OpenTarget_ProgramLinkResources() {
			//OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the program links' alerts open CareCredit Transactions, the payment or the setup.
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/carecredit/responses"));
			Assert.AreEqual(AlertOpenKind.CareCreditTransactions,alertOpenTarget.Kind);
			Assert.AreEqual("CareCredit Transactions",alertOpenTarget.WindowName);
			Assert.AreEqual(AlertOpenKind.CareCreditTransactions,AlertList.GetOpenTarget(Alert(1,"Open","/carecredit/responses/77")).Kind,"one row: the list");
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/payments/4401"));
			Assert.AreEqual(AlertOpenKind.Payment,alertOpenTarget.Kind,"a returned ACH payment");
			Assert.AreEqual(4401,alertOpenTarget.Num);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(1,"Open","/api/v1/programlinks/23",jobNum:5));
			Assert.AreEqual(AlertOpenKind.ProgramLink,alertOpenTarget.Kind,"the link before its job");
			Assert.AreEqual(23,alertOpenTarget.Num);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,"Resolved","/payments/4401")).Kind);
			foreach(string resource in new[] { "/payments/0","/payments/x","/programlinks","/programlinks/023","/programlinks/23/Test","/carecredit/pages",
				"/carecredit/responses/0","/carecredit/responsesX","https://example.com/payments/4","/payments/"+new string('1',90) })
			{
				Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,"Open",resource)).Kind,"refused whole: "+resource);
			}
		}

		[TestMethod]
		public void Detail_TheTabsDetailAndColumns() {
			WorkflowAlert workflowAlert=Alert(2,"Acknowledged");
			workflowAlert.Detail="The provider did not answer.";
			workflowAlert.Source="comm.texts";
			workflowAlert.Occurrences=3;
			workflowAlert.DateTimeLastOccurred=workflowAlert.DateTimeRaised.AddHours(1);
			workflowAlert.DateTimeAcknowledged=workflowAlert.DateTimeRaised.AddHours(2);
			workflowAlert.AcknowledgedByUserNum=7;
			workflowAlert.AcknowledgeNote="Called the provider.";
			string detail=AlertList.GetDetail(WorkflowRow(workflowAlert),_workflowTime,x => x==7 ? "Sam Rivera" : "");
			StringAssert.Contains(detail,"The provider did not answer.");
			StringAssert.Contains(detail,"by Sam Rivera: Called the provider.");
			StringAssert.Contains(detail,", 3 times.");
			StringAssert.Contains(detail,"From: comm.texts.");
			StringAssert.Contains(detail,"Raised ");
			StringAssert.Contains(detail,", last ");
			AlertListRow alertListRowProgram=AlertList.GetRows(new List<AlertItem> { new AlertItem { AlertItemNum=1 } },new List<AlertRead>(),null,
				x => "Maintenance due").Single();
			Assert.AreEqual("Maintenance due",AlertList.GetDetail(alertListRowProgram,_workflowTime,x => ""));
		}

		[TestMethod]
		public void Read_AcknowledgeAndResolve_AgainstTheFakeApi() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			AlertWorkflowRead alertWorkflowRead=AlertList.ReadWorkflow(() => workflowHarness.Api);
			Assert.AreEqual("",alertWorkflowRead.Problem);
			CollectionAssert.AreEqual(new long[] { 1,2 },alertWorkflowRead.ListAlerts.Select(x => x.AlertNum).ToArray(),"open and acknowledged");
			Assert.AreEqual("",AlertList.Act(workflowHarness.Api,new long[] { 1 },isResolve:false,"Chose another task list."));
			Assert.AreEqual("Acknowledged",workflowHarness.Server.Workflow.ListAlerts.Single(x => x.AlertNum==1).State);
			StringAssert.Contains(workflowHarness.Server.GetRequests().Last().Body,"Chose another task list.");
			Assert.AreEqual("",AlertList.Act(workflowHarness.Api,new long[] { 1,2 },isResolve:true,""));
			Assert.AreEqual("{}",workflowHarness.Server.GetRequests().Last().Body,"an empty note is not sent");
			Assert.IsTrue(workflowHarness.Server.Workflow.ListAlerts.All(x => x.State=="Resolved"));
			Assert.AreEqual(0,AlertList.ReadWorkflow(() => workflowHarness.Api).ListAlerts.Count);
			string message=AlertList.Act(workflowHarness.Api,new long[] { 1 },isResolve:false,"");
			StringAssert.Contains(message,"The alert is resolved.","the API's refusal, said");
			message=AlertList.Act(workflowHarness.Api,new long[] { 404 },isResolve:true,"");
			Assert.AreNotEqual("",message);
		}

		[TestMethod]
		public void Read_Failures_AreTheReadsProblem() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowAlerts");
			AlertWorkflowRead alertWorkflowRead=AlertList.ReadWorkflow(() => workflowHarness.Api);
			StringAssert.StartsWith(alertWorkflowRead.Problem,AlertList.LineCouldNotRead);
			Assert.AreEqual(0,alertWorkflowRead.ListAlerts.Count);
			Assert.IsFalse(alertWorkflowRead.IsEnded);
			workflowHarness.Server.Workflow.HashSetForbidden.Clear();
			workflowHarness.Server.EndAllSessions();
			workflowHarness.Server.RejectCurrentAccessTokens();
			alertWorkflowRead=AlertList.ReadWorkflow(() => workflowHarness.Api);
			Assert.IsTrue(alertWorkflowRead.IsEnded);
			Assert.AreEqual(ApiSession.MessageEnded,alertWorkflowRead.Problem);
		}

		[TestMethod]
		public void Read_ThroughTheMonitor_CapabilitiesFirst_AccessAndTime() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			List<string> listLog=new List<string>();
			DateTime dateTimeNow=new DateTime(2026,12,11,10,0,0);
			WorkflowAlertMonitor workflowAlertMonitor=new WorkflowAlertMonitor(() => true,() => workflowHarness.Session,workflowHarness.ETags,listLog.Add,
				() => dateTimeNow,() => dateTimeNow,TimeSpan.FromMinutes(15));
			List<WorkflowAlertStatus> listPolled=new List<WorkflowAlertStatus>();
			AlertWorkflowRead alertWorkflowRead=AlertList.ReadWorkflow(workflowAlertMonitor,x => new ApiWorkflow(workflowHarness.Session,workflowHarness.ETags,x),
				x => x==EnumPermType.WorkflowSetup,listPolled.Add);
			Assert.AreEqual(1,listPolled.Count,"the capabilities were not read: polled first, the status handed to the menu");
			Assert.AreEqual(WorkflowAlertMonitorState.Counted,listPolled[0].State);
			Assert.AreEqual(2,alertWorkflowRead.ListAlerts.Count);
			Assert.IsNotNull(alertWorkflowRead.Access);
			Assert.AreEqual("",AlertList.GetRefusal(alertWorkflowRead.Access!,true,alertWorkflowRead.ListAlerts,null));
			Assert.IsNotNull(alertWorkflowRead.Time);
			AlertList.ReadWorkflow(workflowAlertMonitor,x => new ApiWorkflow(workflowHarness.Session,workflowHarness.ETags,x),x => false,listPolled.Add);
			Assert.AreEqual(1,listPolled.Count,"the capabilities known: no poll");
			//Not served: no rows and nothing to say.
			using WorkflowHarness workflowHarnessNoWorkflow=new WorkflowHarness();
			workflowHarnessNoWorkflow.Server.ListPartsExtra.Clear();
			WorkflowAlertMonitor workflowAlertMonitorNoWorkflow=new WorkflowAlertMonitor(() => true,() => workflowHarnessNoWorkflow.Session,
				workflowHarnessNoWorkflow.ETags,listLog.Add,() => dateTimeNow,() => dateTimeNow,TimeSpan.FromMinutes(15));
			alertWorkflowRead=AlertList.ReadWorkflow(workflowAlertMonitorNoWorkflow,x => new ApiWorkflow(workflowHarnessNoWorkflow.Session,
				workflowHarnessNoWorkflow.ETags,x),x => true,x => { });
			Assert.AreEqual("",alertWorkflowRead.Problem);
			Assert.AreEqual(0,alertWorkflowRead.ListAlerts.Count);
			//The session ended: sign in again, no call.
			workflowHarness.Server.EndAllSessions();
			workflowHarness.Server.RejectCurrentAccessTokens();
			workflowAlertMonitor.Poll();
			int countRequests=workflowHarness.Server.GetRequests().Count;
			alertWorkflowRead=AlertList.ReadWorkflow(workflowAlertMonitor,x => new ApiWorkflow(workflowHarness.Session,workflowHarness.ETags,x),x => true,listPolled.Add);
			Assert.IsTrue(alertWorkflowRead.IsEnded);
			Assert.AreEqual(countRequests,workflowHarness.Server.GetRequests().Count);
		}

		[TestMethod]
		public void Note_AndItsTitle() {
			Assert.AreEqual("Called.",AlertList.GetNote(new System.Text.Json.Nodes.JsonObject { ["Note"]="Called." }));
			Assert.AreEqual("",AlertList.GetNote(new System.Text.Json.Nodes.JsonObject()));
			Assert.AreEqual("Resolve: Alert 7",AlertList.GetNoteTitle(new List<WorkflowAlert> { Alert(7,"Open") },isResolve:true));
			Assert.AreEqual("Acknowledge: 2 workflow alerts",AlertList.GetNoteTitle(new List<WorkflowAlert> { Alert(7,"Open"),Alert(8,"Open") },isResolve:false));
		}
	}
}
