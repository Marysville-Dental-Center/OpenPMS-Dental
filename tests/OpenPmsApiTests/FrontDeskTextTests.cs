// API-1: the front desk windows' text, without a server (docs/specs/openpms-api-mode.md, 3.8): the grid cells, the PIN state, a device change.
// The settings rows moved to the settings catalog's tests (ApiSettingsCatalogTests, API-SET-1). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FrontDeskTextTests {
		[TestMethod]
		public void Cells_OfDevicesPinsSessions() {
			ApiPracticeTime apiPracticeTime=new ApiPracticeTime(TimeZoneInfo.Utc,true);
			FrontdeskDevice frontdeskDevice=new FrontdeskDevice { DeviceNum=4,Name="Waiting room\ttablet",State="Locked",ClinicNum=2,
				Roles=new List<string> { "CheckIn","TimeClock" },LockedUntil=new DateTimeOffset(2026,11,29,15,0,0,TimeSpan.Zero) };
			List<FrontDeskChoice> listClinics=new List<FrontDeskChoice> { new FrontDeskChoice(2,"North") };
			List<string> listCells=FrontDeskText.GetDeviceCells(frontdeskDevice,apiPracticeTime,true,listClinics);
			Assert.AreEqual("Waiting roomtablet",listCells[0],"Control characters removed.");
			Assert.AreEqual("North",listCells[1]);
			Assert.AreEqual("Patient check-in, Time clock (not offered)",listCells[2]);
			Assert.AreEqual("Locked",listCells[3]);
			Assert.AreNotEqual("",listCells[4]);
			Assert.AreEqual(6,FrontDeskText.GetDeviceCells(frontdeskDevice,apiPracticeTime,false,listClinics).Count,"No clinic column with clinics off.");
			Assert.AreEqual("Clinic 9",FrontDeskText.GetClinic(9,listClinics));
			Assert.AreEqual("None",FrontDeskText.GetClinic(null,listClinics));
			FrontdeskPin frontdeskPin=new FrontdeskPin { PinNum=1,Kind="Staff",Name="Example Staff",IsActive=true };
			Assert.AreEqual("Staff",FrontDeskText.GetPinCells(frontdeskPin,apiPracticeTime)[1]);
			FrontdeskSession frontdeskSession=new FrontdeskSession { SessionNum=5,DeviceNum=4,Kind="DevicePatient",Mode="Chairside",FirstName="Alex",
				StaffName="Example Staff",IdleTimeout="00:15:00",ExpiresAt=DateTimeOffset.UtcNow };
			List<string> listSessionCells=FrontDeskText.GetSessionCells(frontdeskSession,apiPracticeTime,new[] { frontdeskDevice });
			Assert.AreEqual("Patient, chairside",listSessionCells[1]);
			Assert.AreEqual("Alex (with Example Staff)",listSessionCells[2]);
		}

		[TestMethod]
		public void PinState_ForOneselfAndAnother() {
			ApiPracticeTime apiPracticeTime=new ApiPracticeTime(TimeZoneInfo.Utc,true);
			Assert.AreEqual("You have no PIN for the shared devices yet.",FrontDeskText.GetPinState(true,"",false,null,apiPracticeTime));
			StringAssert.StartsWith(FrontDeskText.GetPinState(true,"",true,DateTimeOffset.UtcNow,apiPracticeTime),"You have a PIN for the shared devices, set on ");
			Assert.AreEqual("Example Staff has no PIN for the shared devices yet.",FrontDeskText.GetPinState(false,"Example Staff",false,null,apiPracticeTime));
		}

		[TestMethod]
		public void DeviceChange_OnlyWhatChanged_KeepsARoleNotOffered() {
			FrontdeskDevice frontdeskDevice=new FrontdeskDevice { DeviceNum=4,Name="Tablet",State="Active",ClinicNum=2,
				Roles=new List<string> { "StaffSessions","TimeClock" } };
			FrontDeskDeviceChange frontDeskDeviceChange=FrontDeskDeviceChange.Get(frontdeskDevice," Tablet ",true,false,true,2);
			Assert.IsTrue(frontDeskDeviceChange.IsEmpty);
			frontDeskDeviceChange=FrontDeskDeviceChange.Get(frontdeskDevice,"Tablet",true,true,true,null);
			Assert.IsNull(frontDeskDeviceChange.Name);
			CollectionAssert.AreEquivalent(new[] { "TimeClock","StaffSessions","CheckIn" },frontDeskDeviceChange.Roles);
			Assert.IsTrue(frontDeskDeviceChange.IsClinicCleared);
			frontDeskDeviceChange=FrontDeskDeviceChange.Get(frontdeskDevice,"Front desk",true,false,false,null);
			Assert.AreEqual("Front desk",frontDeskDeviceChange.Name);
			Assert.IsFalse(frontDeskDeviceChange.IsClinicCleared,"With clinics off the clinic is never sent.");
			Assert.IsNull(frontDeskDeviceChange.ClinicNum);
		}
	}
}
