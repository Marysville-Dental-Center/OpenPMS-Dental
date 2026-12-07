// UI-ORG-1 (docs/specs/ui-organization.md #9 to #13, U8; owner, 2026-12-02, answer 4: "Hide only if unusable"): the CRM's entries are shown by the
// API address alone, and the module says why while the CRM cannot be used, as logic with no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CrmEntryTests {
		[TestMethod]
		public void Entries_ShownByTheAddressAlone() {
			Assert.IsTrue(CrmEntry.IsShown(hasAddress:true));
			Assert.IsFalse(CrmEntry.IsShown(hasAddress:false));
		}

		[TestMethod]
		public void Module_SaysWhy_UntilTheCrmIsThere() {
			Assert.AreEqual(CrmEntry.TextChecking,CrmEntry.GetUnavailableText(true,true,true,null),"The check not back yet.");
			Assert.AreEqual(CrmEntry.TextNotAnswering,CrmEntry.GetUnavailableText(true,true,false,CrmState.Unavailable),"The API not answering.");
			Assert.AreEqual(CrmEntry.TextChecking,CrmEntry.GetUnavailableText(true,true,true,CrmState.Unavailable),"Asked again: says it is asking.");
			Assert.AreEqual(CrmEntry.TextNotServed,CrmEntry.GetUnavailableText(true,true,false,CrmState.NotServed));
			Assert.AreEqual(CrmEntry.TextNoPermission,CrmEntry.GetUnavailableText(true,false,false,null),"No Communication Contacts: no session.");
			Assert.AreEqual(CrmEntry.TextNoAddress,CrmEntry.GetUnavailableText(false,true,false,null));
		}

		///<summary>API-SET-1 (docs/specs/api-practice-settings.md, section 4): Setup > OpenPMS API > Practice settings, hidden since UI-ORG-1, is removed
		///with its window: each part's settings are edited where the part is set up.</summary>
		[TestMethod]
		public void PracticeSettings_WindowRemoved() {
			Assert.IsNull(typeof(OpenPmsDental.FrmCrmSettings).Assembly.GetType("OpenPmsDental.FrmApiPracticeSettings"));
			Assert.IsNull(typeof(OpenPmsDentalBusiness.Api.ApiSettingsEditor).Assembly.GetType("OpenPmsDentalBusiness.Api.ApiPracticeSettings"));
		}

		[TestMethod]
		public void Module_ShowsItsLists_WhenAvailable_AndStaysWhenTheSessionEnded() {
			Assert.AreEqual("",CrmEntry.GetUnavailableText(true,true,false,CrmState.Available));
			Assert.AreEqual("",CrmEntry.GetUnavailableText(true,true,false,CrmState.Ended),"Ended keeps the module with its banner (crm.md 11.1).");
		}
	}
}
