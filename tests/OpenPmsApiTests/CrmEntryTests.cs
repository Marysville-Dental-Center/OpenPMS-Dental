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

		///<summary>Owner, 2026-12-02 ("Hide until API-SET"): with the Communication section in Setup > CRM, Setup > OpenPMS API > Practice settings has no
		///section, so it (and Setup > OpenPMS API, its only item) is hidden until API-SET adds one.</summary>
		[TestMethod]
		public void PracticeSettings_HiddenUntilApiSetAddsASection() {
			Assert.AreEqual(0,OpenPmsDentalBusiness.Api.ApiPracticeSettings.CountSections);
			Assert.IsFalse(OpenPmsDentalBusiness.Api.ApiPracticeSettings.IsMenuShown(true,OpenPmsDentalBusiness.Api.ApiPracticeSettings.CountSections));
			Assert.IsTrue(OpenPmsDentalBusiness.Api.ApiPracticeSettings.IsMenuShown(true,1),"Shown once a section is there, by the address.");
			Assert.IsFalse(OpenPmsDentalBusiness.Api.ApiPracticeSettings.IsMenuShown(false,1));
		}

		[TestMethod]
		public void Module_ShowsItsLists_WhenAvailable_AndStaysWhenTheSessionEnded() {
			Assert.AreEqual("",CrmEntry.GetUnavailableText(true,true,false,CrmState.Available));
			Assert.AreEqual("",CrmEntry.GetUnavailableText(true,true,false,CrmState.Ended),"Ended keeps the module with its banner (crm.md 11.1).");
		}
	}
}
