// UI-ORG-1 (docs/specs/ui-organization.md #9 to #13, U8) and NO-API-QUESTION (docs/specs/no-api-question.md, section 2; owner, 2026-12-31): what the CRM module shows until the CRM is there for the user, in the
// words of the other modules, and how soon it asks again, as logic with no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CrmEntryTests {
		private static readonly ApiException _exceptionDown=new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering.");

		[TestMethod]
		public void Module_Loads_UntilTheCheckIsBack() {
			Assert.AreEqual(ScreenLoadState.Loading,CrmEntry.GetLoadState(true,true,null));
			Assert.AreEqual(ScreenLoadState.Loading,CrmEntry.GetLoadState(true,false,null),"Not asked yet.");
			Assert.AreEqual(ScreenLoadState.Loading,CrmEntry.GetLoadState(true,true,CrmState.Unavailable),"Asked again.");
			Assert.AreEqual("",CrmEntry.GetFailedText(true,true,null,null));
			StringAssert.Contains(CrmEntry.GetMessage(true,true,null,null),"still loading");
		}

		[TestMethod]
		public void Module_SaysWhy_WhenItCannotBeShown() {
			Assert.AreEqual(ScreenLoadState.Failed,CrmEntry.GetLoadState(true,false,CrmState.Unavailable));
			string text=CrmEntry.GetFailedText(true,false,CrmState.Unavailable,_exceptionDown);
			StringAssert.StartsWith(text,"The CRM cannot be shown now.\r\n"+ApiException.GetNoticeText(_exceptionDown));
			StringAssert.EndsWith(text,"Open PMS keeps trying. The CRM shows here as soon as there is an answer.");
			Assert.IsFalse(CrmEntry.GetMessage(true,false,CrmState.Unavailable,_exceptionDown).Contains("shows here"),"A click on Communication: nothing will show there.");
			string textEnded=CrmEntry.GetNoAnswerText(new ApiException("listCommInbox",401,"session_ended","",ApiSession.MessageEnded));
			StringAssert.Contains(textEnded,ApiSession.MessageEnded);
			Assert.IsFalse(textEnded.Contains("keeps trying"),"Ended for good: nothing is asked again before the next sign-in.");
			Assert.AreEqual(CrmEntry.TextNotServed,CrmEntry.GetFailedText(true,false,CrmState.NotServed,null));
			Assert.AreEqual(CrmEntry.TextNoPermission,CrmEntry.GetFailedText(false,false,null,null),"No Communication Contacts: no session.");
			Assert.AreEqual(ScreenLoadState.Failed,CrmEntry.GetLoadState(false,false,null));
		}

		[TestMethod]
		public void Module_ShowsItsLists_WhenAvailable_AndStaysWhenTheSessionEnded() {
			Assert.AreEqual(ScreenLoadState.Shown,CrmEntry.GetLoadState(true,false,CrmState.Available));
			Assert.AreEqual(ScreenLoadState.Shown,CrmEntry.GetLoadState(true,false,CrmState.Ended),"Ended keeps the module with its banner (crm.md 11.1).");
			Assert.AreEqual("",CrmEntry.GetMessage(true,false,CrmState.Available,null));
		}

		[TestMethod]
		public void WithoutAnAnswer_ItIsAskedAgainSoon_WhileItIsOnTheScreen() {
			Assert.AreEqual(CrmEntry.SECONDS_AGAIN,CrmEntry.GetSecondsAgain(CrmState.Unavailable,true,true,60));
			Assert.AreEqual(60,CrmEntry.GetSecondsAgain(CrmState.Unavailable,true,false,60),"Nobody waits for it.");
			Assert.AreEqual(CrmEntry.SECONDS_AGAIN,CrmEntry.GetSecondsAgain(CrmState.Available,true,true,60),"The check had an answer, the first list has none.");
			Assert.AreEqual(60,CrmEntry.GetSecondsAgain(CrmState.Available,true,false,60));
			Assert.AreEqual(60,CrmEntry.GetSecondsAgain(CrmState.Available,false,true,60),"With a list on the screen.");
			Assert.AreEqual(60,CrmEntry.GetSecondsAgain(CrmState.NotServed,true,true,60));
		}

		///<summary>API-SET-1 (docs/specs/api-practice-settings.md, section 4): Setup > OpenPMS API > Practice settings, hidden since UI-ORG-1, is removed
		///with its window: each part's settings are edited where the part is set up.</summary>
		[TestMethod]
		public void PracticeSettings_WindowRemoved() {
			Assert.IsNull(typeof(OpenPmsDental.FrmCrmSettings).Assembly.GetType("OpenPmsDental.FrmApiPracticeSettings"));
			Assert.IsNull(typeof(OpenPmsDentalBusiness.Api.ApiSettingsEditor).Assembly.GetType("OpenPmsDentalBusiness.Api.ApiPracticeSettings"));
		}
	}
}
