// CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C; owner, 2026-12-16, "Grow Alerts (Recommended)"): the Alerts window as the one
// work list, as logic with no window: where Open goes for each Action (with the number its ActionKeys give; the alert's own TaskNum is not the
// action's), today's Open for the rest; the For column; Mine (the user's provider or the user, the provider's read through listWorkflowAlerts'
// ProvNum against the fake API, a server that ignores ProvNum); Claims to Send's search for the delivery or the mailing the entry names.
// Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WorkListTests {
		private static WorkflowAlert Alert(long alertNum,string? action,WorkflowAlertActionKeys? workflowAlertActionKeys,string? resource=null,
			long? provNum=null,long? userNum=null,string state="Open")
		{
			return new WorkflowAlert { AlertNum=alertNum,Kind="NeedsPerson",Severity="Warning",State=state,Title="Entry "+alertNum,Action=action,
				ActionKeys=workflowAlertActionKeys,Resource=resource,Occurrences=1,DateTimeRaised=new DateTimeOffset(2026,12,16,16,0,0,TimeSpan.Zero),
				For=provNum==null && userNum==null ? null : new WorkflowAlertFor { ProvNum=provNum,UserNum=userNum } };
		}

		private static AlertRecipientCaller Caller(long userNum,long provNum) {
			return new AlertRecipientCaller(userNum,new long[0],x => false) {
				ProvNum=provNum,
				FuncProviderAbbr=x => x==3 ? "DrA" : x==4 ? "DrB" : "",
				FuncUserName=x => x==7 ? "Sam Rivera" : x==8 ? "Jordan Lee" : "",
			};
		}

		[TestMethod]
		public void OpenTarget_EachAction_WithItsNumber() {
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(Alert(1,AlertList.ActionOpenDelivery,new WorkflowAlertActionKeys { DeliveryNum=31,ClaimNum=12,PatNum=5 }));
			Assert.AreEqual(AlertOpenKind.Delivery,alertOpenTarget.Kind);
			Assert.AreEqual(31,alertOpenTarget.Num,"the delivery, not the claim");
			Assert.AreEqual(5,alertOpenTarget.PatNum);
			Assert.AreEqual("Claims to Send, the claim",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(2,AlertList.ActionOpenMailing,new WorkflowAlertActionKeys { MailingNum=9 }));
			Assert.AreEqual(AlertOpenKind.Mailing,alertOpenTarget.Kind);
			Assert.AreEqual(9,alertOpenTarget.Num);
			Assert.AreEqual("Claims to Send, To mail",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(3,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=12 }));
			Assert.AreEqual(AlertOpenKind.Claim,alertOpenTarget.Kind);
			Assert.AreEqual(12,alertOpenTarget.Num);
			Assert.AreEqual("Edit Claim",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(4,AlertList.ActionOpenEra,new WorkflowAlertActionKeys { EtransNum=44 }));
			Assert.AreEqual(AlertOpenKind.Era,alertOpenTarget.Kind);
			Assert.AreEqual(44,alertOpenTarget.Num);
			WorkflowAlert workflowAlertTask=Alert(5,AlertList.ActionOpenTask,new WorkflowAlertActionKeys { TaskNum=70,ClaimNum=12 });
			workflowAlertTask.TaskNum=99;//the task filed for an alert left unacknowledged: not the action's
			alertOpenTarget=AlertList.GetOpenTarget(workflowAlertTask);
			Assert.AreEqual(AlertOpenKind.Task,alertOpenTarget.Kind);
			Assert.AreEqual(70,alertOpenTarget.Num,"ActionKeys.TaskNum, not the alert's own TaskNum");
			Assert.AreEqual("the task",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(6,AlertList.ActionCompleteAttachments,new WorkflowAlertActionKeys { ProcNum=88,PatNum=6 },provNum:3));
			Assert.AreEqual(AlertOpenKind.Attachments,alertOpenTarget.Kind);
			Assert.AreEqual(88,alertOpenTarget.Num,"the procedure");
			Assert.AreEqual(6,alertOpenTarget.PatNum,"its patient");
			Assert.AreEqual("Attachments for the Claim",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(7,AlertList.ActionCompleteAttachments,new WorkflowAlertActionKeys { ProcNum=89 }));
			Assert.AreEqual(AlertOpenKind.Attachments,alertOpenTarget.Kind);
			Assert.AreEqual(0,alertOpenTarget.PatNum,"no PatNum: the main window takes the procedure's");
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(8,AlertList.ActionCompleteAttachments,new WorkflowAlertActionKeys { PatNum=6 })).Kind,
				"no procedure, no Open");
		}

		[TestMethod]
		public void OpenTarget_OtherwiseAsToday() {
			//OpenIntervention and OpenPayer go by Resource, as before.
			Assert.AreEqual(AlertOpenKind.Intervention,AlertList.GetOpenTarget(Alert(1,"OpenIntervention",new WorkflowAlertActionKeys(),
				"/clearinghouse/interventions/5")).Kind);
			Assert.AreEqual(AlertOpenKind.Payer,AlertList.GetOpenTarget(Alert(2,"OpenPayer",new WorkflowAlertActionKeys(),"/clearinghouse/payers/7")).Kind);
			//An action without its number, no action, an action this build does not know: today's Open (by Resource, else none).
			Assert.AreEqual(AlertOpenKind.ClaimsToSendFailed,AlertList.GetOpenTarget(Alert(3,AlertList.ActionOpenDelivery,new WorkflowAlertActionKeys { ClaimNum=12 },
				"/clearinghouse/deliveries/31")).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(4,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=0 })).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(5,AlertList.ActionOpenEra,null)).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(6,"OpenSomethingNew",new WorkflowAlertActionKeys { ClaimNum=12 })).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(7,"None",new WorkflowAlertActionKeys { ClaimNum=12 })).Kind);
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(8,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=-3 })).Kind);
			//A resolved entry opens nothing.
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(9,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=12 },
				state:"Resolved")).Kind);
			//Open is offered when the action has its number.
			AlertListRow alertListRow=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),
				new[] { Alert(10,AlertList.ActionOpenEra,new WorkflowAlertActionKeys { EtransNum=44 }) },x => x.Description).Single();
			Assert.IsTrue(AlertList.GetActions(alertListRow,null).HasFlag(AlertListActions.Open));
		}

		[TestMethod]
		public void For_TheProviderTheUserBothOrBlank() {
			AlertRecipientCaller alertRecipientCaller=Caller(7,3);
			Assert.AreEqual("DrA",AlertList.GetForText(Alert(1,null,null,provNum:3),alertRecipientCaller));
			Assert.AreEqual("Jordan Lee",AlertList.GetForText(Alert(2,null,null,userNum:8),alertRecipientCaller));
			Assert.AreEqual("DrB, Sam Rivera",AlertList.GetForText(Alert(3,null,null,provNum:4,userNum:7),alertRecipientCaller));
			Assert.AreEqual("",AlertList.GetForText(Alert(4,null,null),alertRecipientCaller),"anyone may act");
			Assert.AreEqual("",AlertList.GetForText(Alert(5,null,null,provNum:0,userNum:0),alertRecipientCaller));
			Assert.AreEqual("#3",AlertList.GetForText(Alert(6,null,null,provNum:3),null),"without the program's names, the number");
			alertRecipientCaller.FuncProviderAbbr=x => "Dr\r\nA"+new string('x',80);
			string text=AlertList.GetForText(Alert(7,null,null,provNum:3),alertRecipientCaller);
			Assert.IsFalse(text.Contains("\n"),"cleaned");
			Assert.IsTrue(text.Length<=30,"bounded");
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem> { new AlertItem { AlertItemNum=1,Description="Program alert" } },new List<AlertRead>(),
				new[] { Alert(8,null,null,provNum:3) },x => x.Description,Caller(7,3));
			Assert.AreEqual("",listRows[0].For,"a program alert names nobody");
			Assert.AreEqual("DrA",listRows[1].For);
		}

		[TestMethod]
		public void Mine_TheUsersProviderOrTheUser_FromBothReads() {
			AlertRecipientCaller alertRecipientCaller=Caller(7,3);
			Assert.IsTrue(AlertList.IsMine(Alert(1,null,null,provNum:3),alertRecipientCaller));
			Assert.IsTrue(AlertList.IsMine(Alert(2,null,null,userNum:7),alertRecipientCaller));
			Assert.IsTrue(AlertList.IsMine(Alert(3,null,null,provNum:4,userNum:7),alertRecipientCaller));
			Assert.IsFalse(AlertList.IsMine(Alert(4,null,null,provNum:4),alertRecipientCaller));
			Assert.IsFalse(AlertList.IsMine(Alert(5,null,null),alertRecipientCaller),"an entry for anyone is not Mine");
			Assert.IsFalse(AlertList.IsMine(Alert(6,null,null,provNum:0),Caller(7,0)),"a user with no provider has no provider's entries");
			Assert.IsFalse(AlertList.IsMine(Alert(7,null,null,provNum:3),null));
			List<WorkflowAlert> listAll=new List<WorkflowAlert> { Alert(1,null,null,provNum:3),Alert(2,null,null),Alert(3,null,null,userNum:7) };
			//The provider's read has one the list for everyone did not (beyond its pages), one it did, and one of another provider (a server that
			//ignored ProvNum): the first is added, the second once, the third left out.
			List<WorkflowAlert> listProvider=new List<WorkflowAlert> { Alert(1,null,null,provNum:3),Alert(11,null,null,provNum:3),Alert(12,null,null,provNum:4) };
			CollectionAssert.AreEqual(new long[] { 1,3,11 },AlertList.GetMineAlerts(listAll,listProvider,alertRecipientCaller).Select(x => x.AlertNum).ToArray());
			CollectionAssert.AreEqual(new long[] { 1,3 },AlertList.GetMineAlerts(listAll,null,alertRecipientCaller).Select(x => x.AlertNum).ToArray(),
				"without the provider's read, the list read for everyone");
			Assert.AreEqual(0,AlertList.GetMineAlerts(null,null,alertRecipientCaller).Count);
		}

		[TestMethod]
		public void Mine_ProvidersRead_SendsProvNum_AgainstTheFakeApi() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.ListAlerts.Add(Alert(21,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=12 },provNum:3));
			workflowHarness.Server.Workflow.ListAlerts.Add(Alert(22,AlertList.ActionOpenClaim,new WorkflowAlertActionKeys { ClaimNum=13 },provNum:4));
			AlertWorkflowRead alertWorkflowRead=AlertList.ReadWorkflowForProvider(() => workflowHarness.Api,3);
			Assert.AreEqual("",alertWorkflowRead.Problem);
			CollectionAssert.AreEqual(new long[] { 21 },alertWorkflowRead.ListAlerts.Select(x => x.AlertNum).ToArray());
			StringAssert.Contains(workflowHarness.Server.GetRequests().Last().PathAndQuery,"ProvNum=3");
			AlertWorkflowRead alertWorkflowReadAll=AlertList.ReadWorkflow(() => workflowHarness.Api);
			Assert.IsTrue(alertWorkflowReadAll.ListAlerts.Select(x => x.AlertNum).Contains(22),"the list for everyone is not filtered");
			Assert.IsFalse(workflowHarness.Server.GetRequests().Last().PathAndQuery.Contains("ProvNum"));
			workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowAlerts");
			alertWorkflowRead=AlertList.ReadWorkflowForProvider(() => workflowHarness.Api,3);
			StringAssert.StartsWith(alertWorkflowRead.Problem,AlertList.LineCouldNotRead,"a failure is the read's problem; Mine falls back");
		}

		[TestMethod]
		public void ClaimsToSend_TheDeliveryInHeldThenFailed_TheMailingInToMail() {
			Assert.AreEqual(ClaimsToSendView.Failed,OpenPmsApiClaimsToSend.GetNextDeliveryView(ClaimsToSendView.Held,false,false));
			Assert.IsNull(OpenPmsApiClaimsToSend.GetNextDeliveryView(ClaimsToSendView.Failed,true,false),"both looked in");
			Assert.AreEqual(ClaimsToSendView.Held,OpenPmsApiClaimsToSend.GetNextDeliveryView(ClaimsToSendView.Failed,false,false));
			Assert.AreEqual(ClaimsToSendView.Held,OpenPmsApiClaimsToSend.GetNextDeliveryView(ClaimsToSendView.ToMail,false,false),
				"To mail holds mailings: Held first");
			List<HeldClaimRow> listRows=new List<HeldClaimRow> { new HeldClaimRow { DeliveryNum=30 },new HeldClaimRow { DeliveryNum=31 } };
			Assert.AreEqual(1,OpenPmsApiClaimsToSend.FindRow(listRows,31,x => x.DeliveryNum));
			Assert.AreEqual(-1,OpenPmsApiClaimsToSend.FindRow(listRows,32,x => x.DeliveryNum));
			Assert.AreEqual(-1,OpenPmsApiClaimsToSend.FindRow(listRows,0,x => x.DeliveryNum),"no number, no row");
			List<MailingRow> listMailingRows=new List<MailingRow> { new MailingRow { MailingNum=9 } };
			Assert.AreEqual(0,OpenPmsApiClaimsToSend.FindRow(listMailingRows,9,x => x.MailingNum));
		}
	}
}
