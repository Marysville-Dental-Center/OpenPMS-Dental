// UI-ORG-1 (docs/specs/ui-organization.md, 4.3 and U8) and NO-API-QUESTION (docs/specs/no-api-question.md, section 2; owner, 2026-12-31: "Everything should be consistent"): what the CRM module shows while it
// is not there for the user, with no window, tested without one. Its entries (the module, the toolbar's Inbox, the Family and Chart modules' Communication, Setup > CRM) are always there, but for a practice of basic
// modules only. Until the CRM is there for the user the module says what the other modules say: that it is loading, or why it cannot be shown. A missing permission does not hide anything: the click refuses
// with the permission's name (Security.IsAuthorized).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Comm {
	public static class CrmEntry {
		public const string TextNoPermission="Your user has no Communication Contacts permission. An administrator can give it in Setup > Users and Security > Security.";
		public const string TextNotServed="The OpenPMS API on this server doesn't serve the CRM: its communication part is off or not installed. Ask "
			+"whoever runs the practice's OpenPMS API to turn it on, then click Refresh.";
		///<summary>How soon it is asked again while the module is on the screen and says that there is no answer: as the other modules (ApiScreenSession).</summary>
		public const int SECONDS_AGAIN=5;

		///<summary>What the module shows. crmState: the sign-in's check, null while it has not come back or was not made (no permission).</summary>
		public static ScreenLoadState GetLoadState(bool hasPermission,bool isChecking,CrmState? crmState) {
			if(!hasPermission) {
				return ScreenLoadState.Failed;
			}
			if(crmState==CrmState.Available || crmState==CrmState.Ended) {//Ended: the module stays with its banner (crm.md 11.1)
				return ScreenLoadState.Shown;
			}
			return isChecking || crmState==null ? ScreenLoadState.Loading : ScreenLoadState.Failed;
		}

		///<summary>Why it cannot be shown, for GetLoadState's Failed; else "". exception: what the check ended with.</summary>
		public static string GetFailedText(bool hasPermission,bool isChecking,CrmState? crmState,Exception? exception) {
			if(GetLoadState(hasPermission,isChecking,crmState)!=ScreenLoadState.Failed) {
				return "";
			}
			if(!hasPermission || crmState==CrmState.NoPermission) {
				return TextNoPermission;
			}
			return crmState==CrmState.NotServed ? TextNotServed : GetNoAnswerText(exception);
		}

		///<summary>The words of the other modules when there is no answer.</summary>
		public static string GetNoAnswerText(Exception? exception) {
			string text=Lans.g("CrmEntry","The CRM cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(exception);
			if(IsEndFinal(exception)) {
				return text;//nothing is asked again before the next sign-in, which the reason says
			}
			return text+"\r\n\r\n"
				+Lans.g("CrmEntry","Open PMS keeps trying. The CRM shows here as soon as there is an answer.");
		}

		private static bool IsEndFinal(Exception? exception) {
			ApiException? apiException=exception as ApiException;
			return ApiSession.IsEndedException(apiException) && !ApiSession.IsTimedOutException(apiException);
		}

		///<summary>For a click on Communication while the CRM is not there: "" when it is.</summary>
		public static string GetMessage(bool hasPermission,bool isChecking,CrmState? crmState,Exception? exception) {
			switch(GetLoadState(hasPermission,isChecking,crmState)) {
				case ScreenLoadState.Shown:
					return "";
				case ScreenLoadState.Loading:
					return Lans.g("CrmEntry","The CRM is still loading. Please try again in a moment.");
			}
			if(crmState==CrmState.Unavailable && hasPermission) {
				return Lans.g("CrmEntry","The CRM cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(exception);
			}
			return GetFailedText(hasPermission,isChecking,crmState,exception);
		}

		///<summary>The seconds until the CRM asks again. isNothingRead: the CRM is there, and its first list is not.</summary>
		public static int GetSecondsAgain(CrmState? crmState,bool isNothingRead,bool isOnScreen,int secondsRefresh) {
			bool isWaitedFor=crmState==CrmState.Unavailable || (crmState==CrmState.Available && isNothingRead);
			return isWaitedFor && isOnScreen ? Math.Min(SECONDS_AGAIN,secondsRefresh) : secondsRefresh;
		}
	}
}
