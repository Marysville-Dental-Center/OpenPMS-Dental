// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1;
// owner, 2026-12-02), with no window, tested without one. Setup > Manage > Workflow is there whenever this computer has an OpenPMS API address,
// whatever the alert poll found; the window then opens and says why it cannot show workflow (not offered, not answering, the session ended)
// instead of the menu item hiding. The toolbar's Workflow alerts button keeps its rule, and stays hidden while the alert check is off.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Why the Workflow window cannot show workflow: the line it shows where its tabs would be, and whether it is a failure (the danger colour)
	///or a plain fact (not offered: the secondary colour, as a settings part not offered says it, 3.7.1).</summary>
	public sealed class WorkflowUnavailable {
		public const string TextNoAddress="This computer has no OpenPMS API address, so workflow cannot be shown. An administrator sets it in Setup > "
			+"OpenPMS API.";
		public const string TextNotOffered="The OpenPMS API does not offer workflow: its workflow part is off or not there on the server.";
		public const string TextNotReached="The OpenPMS API has not been reached yet. Close this window and open it again.";
		public const string TextNoTab="Your user has no permission for any part of workflow. Ask an administrator for Workflow Setup.";

		public string Text { get; }
		public bool IsProblem { get; }

		public WorkflowUnavailable(string text,bool isProblem) {
			Text=text;
			IsProblem=isProblem;
		}
	}

	///<summary>The entry points of the Workflow window (3.7.1; owner, 2026-12-02).</summary>
	public static class WorkflowEntry {
		///<summary>Setup > Manage > Workflow: whenever this computer has an OpenPMS API address, whatever the poll found.</summary>
		public static bool IsMenuShown(bool hasAddress) {
			return hasAddress;
		}

		///<summary>The alert poll runs for a signed-in user with an API address while the alert check is on (AlertCheckFrequencySeconds over 0).</summary>
		public static bool IsPollStarted(bool hasAddress,bool isSignedIn,int alertCheckSeconds) {
			return hasAddress && isSignedIn && alertCheckSeconds>0;
		}

		///<summary>The toolbar's Workflow alerts button: while the poll runs and its count is known, failed or the session ended; hidden while the alert
		///check is off (a read when the window opens does not show it).</summary>
		public static bool IsToolBarButtonShown(int alertCheckSeconds,WorkflowAlertStatus workflowAlertStatus) {
			return alertCheckSeconds>0 && workflowAlertStatus.IsShown;
		}

		///<summary>Why the window cannot show workflow after the capabilities were read (or tried), or null when it can. workflowAccess: from the
		///capabilities, null when they were not read.</summary>
		public static WorkflowUnavailable? GetUnavailable(bool hasAddress,WorkflowAlertStatus workflowAlertStatus,WorkflowAccess? workflowAccess) {
			if(!hasAddress) {
				return new WorkflowUnavailable(WorkflowUnavailable.TextNoAddress,isProblem:false);
			}
			switch(workflowAlertStatus.State) {
				case WorkflowAlertMonitorState.Ended:
					return new WorkflowUnavailable(ApiSession.MessageEnded,isProblem:true);
				case WorkflowAlertMonitorState.Failed:
					if(workflowAccess==null) {
						return new WorkflowUnavailable(workflowAlertStatus.Message=="" ? WorkflowUnavailable.TextNotReached : workflowAlertStatus.Message,isProblem:true);
					}
					break;//the capabilities were read before: the window opens, and a tab's own read says what fails
				case WorkflowAlertMonitorState.NotServed:
					return new WorkflowUnavailable(WorkflowUnavailable.TextNotOffered,isProblem:false);
			}
			if(workflowAccess==null) {
				return new WorkflowUnavailable(WorkflowUnavailable.TextNotReached,isProblem:true);
			}
			if(!workflowAccess.IsWorkflowShown) {
				return new WorkflowUnavailable(WorkflowUnavailable.TextNotOffered,isProblem:false);
			}
			if(!workflowAccess.IsJobsShown && !workflowAccess.IsTemplatesShown && !workflowAccess.IsSettingsShown && !workflowAccess.IsRunsShown
				&& !workflowAccess.IsHistoryShown && !workflowAccess.IsAlertsShown)
			{
				return new WorkflowUnavailable(WorkflowUnavailable.TextNoTab,isProblem:true);
			}
			return null;
		}
	}
}
