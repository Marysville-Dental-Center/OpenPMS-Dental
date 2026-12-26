// UI-ORG-1 (docs/specs/ui-organization.md, 4.3 and U8; owner, 2026-12-02, answer 4: "Hide only if unusable"): where the CRM is reached and what it
// says when it cannot be used, with no window, tested without one. The CRM module, the toolbar's Inbox, the Family and Chart modules' Communication
// and Setup > CRM are shown from sign-in whenever this computer has an OpenPMS API address, never after a background check; until the CRM is there
// for the user (the check not back yet, the API not answering, the server not serving the CRM) the module and the Communication window's entries say
// why and what to do. A missing permission does not hide them: the click refuses with the permission's name (Security.IsAuthorized).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Api.Comm {
	public static class CrmEntry {
		///<summary>The heading of the module's empty state.</summary>
		public const string Title="The CRM isn't available";
		public const string TextChecking="Open PMS is asking the OpenPMS API for the CRM. This takes a moment after sign-in; click Refresh if it does not "
			+"come.";
		public const string TextNoAddress="This computer is not set up for the OpenPMS API, so there is no CRM to show. An administrator sets the "
			+"OpenPMS API's address on this computer.";
		public const string TextNoPermission="Your user has no Communication Contacts permission. An administrator can give it in Setup > Users and Security > Security.";
		public const string TextNotServed="The OpenPMS API on this server doesn't serve the CRM: its communication part is off or not installed. Ask "
			+"whoever runs the practice's OpenPMS API to turn it on, then click Refresh.";
		public const string TextNotAnswering="The OpenPMS API is not answering. Check that its computer is on and connected to the network, then click "
			+"Refresh.";

		///<summary>The CRM's entries (the module, Inbox, Communication on the Family and Chart modules, Setup > CRM): whenever this computer has an
		///OpenPMS API address, decided at sign-in from that local fact alone (U8).</summary>
		public static bool IsShown(bool hasAddress) {
			return hasAddress;
		}

		///<summary>Why the CRM cannot be used now, "" when it can. crmState: the sign-in's check, null while it has not come back (isChecking) or was not
		///made (no address, no permission: hasPermission false).</summary>
		public static string GetUnavailableText(bool hasAddress,bool hasPermission,bool isChecking,CrmState? crmState) {
			if(!hasAddress) {
				return TextNoAddress;
			}
			if(!hasPermission) {
				return TextNoPermission;
			}
			if(crmState==null) {
				return TextChecking;
			}
			switch(crmState.Value) {
				case CrmState.Available:
				case CrmState.Ended://the module stays with its banner (11.1)
					return "";
				case CrmState.Off:
					return TextNoAddress;
				case CrmState.NoPermission:
					return TextNoPermission;
				case CrmState.NotServed:
					return TextNotServed;
			}
			return isChecking ? TextChecking : TextNotAnswering;
		}
	}
}
