// OS-ALERTS (docs/specs/od-service-jobs-api.md, section 3): the workflow alerts with a recipient in the one alert list, as logic with no window:
// who sees them (no recipient: everyone; else the user it names, the members of its user group, the holders of its permission by the program's own
// check), who may acknowledge them without Workflow Setup, the shared note, no Resolve on Reminder and Stock alerts (the API's 409
// resolves_itself), the new Open targets, and ForCaller sent only when the API lists AlertRecipients, against the fake API (FakeWorkflowApi).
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AlertRecipientTests {
		private const long USER_NUM=5;
		private const long GROUP_NUM=10;

		private static WorkflowAccess Access(bool isSetup) {
			HashSet<string> hashSetServed=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			return new WorkflowAccess(hashSetServed,x => isSetup && x==EnumPermType.WorkflowSetup);
		}

		///<summary>User 5, in user group 10, holding Inventory Adjust only.</summary>
		private static AlertRecipientCaller Caller() {
			return new AlertRecipientCaller(USER_NUM,new[] { GROUP_NUM },x => x==EnumPermType.InventoryAdjust) {
				FuncUserGroupName=x => x==GROUP_NUM ? "Assistants" : "",
				FuncPermissionName=x => x==EnumPermType.InventoryAdjust ? "Inventory Adjust" : x.ToString(),
			};
		}

		private static WorkflowAlert Alert(long alertNum,string kind="JobFailed",long? userNum=null,long? groupNum=null,string? permission=null,
			string state="Open",string? resource=null)
		{
			return new WorkflowAlert { AlertNum=alertNum,Kind=kind,Severity="Warning",State=state,Title="Alert "+alertNum,Resource=resource,Occurrences=1,
				RecipientUserNum=userNum,RecipientUserGroupNum=groupNum,RecipientPermission=permission,
				DateTimeRaised=new DateTimeOffset(2026,12,12,16,0,0,TimeSpan.Zero) };
		}

		private static List<WorkflowAlert> AllKinds() {
			return new List<WorkflowAlert> {
				Alert(1),
				Alert(2,"Reminder",userNum:USER_NUM),
				Alert(3,"Reminder",userNum:6),
				Alert(4,"Reminder",groupNum:GROUP_NUM),
				Alert(5,"Reminder",groupNum:11),
				Alert(6,"Stock",permission:"InventoryAdjust"),
				Alert(7,"Stock",permission:"Setup"),
				Alert(8,"Stock",permission:"NoSuchPermission"),
			};
		}

		private static AlertListRow Row(WorkflowAlert workflowAlert,AlertRecipientCaller? alertRecipientCaller) {
			return AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),new[] { workflowAlert },x => x.Description,alertRecipientCaller).Single();
		}

		[TestMethod]
		public void Rows_ShowTheAlertsForEveryone_AndThoseForTheUserTheirGroupsOrTheirPermissions() {
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),AllKinds(),x => x.Description,Caller());
			CollectionAssert.AreEqual(new long[] { 1,2,4,6 },listRows.Select(x => x.WorkflowAlert!.AlertNum).ToList(),
				"no recipient; the user; the user's group; a permission the user holds. Not: another user, another group, a permission not held, an unknown "
				+"permission");
			listRows=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),AllKinds(),x => x.Description);
			CollectionAssert.AreEqual(new long[] { 1 },listRows.Select(x => x.WorkflowAlert!.AlertNum).ToList(),"no caller: only the alerts for everyone");
		}

		[TestMethod]
		public void IsFor_TheRecipientsRules() {
			AlertRecipientCaller alertRecipientCaller=Caller();
			Assert.IsTrue(AlertList.IsForCaller(Alert(1),alertRecipientCaller));
			Assert.IsFalse(AlertList.IsRecipient(Alert(1),alertRecipientCaller),"an alert for everyone has no recipient");
			Assert.IsTrue(AlertList.IsRecipient(Alert(2,userNum:USER_NUM),alertRecipientCaller));
			Assert.IsTrue(AlertList.IsRecipient(Alert(2,groupNum:GROUP_NUM),alertRecipientCaller));
			Assert.IsTrue(AlertList.IsRecipient(Alert(2,permission:" InventoryAdjust "),alertRecipientCaller),"the name trimmed");
			Assert.IsFalse(AlertList.IsRecipient(Alert(2,permission:"inventoryadjust"),alertRecipientCaller),"names are exact");
			Assert.IsFalse(AlertList.IsRecipient(Alert(2,permission:"NoSuchPermission"),alertRecipientCaller),"a name this build lacks: held by nobody");
			Assert.IsFalse(AlertList.IsRecipient(Alert(2,userNum:6,groupNum:GROUP_NUM),alertRecipientCaller),"a user recipient is that user alone");
			Assert.IsFalse(AlertList.IsForCaller(Alert(2,userNum:USER_NUM),null));
			Assert.IsTrue(AlertList.IsShared(Alert(2,groupNum:GROUP_NUM)));
			Assert.IsTrue(AlertList.IsShared(Alert(2,permission:"InventoryAdjust")));
			Assert.IsFalse(AlertList.IsShared(Alert(2,userNum:USER_NUM)));
			Assert.IsFalse(AlertList.IsShared(Alert(2)));
		}

		[TestMethod]
		public void Acknowledge_ByTheRecipientWithoutWorkflowSetup_ElseWorkflowSetup() {
			AlertRecipientCaller alertRecipientCaller=Caller();
			Assert.AreEqual("",AlertList.GetRefusal(Access(false),false,new[] { Alert(2,userNum:USER_NUM) },alertRecipientCaller));
			Assert.AreEqual("",AlertList.GetRefusal(Access(false),false,new[] { Alert(4,groupNum:GROUP_NUM),Alert(6,permission:"InventoryAdjust") },
				alertRecipientCaller));
			Assert.AreEqual(AlertList.RefusalAcknowledge,AlertList.GetRefusal(Access(false),false,new[] { Alert(2,userNum:USER_NUM),Alert(1) },
				alertRecipientCaller),"one of them is not the user's: Workflow Setup");
			Assert.AreEqual(AlertList.RefusalAcknowledge,AlertList.GetRefusal(Access(false),false,new[] { Alert(2,userNum:USER_NUM) },null));
			Assert.AreEqual("",AlertList.GetRefusal(Access(true),false,new[] { Alert(3,userNum:6) },alertRecipientCaller),"Workflow Setup: any alert");
		}

		[TestMethod]
		public void Resolve_NeverOnAReminderOrStockAlert() {
			AlertRecipientCaller alertRecipientCaller=Caller();
			AlertListActions alertListActions=AlertList.GetActions(Row(Alert(2,"Reminder",userNum:USER_NUM),alertRecipientCaller),Access(true));
			Assert.IsTrue(alertListActions.HasFlag(AlertListActions.Acknowledge));
			Assert.IsTrue(alertListActions.HasFlag(AlertListActions.MarkRead));
			Assert.IsFalse(alertListActions.HasFlag(AlertListActions.Resolve),"a reminder resolves itself");
			Assert.IsFalse(AlertList.GetActions(Row(Alert(6,"Stock",permission:"InventoryAdjust"),alertRecipientCaller),Access(true))
				.HasFlag(AlertListActions.Resolve),"a stock alert resolves itself");
			Assert.IsTrue(AlertList.GetActions(Row(Alert(1,"ClockOff"),alertRecipientCaller),Access(true)).HasFlag(AlertListActions.Resolve));
			Assert.AreEqual(AlertList.RefusalResolvesItself,AlertList.GetRefusal(Access(true),true,new[] { Alert(1),Alert(2,"Reminder",userNum:USER_NUM) },
				alertRecipientCaller));
			Assert.AreEqual("",AlertList.GetRefusal(Access(true),true,new[] { Alert(1) },alertRecipientCaller));
		}

		[TestMethod]
		public void AcknowledgeNote_SharedAlerts_ForAllTheyAreFor() {
			AlertRecipientCaller alertRecipientCaller=Caller();
			Assert.AreEqual(AlertList.NoteAcknowledgeShared,AlertList.GetAcknowledgeNote(new[] { Row(Alert(4,groupNum:GROUP_NUM),alertRecipientCaller) }));
			Assert.AreEqual(AlertList.NoteAcknowledgeShared,AlertList.GetAcknowledgeNote(new[] { Row(Alert(6,permission:"InventoryAdjust"),alertRecipientCaller) }));
			Assert.AreEqual(AlertList.NoteAcknowledgeWorkflow,AlertList.GetAcknowledgeNote(new[] { Row(Alert(2,userNum:USER_NUM),alertRecipientCaller) }));
			Assert.AreEqual(AlertList.NoteAcknowledgeWorkflow,AlertList.GetAcknowledgeNote(new[] { Row(Alert(1),alertRecipientCaller) }));
		}

		[TestMethod]
		public void Detail_SaysWhoTheAlertIsFor() {
			AlertRecipientCaller alertRecipientCaller=Caller();
			WorkflowTime workflowTime=WorkflowTime.FromZoneName("America/Los_Angeles");
			Func<long?,string> funcUserName=x => x==6 ? "Sam Rivera" : "";
			StringAssert.Contains(AlertList.GetDetail(Row(Alert(2,userNum:USER_NUM),alertRecipientCaller),workflowTime,funcUserName,alertRecipientCaller),
				"For you.");
			StringAssert.Contains(AlertList.GetRecipientText(Alert(3,userNum:6),alertRecipientCaller,funcUserName),"For Sam Rivera.");
			StringAssert.Contains(AlertList.GetDetail(Row(Alert(4,groupNum:GROUP_NUM),alertRecipientCaller),workflowTime,funcUserName,alertRecipientCaller),
				"For the user group Assistants: acknowledging it acknowledges it for all its members.");
			StringAssert.Contains(AlertList.GetRecipientText(Alert(6,permission:"InventoryAdjust"),alertRecipientCaller,funcUserName),
				"For the users with Inventory Adjust: acknowledging it acknowledges it for all of them.");
			Assert.AreEqual("",AlertList.GetRecipientText(Alert(1),alertRecipientCaller,funcUserName));
			Assert.IsFalse(AlertList.GetDetail(Row(Alert(1),alertRecipientCaller),workflowTime,funcUserName,alertRecipientCaller).Contains("For "));
		}

		[TestMethod]
		public void Open_TheMaintenanceBoard_SupplyInventory_AndTheRadiologyOrderList() {
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(Alert(2,"Reminder",resource:"/maintitems/4"));
			Assert.AreEqual(AlertOpenKind.MaintItem,alertOpenTarget.Kind);
			Assert.AreEqual(4,alertOpenTarget.Num);
			Assert.AreEqual("Maintenance",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(6,"Stock",resource:"/api/v1/supplies/9"));
			Assert.AreEqual(AlertOpenKind.Supply,alertOpenTarget.Kind);
			Assert.AreEqual(9,alertOpenTarget.Num);
			Assert.AreEqual("Supply Inventory, Supplies",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(Alert(9,"RadiologyOrders",resource:"/providers/2"));
			Assert.AreEqual(AlertOpenKind.Provider,alertOpenTarget.Kind);
			Assert.AreEqual(2,alertOpenTarget.Num);
			Assert.AreEqual("Radiology Order List",alertOpenTarget.WindowName);
			foreach(string resource in new[] { "/maintitems/0","/supplies/x","/providers/2/orders","/supplylots/3","/maintitems/04" }) {
				Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(1,resource:resource)).Kind,"refused whole: "+resource);
			}
			Assert.AreEqual(AlertOpenKind.None,AlertList.GetOpenTarget(Alert(2,"Reminder",state:"Resolved",resource:"/maintitems/4")).Kind);
		}

		[TestMethod]
		public void ForCaller_SentOnlyWhenTheApiListsAlertRecipients() {
			using(WorkflowHarness workflowHarness=WorkflowHarness.WithAlertFeatures(ApiWorkflow.FeatureAlertRecipients,ApiWorkflow.FeaturePermissionRecipients)) {
				Assert.IsTrue(workflowHarness.Api.IsForCaller);
				workflowHarness.Server.Workflow.ListAlerts.Add(Alert(31,"Reminder",userNum:7,resource:"/maintitems/4"));
				workflowHarness.Server.Workflow.ListAlerts.Add(Alert(32,"Reminder",userNum:8,resource:"/maintitems/5"));
				workflowHarness.Server.Workflow.FuncForCaller=x => x.RecipientUserNum==7;
				workflowHarness.Server.ClearRequests();
				List<long> listAlertNums=workflowHarness.Api.ListAlerts().Items.Select(x => x.AlertNum).ToList();
				CollectionAssert.Contains(listAlertNums,31L);
				CollectionAssert.DoesNotContain(listAlertNums,32L,"another user's reminder is not listed");
				workflowHarness.Api.CountOpenAlerts(out bool _);
				List<RecordedRequest> listRequests=workflowHarness.Server.GetRequests().Where(x => x.PathAndQuery.Contains("/workflow/alerts")).ToList();
				Assert.AreEqual(2,listRequests.Count);
				Assert.IsTrue(listRequests.All(x => x.PathAndQuery.Contains("ForCaller=true")),string.Join(" ",listRequests.Select(x => x.PathAndQuery)));
			}
			using(WorkflowHarness workflowHarness=new WorkflowHarness()) {
				Assert.IsFalse(workflowHarness.Api.IsForCaller,"an API without the feature is asked as before");
				workflowHarness.Server.ClearRequests();
				workflowHarness.Api.ListAlerts();
				workflowHarness.Api.CountOpenAlerts(out bool _);
				Assert.IsFalse(workflowHarness.Server.GetRequests().Any(x => x.PathAndQuery.Contains("ForCaller")));
			}
		}

		[TestMethod]
		public void ResolvingAReminder_TheApisRefusalIsSaid() {
			using WorkflowHarness workflowHarness=WorkflowHarness.WithAlertFeatures(ApiWorkflow.FeatureAlertRecipients);
			workflowHarness.Server.Workflow.ListAlerts.Add(Alert(41,"Reminder",userNum:7,resource:"/maintitems/4"));
			Assert.AreEqual(AlertList.RefusalResolvesItself,AlertList.Act(workflowHarness.Api,new long[] { 41 },true,"Done."));
			Assert.AreEqual("Open",workflowHarness.Server.Workflow.ListAlerts.Single(x => x.AlertNum==41).State);
			Assert.AreEqual("",AlertList.Act(workflowHarness.Api,new long[] { 41 },false,"Seen."),"acknowledging it is fine");
			Assert.AreEqual("Acknowledged",workflowHarness.Server.Workflow.ListAlerts.Single(x => x.AlertNum==41).State);
		}
	}
}
