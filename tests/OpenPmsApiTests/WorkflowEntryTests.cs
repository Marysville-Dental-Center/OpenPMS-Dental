// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1; owner,
// 2026-12-02), as logic with no window: Setup > Manage > Workflow by the API address alone; the alert poll and the toolbar button only while the
// alert check is on; the window's line for each reason the API cannot serve workflow, and none when it can.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WorkflowEntryTests {
		private static WorkflowAlertStatus Status(WorkflowAlertMonitorState workflowAlertMonitorState,string message="") {
			return new WorkflowAlertStatus(workflowAlertMonitorState,0,false,message);
		}

		private static WorkflowAccess AccessAll() {
			return new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => true);
		}

		[TestMethod]
		public void Menu_ShownByTheAddressAlone_WhateverThePollFound() {
			Assert.IsTrue(WorkflowEntry.IsMenuShown(hasAddress:true));
			Assert.IsFalse(WorkflowEntry.IsMenuShown(hasAddress:false));
		}

		[TestMethod]
		public void Poll_StartsWithAddressSignInAndTheAlertCheckOn() {
			Assert.IsTrue(WorkflowEntry.IsPollStarted(true,true,180));
			Assert.IsFalse(WorkflowEntry.IsPollStarted(true,true,0),"The alert check off: no poll.");
			Assert.IsFalse(WorkflowEntry.IsPollStarted(false,true,180),"No address: no poll.");
			Assert.IsFalse(WorkflowEntry.IsPollStarted(true,false,180),"Not signed in: no poll.");
		}

		///<summary>UI-ORG-1 (ui-organization.md #7, U8): the count is shown from sign-in by local facts alone, the address and the alert check, never by
		///the poll's answer; before the first answer and when the API does not serve workflow it says so.</summary>
		[TestMethod]
		public void ToolBarButton_ShownByTheAddressAndTheAlertCheck_NeverByThePoll() {
			Assert.IsTrue(WorkflowEntry.IsToolBarButtonShown(true,180));
			Assert.IsFalse(WorkflowEntry.IsToolBarButtonShown(true,0),"The alert check off (a local preference): no count to show.");
			Assert.IsFalse(WorkflowEntry.IsToolBarButtonShown(false,180),"No address: nothing of workflow.");
			Assert.AreEqual("Workflow alerts (?)",Status(WorkflowAlertMonitorState.Off).ButtonText,"Before the first answer.");
			StringAssert.Contains(Status(WorkflowAlertMonitorState.Off).ToolTip,"not been read yet");
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,Status(WorkflowAlertMonitorState.NotServed).ToolTip);
		}

		///<summary>UI-ORG-1 (answer 1, U9): the daily part is Alerts, Runs and History; the setup part Jobs, Templates and Settings; every tab in one part.
		///</summary>
		[TestMethod]
		public void Parts_SplitTheTabs_DailyAndSetup() {
			CollectionAssert.AreEqual(new[] { WorkflowTab.Alerts,WorkflowTab.Runs,WorkflowTab.History },WorkflowEntry.GetTabs(WorkflowPart.Daily).ToArray());
			CollectionAssert.AreEqual(new[] { WorkflowTab.Jobs,WorkflowTab.Templates,WorkflowTab.Settings },WorkflowEntry.GetTabs(WorkflowPart.Setup).ToArray());
			foreach(WorkflowTab workflowTab in System.Enum.GetValues(typeof(WorkflowTab))) {
				WorkflowPart workflowPart=WorkflowEntry.GetPart(workflowTab);
				Assert.IsTrue(WorkflowEntry.GetTabs(workflowPart).Contains(workflowTab),workflowTab+" is in its part.");
				Assert.IsFalse(WorkflowEntry.GetTabs(workflowPart==WorkflowPart.Daily ? WorkflowPart.Setup : WorkflowPart.Daily).Contains(workflowTab),
					workflowTab+" is in one part only.");
			}
			Assert.AreEqual("Workflow",WorkflowEntry.GetTitle(WorkflowPart.Daily));
			Assert.AreEqual("Workflow Setup",WorkflowEntry.GetTitle(WorkflowPart.Setup));
		}

		///<summary>A part none of whose tabs the user may see says so; the other part still opens.</summary>
		[TestMethod]
		public void Part_WithoutItsTabs_SaysWhy() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),AccessAll(),WorkflowPart.Daily));
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),AccessAll(),WorkflowPart.Setup));
			//Served without the settings and template operations, and no permission: the setup part has nothing; the daily part has the alerts.
			HashSet<string> hashSetNoSetup=new HashSet<string>(hashSetAll.Where(x => !x.Contains("Settings") && !x.Contains("Calendar")
				&& !x.Contains("Sending") && !x.Contains("Template")));
			WorkflowAccess workflowAccessNoSetup=new WorkflowAccess(hashSetNoSetup,x => false);
			Assert.AreEqual(WorkflowUnavailable.TextNoTabSetup,
				WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),workflowAccessNoSetup,WorkflowPart.Setup)?.Text);
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),workflowAccessNoSetup,WorkflowPart.Daily),
				"The alerts are everyone's.");
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,
				WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.NotServed),null,WorkflowPart.Daily)?.Text,"The reasons before the part's.");
		}

		[TestMethod]
		public void Window_SaysWhy_ForEachReason() {
			WorkflowUnavailable? workflowUnavailable=WorkflowEntry.GetUnavailable(false,Status(WorkflowAlertMonitorState.Off),null);
			Assert.AreEqual(WorkflowUnavailable.TextNoAddress,workflowUnavailable?.Text);
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.NotServed),null);
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,workflowUnavailable?.Text);
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Failed,"The OpenPMS API is not answering."),null);
			Assert.AreEqual("The OpenPMS API is not answering. "+WorkflowUnavailable.TextNotAnswering,workflowUnavailable?.Text,
				"Unreachable or not signed in: the API's own message, then what to do.");
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Ended,ApiSession.MessageEnded),null);
			Assert.AreEqual(ApiSession.MessageEnded,workflowUnavailable?.Text);
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Off),null);
			Assert.AreEqual(WorkflowUnavailable.TextNotReached,workflowUnavailable?.Text,"Not reached (an idle computer's poll skipped).");
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Failed,"No session for this user"),null);
			Assert.AreEqual("No session for this user. "+WorkflowUnavailable.TextNotAnswering,workflowUnavailable?.Text,"A sentence is closed first.");
			WorkflowAccess workflowAccessNoAlerts=new WorkflowAccess(new HashSet<string> { ApiOperations.GetCapabilities.OperationId },x => true);
			workflowUnavailable=WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),workflowAccessNoAlerts);
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,workflowUnavailable?.Text,"The capabilities without the alerts: not offered.");
		}

		[TestMethod]
		public void Window_ShowsWorkflow_WhenServed_EvenAfterALaterPollFailed() {
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),AccessAll()));
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Failed,"x"),AccessAll()),
				"The capabilities were read: the window opens, and a tab's own read says what fails.");
			WorkflowAccess workflowAccessNoPermission=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => false);
			Assert.IsNull(WorkflowEntry.GetUnavailable(true,Status(WorkflowAlertMonitorState.Counted),workflowAccessNoPermission),
				"Without Workflow Setup the Alerts and Settings tabs still show (3.7.1), read only.");
		}
	}
}
