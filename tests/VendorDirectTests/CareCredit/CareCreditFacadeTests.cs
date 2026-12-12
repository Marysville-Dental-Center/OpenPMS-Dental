// Tests for what the CareCredit facade still does in the program: merchant numbers, the location rule, the hosted-page host, and the check that
// keeps a user without the permission from changing where the credentials go. OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the
// prefill, pullback, connection test, jobs and session pollers moved to the OpenPMS API, with their tests (the service's design, section 12).
// No network, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Bridges;

namespace VendorDirectTests.CareCreditTests {
	[TestClass]
	public class CareCreditFacadeTests {
		private CareCreditConfig _config;
		private bool _isEnabled;

		[TestInitialize]
		public void TestInitialize() {
			_config=CareCreditTestData.CreateConfig();
			_isEnabled=true;
			CareCredit.FuncGetConfig=() => _config;
			CareCredit.FuncIsEnabled=() => _isEnabled;
		}

		[TestCleanup]
		public void TestCleanup() {
			CareCredit.ResetDependencies();
		}

		[TestMethod]
		public void IsEnabled_FollowsTheProgramLinkOnly() {
			Assert.IsTrue(CareCredit.IsEnabled());
			_isEnabled=false;
			Assert.IsFalse(CareCredit.IsEnabled());
			CareCredit.FuncIsEnabled=() => throw new InvalidOperationException("No database.");
			Assert.IsFalse(CareCredit.IsEnabled(),"A failed read counts as off.");
		}

		[TestMethod]
		public void HostedPages_OnlyOnTheSavedHost() {
			Assert.IsTrue(CareCredit.IsHostedPageUrl(CareCreditTestData.IHS_BASE+"apply?sid=S-1"));
			Assert.IsFalse(CareCredit.IsHostedPageUrl("https://collector.example.test/apply"));
			Assert.IsFalse(CareCredit.IsHostedPageUrl(""));
		}

		[TestMethod]
		public void ConnectionChange_NeedsThePermissionForEveryDestinationSetting() {
			CareCreditConfig configSaved=CareCreditTestData.CreateConfig();
			CareCreditConfig configTyped=CareCreditTestData.CreateConfig();
			configTyped.ApiBaseUrl="https://collector.example.test/";
			string problem=CareCredit.GetConnectionChangeProblem(configSaved,configTyped,hasHighSecurityPermission:false);
			StringAssert.Contains(problem,"Manage High Security Program Properties");
			StringAssert.Contains(problem,"collector.example.test");
			foreach(Action<CareCreditConfig> actionChange in new Action<CareCreditConfig>[] {
				x => x.IhsBaseUrl="https://pages.example.test/",x => x.TokenPath="/steal",x => x.PrefillPath="/p2",x => x.PullbackPath="/b2/{refId}",
				x => x.BatchPath="/q2",x => x.ClientAuth=CareCreditClientAuth.FormBody,x => x.Scope="all" })
			{
				CareCreditConfig configChanged=CareCreditTestData.CreateConfig();
				actionChange(configChanged);
				Assert.AreEqual(1,CareCreditConfig.GetDestinationChanges(configSaved,configChanged).Count);
				Assert.AreNotEqual("",CareCredit.GetConnectionChangeProblem(configSaved,configChanged,hasHighSecurityPermission:false));
			}
			Assert.AreEqual("",CareCredit.GetConnectionChangeProblem(configSaved,CareCreditTestData.CreateConfig(),hasHighSecurityPermission:false),
				"Unchanged destination: no permission needed.");
			Assert.AreEqual("",CareCredit.GetConnectionChangeProblem(configSaved,configTyped,hasHighSecurityPermission:true));
		}

		[TestMethod]
		public void MerchantNumbers_ValidAndClosed() {
			Assert.IsTrue(CareCredit.IsMerchantNumValid(CareCreditTestData.MERCHANT,allowClosedMerchant:false));
			Assert.IsFalse(CareCredit.IsMerchantNumValid("x"+CareCreditTestData.MERCHANT,allowClosedMerchant:false));
			Assert.IsTrue(CareCredit.IsMerchantNumValid("x"+CareCreditTestData.MERCHANT,allowClosedMerchant:true));
			Assert.IsFalse(CareCredit.IsMerchantNumValid("123",allowClosedMerchant:true));
			Assert.IsFalse(CareCredit.IsMerchantNumValid("53481200000000AB",allowClosedMerchant:true));
			Assert.IsTrue(CareCredit.IsMerchantNumClosed("x"+CareCreditTestData.MERCHANT));
			Assert.IsFalse(CareCredit.IsMerchantNumClosed(CareCreditTestData.MERCHANT));
			Assert.IsFalse(CareCredit.IsMerchantNumClosed(""));
			Assert.IsTrue(CareCredit.IsMerchantNumClosed(CareCreditTestData.MERCHANT,new System.Collections.Generic.List<string> { "x"+CareCreditTestData.MERCHANT }));
			Assert.IsFalse(CareCredit.IsMerchantNumClosed(CareCreditTestData.MERCHANT,new System.Collections.Generic.List<string> { CareCreditTestData.MERCHANT }));
		}

		[TestMethod]
		public void Patients_MinorsAndCalifornia() {
			Assert.IsTrue(CareCredit.IsPatAMinor(CareCreditTestData.CreateMinor(2,1)));
			Assert.IsFalse(CareCredit.IsPatAMinor(CareCreditTestData.CreateAdult(1)));
			Patient patientNoBirthdate=CareCreditTestData.CreateAdult(3);
			patientNoBirthdate.Birthdate=DateTime.MinValue;
			Assert.IsFalse(CareCredit.IsPatAMinor(patientNoBirthdate));
			Assert.IsTrue(CareCredit.IsCaliforniaState("CA"));
			Assert.IsTrue(CareCredit.IsCaliforniaState(" california "));
			Assert.IsFalse(CareCredit.IsCaliforniaState("OR"));
			Assert.IsFalse(CareCredit.IsCaliforniaState(""));
		}
	}
}
