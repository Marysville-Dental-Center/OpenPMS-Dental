// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1; owner,
// 2026-12-02), as logic with no window: Setup > Manage > Workflow by the API address alone; the alert poll only while the alert check is on; the
// window's line for each reason the API cannot serve workflow, and none when it can. ALERTS-ONE (consistency-fixes.md, section 4): the toolbar's
// count and the daily window's Alerts tab are gone (their tests changed here; the menu's count is in AlertListTests).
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
		public void Poll_StartsWithSignInAndTheAlertCheckOn() {
			Assert.IsTrue(WorkflowEntry.IsPollStarted(true,180));
			Assert.IsFalse(WorkflowEntry.IsPollStarted(true,0),"The alert check off: no poll.");
			Assert.IsFalse(WorkflowEntry.IsPollStarted(false,180),"Not signed in: no poll.");
		}

		///<summary>ALERTS-ONE (ui-organization.md #7): the toolbar's Workflow alerts (n) is gone; before the first answer, and when the API does not serve
		///workflow, Alerts (n) counts the program's alerts alone (no "?").</summary>
		[TestMethod]
		public void ToolBarCount_Gone_TheMenuCountsTheProgramsBeforeTheFirstAnswer() {
			Assert.IsNull(typeof(WorkflowEntry).GetMethod("IsToolBarButtonShown"),"ALERTS-ONE: no toolbar count.");
			Assert.AreEqual(" (2)",AlertList.GetMenuText(2,Status(WorkflowAlertMonitorState.Off)).Suffix,"Before the first answer.");
			Assert.AreEqual(" (2)",AlertList.GetMenuText(2,Status(WorkflowAlertMonitorState.NotServed)).Suffix);
		}

		///<summary>UI-ORG-1 (answer 1, U9): the daily part is Runs and History (ALERTS-ONE: Alerts went to the Alerts window); the setup part Jobs,
		///Templates and Settings; every tab in one part.</summary>
		[TestMethod]
		public void Parts_SplitTheTabs_DailyAndSetup() {
			CollectionAssert.AreEqual(new[] { WorkflowTab.Runs,WorkflowTab.History },WorkflowEntry.GetTabs(WorkflowPart.Daily).ToArray());
			Assert.IsFalse(System.Enum.GetNames(typeof(WorkflowTab)).Contains("Alerts"),"ALERTS-ONE: the Alerts tab is gone.");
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
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),AccessAll(),WorkflowPart.Daily));
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),AccessAll(),WorkflowPart.Setup));
			//Served without the settings and template operations, and no permission: the setup part has nothing; ALERTS-ONE: nor has the daily part
			//(Runs need Workflow Setup, History Workflow Setup or the Family module; the alerts are in the Alerts window).
			HashSet<string> hashSetNoSetup=new HashSet<string>(hashSetAll.Where(x => !x.Contains("Settings") && !x.Contains("Calendar")
				&& !x.Contains("Sending") && !x.Contains("Template")));
			WorkflowAccess workflowAccessNoSetup=new WorkflowAccess(hashSetNoSetup,x => false);
			Assert.AreEqual(WorkflowUnavailable.TextNoTab,
				WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessNoSetup,WorkflowPart.Setup)?.Text);
			Assert.AreEqual(WorkflowUnavailable.TextNoTab,
				WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessNoSetup,WorkflowPart.Daily)?.Text,
				"ALERTS-ONE: no tab of either part (the Alerts tab was everyone's).");
			WorkflowAccess workflowAccessFamily=new WorkflowAccess(hashSetNoSetup,x => x==EnumPermType.FamilyModule);
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessFamily,WorkflowPart.Daily),
				"History with the Family module.");
			Assert.AreEqual(WorkflowUnavailable.TextNoTabSetup,
				WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessFamily,WorkflowPart.Setup)?.Text);
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,
				WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.NotServed),null,WorkflowPart.Daily)?.Text,"The reasons before the part's.");
		}

		///<summary>Workflow Setup opened with the tab Settings alone, and nothing said why.</summary>
		[TestMethod]
		public void Setup_NamesThePermission_OfTheTabsThatAreMissing() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			string permission=GroupPermissions.GetDesc(EnumPermType.WorkflowSetup);
			Assert.AreEqual("The tabs Jobs and Templates are not shown: they need the permission "+permission+".",
				WorkflowEntry.GetTabsMissingText(new WorkflowAccess(hashSetAll,x => false),WorkflowPart.Setup));
			Assert.AreEqual("The tab Jobs is not shown: it needs the permission "+permission+".",
				WorkflowEntry.GetTabsMissingText(new WorkflowAccess(hashSetAll,x => x==EnumPermType.EmailSend),WorkflowPart.Setup),"Whoever may send e-mails sees the templates.");
			Assert.AreEqual("",WorkflowEntry.GetTabsMissingText(new WorkflowAccess(hashSetAll,x => x==EnumPermType.WorkflowSetup),WorkflowPart.Setup));
			Assert.AreEqual("",WorkflowEntry.GetTabsMissingText(new WorkflowAccess(hashSetAll,x => x==EnumPermType.FamilyModule),WorkflowPart.Daily));
			HashSet<string> hashSetNoJobs=new HashSet<string>(hashSetAll.Where(x => !x.Contains("Job") && !x.Contains("Template")));
			Assert.AreEqual("",WorkflowEntry.GetTabsMissingText(new WorkflowAccess(hashSetNoJobs,x => false),WorkflowPart.Setup),"Not served: no permission would show it.");
		}

		[TestMethod]
		public void Window_SaysWhy_ForEachReason() {
			WorkflowUnavailable? workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.NotServed),null);
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,workflowUnavailable?.Text);
			workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Failed,"The OpenPMS API is not answering."),null);
			Assert.AreEqual("The OpenPMS API is not answering. "+WorkflowUnavailable.TextNotAnswering,workflowUnavailable?.Text,
				"Unreachable or not signed in: the API's own message, then what to do.");
			workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Ended,ApiSession.MessageEnded),null);
			Assert.AreEqual(ApiSession.MessageEnded,workflowUnavailable?.Text);
			workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Off),null);
			Assert.AreEqual(WorkflowUnavailable.TextNotReached,workflowUnavailable?.Text,"Not reached (an idle computer's poll skipped).");
			workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Failed,"No session for this user"),null);
			Assert.AreEqual("No session for this user. "+WorkflowUnavailable.TextNotAnswering,workflowUnavailable?.Text,"A sentence is closed first.");
			WorkflowAccess workflowAccessNoAlerts=new WorkflowAccess(new HashSet<string> { ApiOperations.GetCapabilities.OperationId },x => true);
			workflowUnavailable=WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessNoAlerts);
			Assert.AreEqual(WorkflowUnavailable.TextNotOffered,workflowUnavailable?.Text,"The capabilities without the alerts: not offered.");
		}

		[TestMethod]
		public void Window_ShowsWorkflow_WhenServed_EvenAfterALaterPollFailed() {
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),AccessAll()));
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Failed,"x"),AccessAll()),
				"The capabilities were read: the window opens, and a tab's own read says what fails.");
			WorkflowAccess workflowAccessNoPermission=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => false);
			Assert.IsNull(WorkflowEntry.GetUnavailable(Status(WorkflowAlertMonitorState.Counted),workflowAccessNoPermission),
				"Without Workflow Setup the Settings tab still shows (3.7.1), read only (ALERTS-ONE: the alerts are in the Alerts window).");
		}
	}
}
