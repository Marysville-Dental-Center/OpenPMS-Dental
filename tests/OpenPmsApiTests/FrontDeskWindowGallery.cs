// API-1: the gallery and the layout audit of the front desk windows (docs/specs/openpms-api-mode.md, 3.8; docs/port-notes/API-1.md): Front Desk
// Devices in each tab and when the server does not offer it, the PIN window before and after a new PIN for oneself and for another user, New device
// before and after the code, Edit Shared Device and Edit Setting, with clinics on and off. The real windows with fictional values and no network.
// The audit runs everywhere; the pictures are opt-in (OPMS_API1_GALLERY: <window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to
// pictures) and need a connected desktop. The PIN in the pictures is 123 456, a straight run the API never issues; the enroll code is fictional.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FrontDeskWindowGallery {
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,11,29,22,30,0,TimeSpan.Zero);

		///<summary>Every window and state of the gallery, by its file name.</summary>
		private static readonly string[] _arrayStates={
			"devices-devices","devices-devices-noclinics","devices-pins","devices-sessions","devices-settings","devices-notserved",
			"pin-self-haspin","pin-self-nopin","pin-self-shown","pin-other-haspin","pin-other-shown","pin-notserved",
			"enroll-before","enroll-before-noclinics","enroll-shown","enroll-shown-noclinics",
			"device-edit","device-edit-noclinics",
			"setting-duration","setting-user","setting-boolean",
		};

		[TestMethod]
		public void Gallery_FrontDeskWindows_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_API1_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_API1_GALLERY names the folder for the front desk windows' pictures.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						WpfGalleryKit.Render(CreateWindow(state),Path.Combine(folder!,state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to pictures (docs/how-to/manage-front-desk-devices.md): Front Desk Devices' Devices tab and a new PIN shown once, at 100%.
		///Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_FrontDesk() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				WpfGalleryKit.Render(CreateWindow("devices-devices"),Path.Combine(folder!,"howto-front-desk-devices.png"),1f);
				WpfGalleryKit.Render(CreateWindow("pin-self-shown"),Path.Combine(folder!,"howto-front-desk-pin.png"),1f);
			});
		}

		[TestMethod]
		public void LayoutAudit_EveryWindowAndState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			WpfGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates) {
					listProblems.AddRange(WpfGalleryKit.Audit(CreateWindow(state)).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"FrontDeskLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void PinWindow_ShowsThePinOnce_DropsItWhenClosed() {
			WpfGalleryKit.RunSta(() => {
				FrmFrontDeskPin frmFrontDeskPin=(FrmFrontDeskPin)CreateWindow("pin-self-shown");
				WpfGalleryKit.LayOut(frmFrontDeskPin);
				Assert.AreEqual("123 456",Field<WpfControls.UI.Label>(frmFrontDeskPin,"labelPin").Text);
				Assert.IsFalse(Field<WpfControls.UI.Button>(frmFrontDeskPin,"butGetPin").Visible,"No second PIN from the same window.");
				StringAssert.Contains(Field<WpfControls.UI.Label>(frmFrontDeskPin,"labelPinNote").Text,"will not be shown again");
				System.Reflection.MethodInfo methodInfo=typeof(FrmFrontDeskPin).GetMethod("FrmFrontDeskPin_FormClosed",
					System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
				methodInfo.Invoke(frmFrontDeskPin,new object?[] { frmFrontDeskPin,EventArgs.Empty });
				Assert.AreEqual("",Field<WpfControls.UI.Label>(frmFrontDeskPin,"labelPin").Text);
				Assert.IsNull(typeof(FrmFrontDeskPin).GetField("_frontDeskNewPin",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.GetValue(frmFrontDeskPin));
			});
		}

		private static T Field<T>(object instance,string name) {
			return (T)instance.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(instance)!;
		}

		private static FrontDeskWindowData CreateData(bool hasClinics) {
			FrontDeskWindowData frontDeskWindowData=new FrontDeskWindowData();
			frontDeskWindowData.Address="pms.example.com:8443";
			frontDeskWindowData.HasClinics=hasClinics;
			if(hasClinics) {
				frontDeskWindowData.ListClinics.Add(new FrontDeskChoice(1,"North Office"));
				frontDeskWindowData.ListClinics.Add(new FrontDeskChoice(2,"South Office"));
			}
			frontDeskWindowData.ListUsers.Add(new FrontDeskChoice(11,"Alex Example"));
			frontDeskWindowData.ListUsers.Add(new FrontDeskChoice(12,"Sam Sample"));
			frontDeskWindowData.ListUsers.Add(new FrontDeskChoice(13,"Jordan Test",isHidden:true));
			return frontDeskWindowData;
		}

		private static ApiPracticeTime GetPracticeTime() {
			return ApiPracticeTime.FromName("America/Los_Angeles");
		}

		private static FrontDeskContent CreateContent() {
			FrontDeskContent frontDeskContent=new FrontDeskContent();
			frontDeskContent.PracticeTime=GetPracticeTime();
			List<FrontdeskDevice> listDevices=new List<FrontdeskDevice> {
				new FrontdeskDevice { DeviceNum=1,Name="Front desk tablet",State="Active",ClinicNum=1,Roles=new List<string> { "StaffSessions","CheckIn" },
					DateTimeEnrolled=_dateTimeNow.AddDays(-40),DateTimeLastSeen=_dateTimeNow.AddMinutes(-3) },
				new FrontdeskDevice { DeviceNum=2,Name="Waiting room tablet",State="Active",ClinicNum=1,Roles=new List<string> { "CheckIn" },
					DateTimeEnrolled=_dateTimeNow.AddDays(-40),DateTimeLastSeen=_dateTimeNow.AddMinutes(-1) },
				new FrontdeskDevice { DeviceNum=3,Name="Chair 2 tablet",State="Locked",ClinicNum=2,Roles=new List<string> { "StaffSessions" },
					LockedUntil=_dateTimeNow.AddMinutes(12),PinFailures=5,DateTimeEnrolled=_dateTimeNow.AddDays(-12),DateTimeLastSeen=_dateTimeNow.AddMinutes(-2) },
				new FrontdeskDevice { DeviceNum=4,Name="Old lobby tablet",State="Revoked",RevokedReason="Unused",Roles=new List<string> { "CheckIn" },
					DateTimeEnrolled=_dateTimeNow.AddDays(-120),DateTimeLastSeen=_dateTimeNow.AddDays(-35),DateTimeRevoked=_dateTimeNow.AddDays(-5) },
			};
			frontDeskContent.Devices=new FrontDeskList<FrontdeskDevice>(listDevices,false);
			frontDeskContent.Pins=new FrontDeskList<FrontdeskPin>(new List<FrontdeskPin> {
				new FrontdeskPin { PinNum=1,Kind="Staff",UserNum=11,Name="Alex Example",IsActive=true,DateTimeSet=_dateTimeNow.AddDays(-20) },
				new FrontdeskPin { PinNum=2,Kind="Staff",UserNum=12,Name="Sam Sample",IsActive=true,DateTimeSet=_dateTimeNow.AddDays(-2) },
				new FrontdeskPin { PinNum=3,Kind="Staff",UserNum=13,Name="Jordan Test",IsActive=false,DateTimeSet=_dateTimeNow.AddDays(-200) },
			},false);
			frontDeskContent.Sessions=new FrontDeskList<FrontdeskSession>(new List<FrontdeskSession> {
				new FrontdeskSession { SessionNum=31,DeviceNum=1,Kind="DeviceStaff",StaffName="Alex Example",UserNum=11,IdleTimeout="00:20:00",
					DateTimeStart=_dateTimeNow.AddMinutes(-50),DateTimeLastActive=_dateTimeNow.AddMinutes(-3),ExpiresAt=_dateTimeNow.AddHours(9) },
				new FrontdeskSession { SessionNum=32,DeviceNum=2,Kind="DevicePatient",Mode="SelfCheckIn",FirstName="Riley",IdleTimeout="00:05:00",
					DateTimeStart=_dateTimeNow.AddMinutes(-2),DateTimeLastActive=_dateTimeNow.AddMinutes(-1),ExpiresAt=_dateTimeNow.AddMinutes(58) },
			},false);
			JsonObject jsonObjectSettings=new JsonObject {
				["StaffIdle"]="00:20:00",["StaffMax"]="10:00:00",["PatientSelfIdle"]="00:05:00",["PatientChairsideIdle"]="00:15:00",["PatientMax"]="01:00:00",
				["EmployeeIdle"]="00:03:00",["EmployeeMax"]="00:06:00",["EndEmployeeSessionAfterPunch"]=true,["LockoutFailures"]=5,
				["LockoutDuration"]="00:15:00",["FailureWindow"]="01:00:00",["PracticePinFailureCap"]=300,["PracticePinFailureAlert"]=20,
				["DeviceUnusedRevokeDays"]=30,["EnrollCodeLifetime"]="00:10:00",["ScheduleDayRange"]=31,["HandoffDaysBefore"]=1,["HandoffDaysAfter"]=7,
				["HealthHistoryStaleDays"]=365,["NewPinsPerHour"]=5,["DevicesActAsUserNum"]=12,["FutureSetting"]=7,
			};
			frontDeskContent.Settings=JsonSerializer.Deserialize<FrontdeskSettings>(jsonObjectSettings.ToJsonString(),ApiJson.Options);
			return frontDeskContent;
		}

		///<summary>A window in a state, laid out (its Load raised), with fictional values.</summary>
		private static System.Windows.FrameworkElement CreateWindow(string state) {
			bool hasClinics=!state.EndsWith("-noclinics",StringComparison.Ordinal);
			FrontDeskWindowData frontDeskWindowData=CreateData(hasClinics);
			if(state.StartsWith("devices-",StringComparison.Ordinal)) {
				FrmFrontDeskDevices frmFrontDeskDevices=new FrmFrontDeskDevices(frontDeskWindowData);
				WpfGalleryKit.RaiseLoad(frmFrontDeskDevices);
				FrontDeskContent frontDeskContent=CreateContent();
				if(state=="devices-notserved") {
					frontDeskContent.NotServedMessage="The OpenPMS API at pms.example.com:8443 does not offer Front Desk Devices.";
				}
				frmFrontDeskDevices.ShowContent(frontDeskContent);
				frmFrontDeskDevices.SelectTab(state=="devices-pins" ? 1 : state=="devices-sessions" ? 2 : state=="devices-settings" ? 3 : 0);
				return frmFrontDeskDevices;
			}
			if(state.StartsWith("pin-",StringComparison.Ordinal)) {
				FrontDeskPinWindowData frontDeskPinWindowData=new FrontDeskPinWindowData();
				frontDeskPinWindowData.IsSelf=state.StartsWith("pin-self",StringComparison.Ordinal) || state=="pin-notserved";
				frontDeskPinWindowData.Name=frontDeskPinWindowData.IsSelf ? "Alex Example" : "Sam Sample";
				frontDeskPinWindowData.Address="pms.example.com:8443";
				frontDeskPinWindowData.State=new FrontDeskPinState { HasPin=state!="pin-self-nopin",DateTimeSet=_dateTimeNow.AddDays(-20),
					PracticeTime=GetPracticeTime() };
				if(state=="pin-notserved") {
					frontDeskPinWindowData.State.NotServedMessage="The OpenPMS API at pms.example.com:8443 does not offer PINs for the shared devices.";
				}
				FrmFrontDeskPin frmFrontDeskPin=new FrmFrontDeskPin(frontDeskPinWindowData);
				WpfGalleryKit.RaiseLoad(frmFrontDeskPin);
				if(state.EndsWith("-shown",StringComparison.Ordinal)) {
					frmFrontDeskPin.ShowPin(new FrontDeskNewPin("123456",frontDeskPinWindowData.Name,11,_dateTimeNow));
				}
				return frmFrontDeskPin;
			}
			if(state.StartsWith("enroll-",StringComparison.Ordinal)) {
				FrmFrontDeskEnroll frmFrontDeskEnroll=new FrmFrontDeskEnroll(frontDeskWindowData,GetPracticeTime(),
					(name,clinicNum,listRoles) => throw new InvalidOperationException("The gallery asks nothing."));
				WpfGalleryKit.RaiseLoad(frmFrontDeskEnroll);
				if(state.StartsWith("enroll-shown",StringComparison.Ordinal)) {
					frmFrontDeskEnroll.ShowCode(new FrontDeskEnrollCode("EXMP-LCDE-2345",_dateTimeNow.AddMinutes(10),TimeSpan.FromMinutes(10),3));
				}
				return frmFrontDeskEnroll;
			}
			if(state.StartsWith("device-edit",StringComparison.Ordinal)) {
				FrontdeskDevice frontdeskDevice=CreateContent().Devices.Items[0];
				FrmFrontDeskDeviceEdit frmFrontDeskDeviceEdit=new FrmFrontDeskDeviceEdit(frontdeskDevice,frontDeskWindowData);
				WpfGalleryKit.RaiseLoad(frmFrontDeskDeviceEdit);
				return frmFrontDeskDeviceEdit;
			}
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.ForFrontDesk(CreateContent().Settings!);
			string name=state=="setting-duration" ? "StaffIdle" : state=="setting-user" ? "DevicesActAsUserNum" : "EndEmployeeSessionAfterPunch";
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow(name),frontDeskWindowData.ListUsers);
			WpfGalleryKit.RaiseLoad(frmApiSettingEdit);
			return frmApiSettingEdit;
		}
	}
}
