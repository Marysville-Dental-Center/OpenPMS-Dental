// API-1: the settings rows from the field table and the front desk windows' text, without a server (docs/specs/openpms-api-mode.md, 3.8): labels,
// durations, limits, booleans, the user list, a field this build does not know, the grid cells, the PIN state, a device change. Synthetic data only.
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
		private static ApiSettingsEditor CreateEditor() {
			JsonObject jsonObject=new JsonObject {
				["StaffIdle"]="00:20:00",
				["LockoutFailures"]=5,
				["EndEmployeeSessionAfterPunch"]=true,
				["FutureSetting"]=new JsonObject { ["Mode"]="Strict" },
			};
			return new ApiSettingsEditor(ApiSchemaFields.FrontdeskSettings,jsonObject);
		}

		[TestMethod]
		public void Labels_FromTheFieldNames() {
			Assert.AreEqual("Practice PIN failure alert",ApiSettingsEditor.GetLabel("PracticePinFailureAlert",ApiSettingKind.Integer));
			Assert.AreEqual("New PINs per hour",ApiSettingsEditor.GetLabel("NewPinsPerHour",ApiSettingKind.Integer));
			Assert.AreEqual("Devices act as user",ApiSettingsEditor.GetLabel("DevicesActAsUserNum",ApiSettingKind.User));
			Assert.AreEqual("Staff idle",ApiSettingsEditor.GetLabel("StaffIdle",ApiSettingKind.Duration));
			Assert.AreEqual(ApiSettingKind.User,ApiSettingsEditor.GetKind(ApiSchemaFields.FrontdeskSettings.Single(x => x.Name=="DevicesActAsUserNum")));
		}

		[TestMethod]
		public void Rows_EveryFieldOfTheTable_ThenTheUnknownOnes() {
			ApiSettingsEditor apiSettingsEditor=CreateEditor();
			CollectionAssert.AreEqual(ApiSchemaFields.FrontdeskSettings.Select(x => x.Name).Concat(new[] { "FutureSetting" }).ToList(),
				apiSettingsEditor.Rows.Select(x => x.Name).ToList());
			ApiSettingRow apiSettingRowIdle=apiSettingsEditor.GetRow("StaffIdle");
			Assert.AreEqual("0:20:00",apiSettingRowIdle.ValueText);
			Assert.AreEqual("0:20:00",apiSettingRowIdle.DefaultText,"The specification's default.");
			Assert.AreEqual("h:mm:ss",apiSettingRowIdle.Unit);
			Assert.AreEqual("",apiSettingsEditor.GetRow("StaffMax").ValueText,"A field the answer left out has no value.");
			Assert.AreEqual("On",apiSettingsEditor.GetRow("EndEmployeeSessionAfterPunch").DefaultText);
			ApiSettingRow apiSettingRowFuture=apiSettingsEditor.GetRow("FutureSetting");
			Assert.IsTrue(apiSettingRowFuture.IsUnknown && apiSettingRowFuture.IsReadOnly);
			Assert.AreEqual("{\"Mode\":\"Strict\"}",apiSettingRowFuture.ValueText);
			Assert.IsFalse(apiSettingsEditor.HasChanges);
		}

		[TestMethod]
		public void SetValue_CheckedAgainstTheSchema() {
			ApiSettingsEditor apiSettingsEditor=CreateEditor();
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("StaffIdle","20 minutes"));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("StaffIdle","0:60:00"));
			Assert.AreEqual("",apiSettingsEditor.SetValue("StaffIdle","1:05:30"));
			Assert.AreEqual("1:05:30",apiSettingsEditor.GetRow("StaffIdle").ValueText);
			Assert.AreEqual("Lockout failures: at least 1.",apiSettingsEditor.SetValue("LockoutFailures","0"));
			Assert.AreEqual("Lockout failures: type a whole number.",apiSettingsEditor.SetValue("LockoutFailures","-3"));
			Assert.AreEqual("Lockout failures: a number is needed.",apiSettingsEditor.SetValue("LockoutFailures",""));
			Assert.AreEqual("5",apiSettingsEditor.GetRow("LockoutFailures").ValueText,"A refused value keeps the old one.");
			Assert.AreEqual("",apiSettingsEditor.SetValue("EndEmployeeSessionAfterPunch","false"));
			Assert.AreEqual("",apiSettingsEditor.SetValue("DevicesActAsUserNum",""),"None, where null is allowed.");
			JsonObject jsonObjectChanges=apiSettingsEditor.GetChanges(out List<string> listNullFields);
			CollectionAssert.AreEquivalent(new[] { "StaffIdle","EndEmployeeSessionAfterPunch" },jsonObjectChanges.Select(x => x.Key).ToList(),
				"DevicesActAsUserNum was no value and stays no value: not a change.");
			Assert.AreEqual(0,listNullFields.Count);
			Assert.AreEqual("01:05:30",jsonObjectChanges["StaffIdle"]!.GetValue<string>());
			FrontdeskSettings frontdeskSettings=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out _);
			Assert.AreEqual("01:05:30",frontdeskSettings.StaffIdle);
			Assert.AreEqual(false,frontdeskSettings.EndEmployeeSessionAfterPunch);
			Assert.IsNull(frontdeskSettings.ExtensionData,"An unknown field is never in a change.");
		}

		[TestMethod]
		public void SettingValue_UserByName_HiddenMarked() {
			JsonObject jsonObject=new JsonObject { ["DevicesActAsUserNum"]=7 };
			ApiSettingsEditor apiSettingsEditor=new ApiSettingsEditor(ApiSchemaFields.FrontdeskSettings,jsonObject);
			List<FrontDeskChoice> listUsers=new List<FrontDeskChoice> { new FrontDeskChoice(7,"Example Front Desk",isHidden:true) };
			Assert.AreEqual("Example Front Desk (hidden)",FrontDeskText.GetSettingValue(apiSettingsEditor.GetRow("DevicesActAsUserNum"),listUsers));
			Assert.AreEqual("User 7",FrontDeskText.GetSettingValue(apiSettingsEditor.GetRow("DevicesActAsUserNum"),new List<FrontDeskChoice>()));
			apiSettingsEditor.SetValue("DevicesActAsUserNum","");
			Assert.AreEqual("None",FrontDeskText.GetSettingValue(apiSettingsEditor.GetRow("DevicesActAsUserNum"),listUsers));
			apiSettingsEditor.GetChanges(out List<string> listNullFields);
			CollectionAssert.AreEqual(new[] { "DevicesActAsUserNum" },listNullFields);
		}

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

		[TestMethod]
		public void SettingHint_FormatLimitsDefault() {
			ApiSettingsEditor apiSettingsEditor=CreateEditor();
			Assert.AreEqual("Type as h:mm:ss; the specification's default 0:20:00.",FrmApiSettingEdit.GetHint(apiSettingsEditor.GetRow("StaffIdle")));
			Assert.AreEqual("At least 1; the specification's default 5.",FrmApiSettingEdit.GetHint(apiSettingsEditor.GetRow("LockoutFailures")));
		}
	}
}
