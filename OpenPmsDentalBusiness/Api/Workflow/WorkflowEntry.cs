// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1;
// owner, 2026-12-02), with no window, tested without one. Setup > Manage > Workflow is always there,
// whatever the alert poll found; the window then opens on an empty state that says why it cannot show workflow and what to do (not offered, not
// answering, the session ended, no permission) instead of the menu item hiding, and its Refresh looks again.
// UI-ORG-1 (docs/specs/ui-organization.md, rules U3, U4, U8 and U9; owner, 2026-12-02, answers 1, 2 and 4): workflow splits into its daily part
// (Alerts, Runs, History: the Manage module's Workflow button, the toolbar's Workflow alerts and the Family module's Workflow history) and its setup
// part (Jobs, Templates, Settings: Setup > Manage > Workflow), one window class showing each part's tabs. Every entry is always shown.
// ALERTS-ONE (docs/specs/consistency-fixes.md, section 4; owner, 2026-12-11, "one alert list, in the Alerts menu"): the toolbar's Workflow alerts
// (n) and the daily window's Alerts tab are gone; the API's alerts are counted in Alerts (n) and listed in the Alerts window (AlertList). The daily
// part is Runs and History.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>The two parts of workflow (ui-organization.md, U9): each has its own entry and the window shows only its tabs.</summary>
	public enum WorkflowPart {
		///<summary>Runs and History: the Manage module's Workflow button, the Family module's Workflow history, an alert's Open (ALERTS-ONE).</summary>
		Daily,
		///<summary>Jobs, Templates and Settings: Setup > Manage > Workflow.</summary>
		Setup,
	}

	///<summary>The tabs of the Workflow window, by part. ALERTS-ONE: the Alerts tab went to the Alerts window (AlertList).</summary>
	public enum WorkflowTab {
		Jobs,
		Templates,
		Settings,
		Runs,
		History,
	}

	///<summary>Why the Workflow window cannot show workflow: its empty state's heading and the reason in plain words with what to do.</summary>
	public sealed class WorkflowUnavailable {
		public const string Title="Workflow isn't available";
		public const string TextNotOffered="The OpenPMS API on this server doesn't serve workflow: its workflow part is off or not installed. Ask "
			+"whoever runs the practice's OpenPMS API to turn it on, then click Refresh.";
		public const string TextNotAnswering="Check that the OpenPMS API's computer is on and connected to the network, then click Refresh.";
		public const string TextNotReached="The OpenPMS API has not been reached yet. Click Refresh to try again.";
		public const string TextNoTab="Your user has no permission for any part of workflow. An administrator can give your user Workflow Setup "
			+"in Setup > Users and Security > Security, then click Refresh.";
		///<summary>UI-ORG-1: a part whose tabs the user may not see while the other part's are there.</summary>
		public const string TextNoTabDaily="Your user has no permission for workflow's daily tabs (runs, history). An administrator can give your "
			+"user the permission in Setup > Users and Security > Security, then click Refresh.";
		public const string TextNoTabSetup="Your user has no permission for workflow's setup (jobs, templates, settings). An administrator can give your "
			+"user Workflow Setup in Setup > Users and Security > Security, then click Refresh.";

		public string Text { get; }

		public WorkflowUnavailable(string text) {
			Text=text;
		}
	}

	///<summary>The entry points of the Workflow window (3.7.1; owner, 2026-12-02; ui-organization.md 4.2, UI-ORG-1).</summary>
	public static class WorkflowEntry {
		private static readonly WorkflowTab[] _arrayTabsDaily={ WorkflowTab.Runs,WorkflowTab.History };
		private static readonly WorkflowTab[] _arrayTabsSetup={ WorkflowTab.Jobs,WorkflowTab.Templates,WorkflowTab.Settings };

		///<summary>The tabs of a part, in the order the window shows them.</summary>
		public static IReadOnlyList<WorkflowTab> GetTabs(WorkflowPart workflowPart) {
			return workflowPart==WorkflowPart.Daily ? _arrayTabsDaily : _arrayTabsSetup;
		}

		///<summary>The part a tab belongs to.</summary>
		public static WorkflowPart GetPart(WorkflowTab workflowTab) {
			return System.Array.IndexOf(_arrayTabsDaily,workflowTab)>=0 ? WorkflowPart.Daily : WorkflowPart.Setup;
		}

		///<summary>The window's title for a part: the daily window is Workflow, the setup window Workflow Setup (as Open Dental's Tasks and its setup).
		///</summary>
		public static string GetTitle(WorkflowPart workflowPart) {
			return workflowPart==WorkflowPart.Daily ? "Workflow" : "Workflow Setup";
		}

		///<summary>Whether the user sees a tab, from what the server serves and the user's permissions.</summary>
		public static bool IsTabShown(WorkflowAccess workflowAccess,WorkflowTab workflowTab) {
			switch(workflowTab) {
				case WorkflowTab.Jobs:
					return workflowAccess.IsJobsShown;
				case WorkflowTab.Templates:
					return workflowAccess.IsTemplatesShown;
				case WorkflowTab.Settings:
					return workflowAccess.IsSettingsShown;
				case WorkflowTab.Runs:
					return workflowAccess.IsRunsShown;
				case WorkflowTab.History:
					return workflowAccess.IsHistoryShown;
			}
			return false;
		}

		///<summary>Workflow Setup's line about the tabs that the user has no permission for, "" when none is missing. The daily window says nothing: most who open it are to see History alone.</summary>
		public static string GetTabsMissingText(WorkflowAccess workflowAccess,WorkflowPart workflowPart) {
			if(workflowPart!=WorkflowPart.Setup) {
				return "";
			}
			List<string> listTabs=new List<string>();
			List<string> listPermissions=new List<string>();
			foreach(WorkflowTab workflowTab in GetTabs(workflowPart)) {
				string permission=workflowAccess.GetPermissionMissing(workflowTab);
				if(permission=="") {
					continue;
				}
				listTabs.Add(workflowTab.ToString());
				if(!listPermissions.Contains(permission)) {
					listPermissions.Add(permission);
				}
			}
			if(listTabs.Count==0) {
				return "";
			}
			return (listTabs.Count==1 ? "The tab "+listTabs[0]+" is not shown: it needs" : "The tabs "+string.Join(" and ",listTabs)+" are not shown: they need")
				+" the permission "+string.Join(" and ",listPermissions)+".";
		}

		///<summary>The alert poll runs for a signed-in user while the alert check is on (AlertCheckFrequencySeconds over 0).</summary>
		public static bool IsPollStarted(bool isSignedIn,int alertCheckSeconds) {
			return isSignedIn && alertCheckSeconds>0;
		}

		///<summary>Why the window cannot show workflow after the capabilities were read (or tried), or null when it can. workflowAccess: from the
		///capabilities, null when they were not read. Both parts together (the old one window).</summary>
		public static WorkflowUnavailable? GetUnavailable(WorkflowAlertStatus workflowAlertStatus,WorkflowAccess? workflowAccess) {
			return GetUnavailable(workflowAlertStatus,workflowAccess,null);
		}

		///<summary>Why the window of a part cannot show it, or null when it can (UI-ORG-1): as above, and a part none of whose tabs the user may see
		///says so; workflowPart null checks every tab.</summary>
		public static WorkflowUnavailable? GetUnavailable(WorkflowAlertStatus workflowAlertStatus,WorkflowAccess? workflowAccess,
			WorkflowPart? workflowPart)
		{
			WorkflowUnavailable? workflowUnavailable=GetUnavailableAny(workflowAlertStatus,workflowAccess);
			if(workflowUnavailable!=null || workflowPart==null) {
				return workflowUnavailable;
			}
			foreach(WorkflowTab workflowTab in GetTabs(workflowPart.Value)) {
				if(IsTabShown(workflowAccess!,workflowTab)) {
					return null;
				}
			}
			return new WorkflowUnavailable(workflowPart==WorkflowPart.Daily ? WorkflowUnavailable.TextNoTabDaily : WorkflowUnavailable.TextNoTabSetup);
		}

		private static WorkflowUnavailable? GetUnavailableAny(WorkflowAlertStatus workflowAlertStatus,WorkflowAccess? workflowAccess) {
			switch(workflowAlertStatus.State) {
				case WorkflowAlertMonitorState.Ended:
					return new WorkflowUnavailable(ApiSession.MessageEnded);
				case WorkflowAlertMonitorState.Failed:
					if(workflowAccess==null) {
						//The API's own message (not answering, not signed in), then what to do.
						string message=workflowAlertStatus.Message.Trim();
						return new WorkflowUnavailable(message=="" ? WorkflowUnavailable.TextNotReached
							: message+(message.EndsWith(".") ? " " : ". ")+WorkflowUnavailable.TextNotAnswering);
					}
					break;//the capabilities were read before: the window opens, and a tab's own read says what fails
				case WorkflowAlertMonitorState.NotServed:
					return new WorkflowUnavailable(WorkflowUnavailable.TextNotOffered);
			}
			if(workflowAccess==null) {
				return new WorkflowUnavailable(WorkflowUnavailable.TextNotReached);
			}
			if(!workflowAccess.IsWorkflowShown) {
				return new WorkflowUnavailable(WorkflowUnavailable.TextNotOffered);
			}
			if(!workflowAccess.IsJobsShown && !workflowAccess.IsTemplatesShown && !workflowAccess.IsSettingsShown && !workflowAccess.IsRunsShown
				&& !workflowAccess.IsHistoryShown)
			{
				return new WorkflowUnavailable(WorkflowUnavailable.TextNoTab);
			}
			return null;
		}
	}
}
