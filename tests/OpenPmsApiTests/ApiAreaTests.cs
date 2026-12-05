// MAINT-API-1 (docs/specs/maintenance-api.md, section 5): the office-wide switches of the routed areas, the start-up check, the unavailable
// refusal and fail-fast after an outage, without a server or database.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiAreaTests {
		private const string ADDRESS="api.example.com:8443";

		private static ApiAreaSwitches Switches(params (string key,string value)[] settings) {
			return ApiAreaSwitches.FromSettings(settings.Select(x => new KeyValuePair<string,string>(x.key,x.value)));
		}

		///<summary>Capabilities that list every maintenance operation in an enabled part, besides the fake's own.</summary>
		private static SystemCapabilities CapabilitiesServingMaintenance() {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="maintenance",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/maintitems",Since="1.1",
				Operations=ApiRouting.GetOperationIds(ApiArea.Maintenance).ToList() });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		[TestMethod]
		public void Switches_OnlyValueOneIsOn_KeyWithoutCase_UnknownAreasListed() {
			Assert.AreEqual("ApiAreaRoutedMaintenance",ApiAreaSwitches.GetSettingKey(ApiArea.Maintenance));
			Assert.AreEqual("",OpenPmsDentalBusiness.ForkSettings.GetKeyProblem(ApiAreaSwitches.GetSettingKey(ApiArea.Maintenance)),"A valid settings key.");
			Assert.IsFalse(Switches().IsOn(ApiArea.Maintenance),"No row: off.");
			Assert.IsFalse(Switches(("ApiAreaRoutedMaintenance","0")).IsOn(ApiArea.Maintenance));
			Assert.IsFalse(Switches(("ApiAreaRoutedMaintenance","true")).IsOn(ApiArea.Maintenance),"Only \"1\" is on.");
			Assert.IsTrue(Switches(("ApiAreaRoutedMaintenance","1")).IsOn(ApiArea.Maintenance));
			Assert.IsTrue(Switches(("apiarearoutedmaintenance","1")).IsOn(ApiArea.Maintenance),"The settings table compares keys without case.");
			Assert.AreEqual("",Switches(("ApiAreaRoutedMaintenance","1"),("CrmRefreshSeconds","30")).GetStartupProblem());
			ApiAreaSwitches apiAreaSwitches=Switches(("ApiAreaRoutedPatients","1"),("ApiAreaRoutedAppointments","1"),("ApiAreaRoutedForms","0"));
			CollectionAssert.AreEqual(new[] { "Appointments","Patients" },apiAreaSwitches.ListAreaNamesUnknownOn.ToList());
			Assert.AreEqual("This office sends these parts of the program through the OpenPMS API: Appointments, Patients. This version of the program "
				+"cannot. Install the current release on this computer.",apiAreaSwitches.GetStartupProblem());
		}

		[TestMethod]
		public void IsRouted_Off_FalseWithoutAsking() {
			bool isAsked=false;
			Assert.IsFalse(ApiRouting.IsRouted(ApiArea.Maintenance,ApiAreaSwitches.AllOff,() => { isAsked=true; return null; },
				new ApiFailFast(new ManualTimeProvider()),ADDRESS));
			Assert.IsFalse(isAsked,"An area that is off never opens a session.");
		}

		[TestMethod]
		public void IsRouted_OnAndServed_True_ElseUnavailable_NeverFalse() {
			ApiAreaSwitches apiAreaSwitches=Switches(("ApiAreaRoutedMaintenance","1"));
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,CapabilitiesServingMaintenance,apiFailFast,ADDRESS));
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,FakeApiServer.MakeCapabilities,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,ex.Code);
			Assert.AreEqual("The OpenPMS API does not serve maintenance in a version this program can use, so maintenance cannot be used until it does. "
				+"Ask the administrator to update the OpenPMS API.",ex.Message);
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,() => null,apiFailFast,ADDRESS),
				"Capabilities that could not be read: not served.");
			SystemCapabilities systemCapabilitiesV2=CapabilitiesServingMaintenance();
			systemCapabilitiesV2.ApiVersion="2.0";
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,() => systemCapabilitiesV2,
				apiFailFast,ADDRESS),"Another major version: not served.");
			SystemCapabilities systemCapabilitiesPartOff=CapabilitiesServingMaintenance();
			systemCapabilitiesPartOff.Parts.Last().Enabled=false;
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,() => systemCapabilitiesPartOff,
				apiFailFast,ADDRESS),"Its part turned off on the server: not served.");
		}

		[TestMethod]
		public void IsRouted_ApiDown_UnavailableThenFailsFastFor30Seconds() {
			ApiAreaSwitches apiAreaSwitches=Switches(("ApiAreaRoutedMaintenance","1"));
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			ApiFailFast apiFailFast=new ApiFailFast(manualTimeProvider);
			int countAsked=0;
			Func<SystemCapabilities?> funcDown=() => {
				countAsked++;
				throw new ApiException("createAuthSession",0,"","","No connection could be made.");
			};
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,funcDown,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,ex.Code);
			Assert.AreEqual("The OpenPMS API at api.example.com:8443 is not answering; maintenance cannot be used until it is back.",ex.Message);
			Assert.AreEqual(1,countAsked);
			manualTimeProvider.Advance(TimeSpan.FromSeconds(29));
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,funcDown,apiFailFast,ADDRESS));
			Assert.AreEqual(1,countAsked,"Within 30 seconds the call fails at once, without waiting for the connect time-out.");
			manualTimeProvider.Advance(TimeSpan.FromSeconds(1));
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,CapabilitiesServingMaintenance,apiFailFast,ADDRESS),"Tried again.");
			Assert.IsFalse(apiFailFast.IsFailing());
			//An answer that refuses (a status) is not an outage, and a missing address is the computer's setup: neither fails fast.
			Assert.ThrowsExactly<ApiException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,
				() => throw new ApiException("createAuthSession",401,"unauthorized","","Refused."),apiFailFast,ADDRESS));
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiRouting.IsRouted(ApiArea.Maintenance,apiAreaSwitches,
				() => throw new ApiConfigurationException("No OpenPMS API address is set on this computer."),apiFailFast,ADDRESS));
			Assert.IsFalse(apiFailFast.IsFailing());
		}
	}
}
