// API-2b: where the Workflow window is reached and what it says when it cannot show workflow (docs/specs/openpms-api-mode.md, section 3.7.1;
// owner, 2026-12-02), with no window, tested without one. Setup > Manage > Workflow is there whenever this computer has an OpenPMS API address,
// whatever the alert poll found; the window then opens on an empty state that says why it cannot show workflow and what to do (not offered, not
// answering, the session ended, no permission) instead of the menu item hiding, and its Refresh looks again. The toolbar's Workflow alerts button
// keeps its rule, and stays hidden while the alert check is off.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Why the Workflow window cannot show workflow: its empty state's heading and the reason in plain words with what to do.</summary>
	public sealed class WorkflowUnavailable {
		public const string Title="Workflow isn't available";
		public const string TextNoAddress="This computer is not set up for the OpenPMS API, so there is no workflow to show. An administrator sets the "
			+"OpenPMS API's address on this computer.";
		public const string TextNotOffered="The OpenPMS API on this server doesn't serve workflow: its workflow part is off or not installed. Ask "
			+"whoever runs the practice's OpenPMS API to turn it on, then click Refresh.";
		public const string TextNotAnswering="Check that the OpenPMS API's computer is on and connected to the network, then click Refresh.";
		public const string TextNotReached="The OpenPMS API has not been reached yet. Click Refresh to try again.";
		public const string TextNoTab="Your user has no permission for any part of workflow. An administrator can give your user Workflow Setup "
			+"in Setup > Security, then click Refresh.";

		public string Text { get; }

		public WorkflowUnavailable(string text) {
			Text=text;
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
				return new WorkflowUnavailable(WorkflowUnavailable.TextNoAddress);
			}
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
				&& !workflowAccess.IsHistoryShown && !workflowAccess.IsAlertsShown)
			{
				return new WorkflowUnavailable(WorkflowUnavailable.TextNoTab);
			}
			return null;
		}
	}
}
