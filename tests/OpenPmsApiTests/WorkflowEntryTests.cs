// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1; owner,
// 2026-12-02), as logic with no window: Setup > Manage > Workflow by the API address alone; the alert poll and the toolbar button only while the
// alert check is on; the window's line for each reason the API cannot serve workflow, and none when it can.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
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

		[TestMethod]
		public void ToolBarButton_KeepsItsRule_HiddenWhileTheAlertCheckIsOff() {
			Assert.IsTrue(WorkflowEntry.IsToolBarButtonShown(180,Status(WorkflowAlertMonitorState.Counted)));
			Assert.IsTrue(WorkflowEntry.IsToolBarButtonShown(180,Status(WorkflowAlertMonitorState.Failed,"x")));
			Assert.IsTrue(WorkflowEntry.IsToolBarButtonShown(180,Status(WorkflowAlertMonitorState.Ended)));
			Assert.IsFalse(WorkflowEntry.IsToolBarButtonShown(180,Status(WorkflowAlertMonitorState.NotServed)));
			Assert.IsFalse(WorkflowEntry.IsToolBarButtonShown(180,Status(WorkflowAlertMonitorState.Off)));
			Assert.IsFalse(WorkflowEntry.IsToolBarButtonShown(0,Status(WorkflowAlertMonitorState.Counted)),"A read when the window opens does not show it.");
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
