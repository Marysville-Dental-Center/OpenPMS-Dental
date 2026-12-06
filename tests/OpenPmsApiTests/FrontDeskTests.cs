// API-1: Front Desk Devices against the fake API (docs/specs/openpms-api-mode.md, 3.8; docs/port-notes/API-1.md): served or not, devices with paging,
// If-Match, 412 and explicit nulls, revoke and unlock, enroll codes, settings with ETag, 412 and a field this build does not know, PINs for oneself and
// for another user (sent once, never kept: no log line, no ETag, no field of the adapter), 403 and 429, the messages, the practice's time zone, the
// field table and nothing shown without the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FrontDeskTests {
		private const long AdminUserNum=1;
		private const long StaffUserNum=2;

		///<summary>A session for userNum and the adapter over it, with the log and the ETags it uses.</summary>
		private sealed class Client:IDisposable {
			public readonly List<string> ListLog=new List<string>();
			public readonly ApiETags ApiETags=new ApiETags();
			public readonly ApiTransport ApiTransport;
			public readonly ApiSession ApiSession;
			public readonly ApiFrontDesk ApiFrontDesk;

			public Client(FakeApiServer fakeApiServer,long userNum) {
				ApiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,ListLog);
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,userNum,ApiAuthMethod.Password,"EXAMPLE-PC");
				ApiFrontDesk=new ApiFrontDesk(() => ApiSession,ApiETags);
			}

			public void Dispose() {
				ApiTransport.Dispose();
			}
		}

		///<summary>The fake API with its front desk part served.</summary>
		private static FakeApiServer StartServer() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.FrontDesk.IsServed=true;
			return fakeApiServer;
		}

		[TestMethod]
		public void Capabilities_ServedOrNot_TheWindowSaysWhy() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,AdminUserNum);
			SystemCapabilities systemCapabilities=client.ApiFrontDesk.GetCapabilities();
			Assert.IsTrue(ApiRouting.IsServed(systemCapabilities,FrontDeskOperations.WindowOperationIds));
			Assert.IsTrue(ApiRouting.IsServed(systemCapabilities,FrontDeskOperations.PinMeOperationIds));
			FrontDeskContent frontDeskContent=FrontDeskContent.Read(client.ApiFrontDesk,fakeApiServer.Address);
			Assert.AreEqual("",frontDeskContent.NotServedMessage);
			Assert.IsTrue(frontDeskContent.PracticeTime.IsPracticeZone,"America/Los_Angeles is found in NLS mode.");
			fakeApiServer.FrontDesk.IsServed=false;
			frontDeskContent=FrontDeskContent.Read(client.ApiFrontDesk,fakeApiServer.Address);
			Assert.AreEqual("The OpenPMS API at "+fakeApiServer.Address+" does not offer Front Desk Devices.",frontDeskContent.NotServedMessage);
			Assert.IsNull(frontDeskContent.Settings,"Nothing else is read when the server does not serve the window.");
		}

		[TestMethod]
		public void Devices_Paged_DuplicatesRemoved_CutAtTenPages() {
			using FakeApiServer fakeApiServer=StartServer();
			for(int i=0;i<2500;i++) {
				fakeApiServer.FrontDesk.AddDevice("Example tablet "+i);
			}
			using Client client=new Client(fakeApiServer,AdminUserNum);
			FrontDeskList<FrontdeskDevice> frontDeskList=client.ApiFrontDesk.ListDevices();
			Assert.AreEqual(2500,frontDeskList.Items.Count);
			Assert.IsFalse(frontDeskList.IsCut);
			List<string> listPaths=fakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1/frontdesk/devices",StringComparison.Ordinal))
				.Select(x => x.PathAndQuery).ToList();
			CollectionAssert.AreEqual(new[] { "/api/v1/frontdesk/devices?Offset=0&Limit=1000","/api/v1/frontdesk/devices?Offset=1000&Limit=1000",
				"/api/v1/frontdesk/devices?Offset=2000&Limit=1000" },listPaths);
			fakeApiServer.FrontDesk.IsPageShifted=true;
			frontDeskList=client.ApiFrontDesk.ListDevices();
			Assert.AreEqual(frontDeskList.Items.Select(x => x.DeviceNum).Distinct().Count(),frontDeskList.Items.Count,"An item seen twice is kept once.");
			for(int i=2500;i<10500;i++) {
				fakeApiServer.FrontDesk.AddDevice("Example tablet "+i);
			}
			fakeApiServer.FrontDesk.IsPageShifted=false;
			frontDeskList=client.ApiFrontDesk.ListDevices();
			Assert.IsTrue(frontDeskList.IsCut);
			Assert.AreEqual(ApiFrontDesk.MaxPages*ApiFrontDesk.PageLimit,frontDeskList.Items.Count);
		}

		[TestMethod]
		public void UpdateDevice_SendsOnlyTheChange_WithIfMatch_NullClearsTheClinic() {
			using FakeApiServer fakeApiServer=StartServer();
			FrontdeskDevice frontdeskDevice=fakeApiServer.FrontDesk.AddDevice("Front desk tablet",clinicNum:3);
			using Client client=new Client(fakeApiServer,AdminUserNum);
			client.ApiFrontDesk.GetDevice(frontdeskDevice.DeviceNum);
			FrontdeskDevice frontdeskDeviceSaved=client.ApiFrontDesk.UpdateDevice(frontdeskDevice.DeviceNum,"Waiting room tablet",null,false,null);
			Assert.AreEqual("Waiting room tablet",frontdeskDeviceSaved.Name);
			Assert.AreEqual("{\"Name\":\"Waiting room tablet\"}",fakeApiServer.FrontDesk.BodyDeviceLast);
			RecordedRequest recordedRequestPut=fakeApiServer.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("\"d1\"",recordedRequestPut.GetHeader("If-Match"));
			//The PUT's answer's ETag is kept: a second change needs no read.
			client.ApiFrontDesk.UpdateDevice(frontdeskDevice.DeviceNum,null,null,true,null);
			Assert.AreEqual("{\"ClinicNum\":null}",fakeApiServer.FrontDesk.BodyDeviceLast);
			Assert.IsNull(fakeApiServer.FrontDesk.GetDevice(frontdeskDevice.DeviceNum).ClinicNum);
			fakeApiServer.FrontDesk.ChangeDeviceElsewhere(frontdeskDevice.DeviceNum);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => client.ApiFrontDesk.UpdateDevice(frontdeskDevice.DeviceNum,"Another name",null,false,null));
			Assert.AreEqual("This device was changed on another computer. Close it and open it again to see the change.",
				FrontDeskMessages.Get(apiPreconditionFailedException,"device",fakeApiServer.Address));
			Assert.ThrowsExactly<ArgumentException>(() => client.ApiFrontDesk.UpdateDevice(frontdeskDevice.DeviceNum,null,null,false,null),
				"A change of nothing is not sent (minProperties 1).");
		}

		[TestMethod]
		public void NullFields_OnlyFieldsThatMayBeNull_NeverBothSetAndCleared() {
			using FakeApiServer fakeApiServer=StartServer();
			FrontdeskDevice frontdeskDevice=fakeApiServer.FrontDesk.AddDevice("Front desk tablet");
			using Client client=new Client(fakeApiServer,AdminUserNum);
			client.ApiFrontDesk.GetDevice(frontdeskDevice.DeviceNum);
			fakeApiServer.ClearRequests();
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "DeviceNum",frontdeskDevice.DeviceNum } };
			ApiCall apiCallName=new ApiCall(ApiOperations.UpdateFrontdeskDevice) { PathValues=dictPath,Body=new UpdateFrontdeskDeviceRequest(),
				NullFields=new[] { "Name" },IfMatch="\"d1\"" };
			ArgumentException argumentException=Assert.ThrowsExactly<ArgumentException>(() => client.ApiSession.Send<FrontdeskDevice>(apiCallName));
			StringAssert.Contains(argumentException.Message,"Name cannot be cleared");
			ApiCall apiCallBoth=new ApiCall(ApiOperations.UpdateFrontdeskDevice) { PathValues=dictPath,Body=new UpdateFrontdeskDeviceRequest { ClinicNum=4 },
				NullFields=new[] { "ClinicNum" },IfMatch="\"d1\"" };
			argumentException=Assert.ThrowsExactly<ArgumentException>(() => client.ApiSession.Send<FrontdeskDevice>(apiCallBoth));
			StringAssert.Contains(argumentException.Message,"both set and cleared");
			Assert.AreEqual(0,fakeApiServer.GetRequests().Count(x => x.PathAndQuery.StartsWith("/api/v1/frontdesk/",StringComparison.Ordinal)),"Refused unsent.");
			CollectionAssert.AreEqual(new[] { "ClinicNum" },ApiNullableFields.Get(typeof(UpdateFrontdeskDeviceRequest)).ToList());
			CollectionAssert.AreEqual(new[] { "DevicesActAsUserNum" },ApiNullableFields.Get(typeof(FrontdeskSettings)).ToList());
		}

		[TestMethod]
		public void RevokeAndUnlock_ForgetTheDevicesETag() {
			using FakeApiServer fakeApiServer=StartServer();
			FrontdeskDevice frontdeskDevice=fakeApiServer.FrontDesk.AddDevice("Chair 2 tablet",state:"Locked");
			using Client client=new Client(fakeApiServer,AdminUserNum);
			client.ApiFrontDesk.GetDevice(frontdeskDevice.DeviceNum);
			string resource=ApiFrontDesk.GetResourceDevice(frontdeskDevice.DeviceNum);
			Assert.AreNotEqual("",client.ApiETags.Get(resource));
			Assert.AreEqual("Active",client.ApiFrontDesk.UnlockDevice(frontdeskDevice.DeviceNum).State);
			Assert.AreEqual("",client.ApiETags.Get(resource));
			client.ApiFrontDesk.GetDevice(frontdeskDevice.DeviceNum);
			Assert.AreEqual("Revoked",client.ApiFrontDesk.RevokeDevice(frontdeskDevice.DeviceNum).State);
			Assert.AreEqual("",client.ApiETags.Get(resource));
			RecordedRequest recordedRequestRevoke=fakeApiServer.GetRequests().Last(x => x.PathAndQuery.EndsWith("/Revoke",StringComparison.Ordinal));
			Assert.AreNotEqual("",recordedRequestRevoke.GetHeader("Idempotency-Key"));
			Assert.AreEqual("",recordedRequestRevoke.Body);
		}

		[TestMethod]
		public void EnrollCode_CarriesTheDevicesValues_LifetimeFromTheAnswer() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,AdminUserNum);
			FrontDeskEnrollCode frontDeskEnrollCode=client.ApiFrontDesk.CreateEnrollCode("  Waiting room tablet ",null,new List<string> { "CheckIn" });
			Assert.AreEqual("EXMP-LCDE-2345",frontDeskEnrollCode.Code);
			Assert.IsTrue(frontDeskEnrollCode.Lifetime>TimeSpan.FromMinutes(9) && frontDeskEnrollCode.Lifetime<=TimeSpan.FromMinutes(10.1));
			Assert.AreEqual("in 10 minutes",frontDeskEnrollCode.GetLifetimeText());
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Last(x => x.PathAndQuery=="/api/v1/frontdesk/devices/EnrollCodes");
			Assert.AreEqual("{\"Name\":\"Waiting room tablet\",\"Roles\":[\"CheckIn\"]}",recordedRequest.Body,"No ClinicNum with clinics off.");
			Assert.IsFalse(client.ListLog.Any(x => x.Contains("EXMP")),"The code is in no log line.");
		}

		[TestMethod]
		public void Settings_UnknownFieldShownNeverSent_OnlyChangesSent_ETagOfTheAnswerKept() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,AdminUserNum);
			FrontdeskSettings frontdeskSettings=client.ApiFrontDesk.GetSettings();
			Assert.IsNotNull(frontdeskSettings.ExtensionData);
			Assert.IsTrue(frontdeskSettings.ExtensionData!.ContainsKey("FutureSetting"));
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.ForFrontDesk(frontdeskSettings);
			ApiSettingRow apiSettingRowFuture=apiSettingsEditor.GetRow("FutureSetting");
			Assert.IsTrue(apiSettingRowFuture.IsUnknown);
			Assert.IsTrue(apiSettingRowFuture.IsReadOnly);
			Assert.AreEqual("7",apiSettingRowFuture.ValueText);
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("FutureSetting","8"),"A field this build does not know is not changed.");
			Assert.AreEqual("",apiSettingsEditor.SetValue("StaffIdle","0:25:00"));
			Assert.AreEqual("",apiSettingsEditor.SetValue("DevicesActAsUserNum","2"));
			FrontdeskSettings frontdeskSettingsChanges=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out List<string> listNullFields);
			Assert.AreEqual(0,listNullFields.Count);
			FrontdeskSettings frontdeskSettingsSaved=client.ApiFrontDesk.UpdateSettings(frontdeskSettingsChanges,listNullFields);
			JsonObject jsonObjectSent=JsonNode.Parse(fakeApiServer.FrontDesk.BodySettingsLast)!.AsObject();
			CollectionAssert.AreEquivalent(new[] { "StaffIdle","DevicesActAsUserNum" },jsonObjectSent.Select(x => x.Key).ToList());
			Assert.AreEqual("00:25:00",jsonObjectSent["StaffIdle"]!.GetValue<string>());
			Assert.AreEqual(7,fakeApiServer.FrontDesk.GetSettings()["FutureSetting"]!.GetValue<int>(),"The unknown field is kept by the server.");
			RecordedRequest recordedRequestPut=fakeApiServer.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("\"s1\"",recordedRequestPut.GetHeader("If-Match"));
			//A second Save from the answer, with no reload: clears the user (an explicit null).
			apiSettingsEditor=ApiSettingsEditor.ForFrontDesk(frontdeskSettingsSaved);
			Assert.AreEqual("2",apiSettingsEditor.GetRow("DevicesActAsUserNum").ValueText);
			Assert.AreEqual("",apiSettingsEditor.SetValue("DevicesActAsUserNum",""));
			frontdeskSettingsChanges=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out listNullFields);
			CollectionAssert.AreEqual(new[] { "DevicesActAsUserNum" },listNullFields);
			client.ApiFrontDesk.UpdateSettings(frontdeskSettingsChanges,listNullFields);
			Assert.AreEqual("{\"DevicesActAsUserNum\":null}",fakeApiServer.FrontDesk.BodySettingsLast);
			Assert.IsNull(fakeApiServer.FrontDesk.GetSettings()["DevicesActAsUserNum"]);
			//Changed elsewhere: 412 and the settings' message.
			fakeApiServer.FrontDesk.ChangeSettingsElsewhere();
			apiSettingsEditor.SetValue("StaffIdle","0:30:00");
			frontdeskSettingsChanges=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out listNullFields);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => client.ApiFrontDesk.UpdateSettings(frontdeskSettingsChanges,listNullFields));
			StringAssert.StartsWith(FrontDeskMessages.Get(apiPreconditionFailedException,"settings",fakeApiServer.Address),
				"The front desk settings were changed on another computer.");
			//The rule between fields is the API's: 422 with its title.
			client.ApiFrontDesk.GetSettings();
			apiSettingsEditor=ApiSettingsEditor.ForFrontDesk(client.ApiFrontDesk.GetSettings());
			apiSettingsEditor.SetValue("PracticePinFailureAlert","400");
			frontdeskSettingsChanges=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out listNullFields);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => client.ApiFrontDesk.UpdateSettings(frontdeskSettingsChanges,listNullFields));
			Assert.AreEqual("The alert threshold cannot be above the cap.",FrontDeskMessages.Get(apiException,"settings",fakeApiServer.Address));
		}

		[TestMethod]
		public void Settings_ForbiddenWithoutSecurityAdmin_ReadAllowed() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,StaffUserNum);
			FrontdeskSettings frontdeskSettings=client.ApiFrontDesk.GetSettings();
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.ForFrontDesk(frontdeskSettings);
			apiSettingsEditor.SetValue("StaffIdle","0:10:00");
			FrontdeskSettings frontdeskSettingsChanges=apiSettingsEditor.GetChangesAs<FrontdeskSettings>(out List<string> listNullFields);
			ApiForbiddenException apiForbiddenException=Assert.ThrowsExactly<ApiForbiddenException>(
				() => client.ApiFrontDesk.UpdateSettings(frontdeskSettingsChanges,listNullFields));
			Assert.AreEqual("Not authorized for Security Admin.",FrontDeskMessages.Get(apiForbiddenException,"settings",fakeApiServer.Address));
			Assert.ThrowsExactly<ApiForbiddenException>(() => client.ApiFrontDesk.ListDevices());
			Assert.ThrowsExactly<ApiForbiddenException>(() => client.ApiFrontDesk.AssignPin(AdminUserNum));
		}

		[TestMethod]
		public void PinMe_NewPinShownOnce_KeptNowhere() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,StaffUserNum);
			Assert.IsFalse(client.ApiFrontDesk.GetPinMe().HasPin);
			FrontDeskNewPin frontDeskNewPin=client.ApiFrontDesk.AssignPinMe();
			string pin=frontDeskNewPin.Pin;
			Assert.AreEqual(fakeApiServer.FrontDesk.ListPinsMade.Single(),pin);
			Assert.AreEqual(6,pin.Length);
			Assert.AreEqual(pin.Substring(0,3)+" "+pin.Substring(3),frontDeskNewPin.GetPinGrouped());
			Assert.IsFalse(frontDeskNewPin.ToString().Contains(pin),"ToString never shows the PIN.");
			Assert.IsTrue(client.ApiFrontDesk.GetPinMe().HasPin);
			RecordedRequest recordedRequestNew=fakeApiServer.GetRequests().Single(x => x.PathAndQuery=="/api/v1/frontdesk/pins/Me/New");
			Assert.AreEqual("",recordedRequestNew.Body,"The program sends no PIN: the API makes it.");
			AssertPinKeptNowhere(client,pin);
			//A second new PIN replaces the first; the first was the program's to forget.
			FrontDeskNewPin frontDeskNewPinSecond=client.ApiFrontDesk.AssignPinMe();
			Assert.AreNotEqual(pin,frontDeskNewPinSecond.Pin);
			Assert.AreEqual(1,fakeApiServer.FrontDesk.GetPins().Count(x => x.UserNum==StaffUserNum && x.IsActive));
		}

		///<summary>The PIN is in no log line, no ETag, no request, and no field of the adapter, the session, the transport or the ETag store.</summary>
		private static void AssertPinKeptNowhere(Client client,string pin) {
			Assert.IsFalse(client.ListLog.Any(x => x.Contains(pin)),"No log line has the PIN.");
			Assert.AreEqual(0,client.ApiETags.Count,"An assign answer has no ETag, so nothing reaches ApiETags.");
			foreach(object instance in new object[] { client.ApiFrontDesk,client.ApiSession,client.ApiTransport,client.ApiETags }) {
				foreach(string text in GetStrings(instance,0)) {
					Assert.IsFalse(text.Contains(pin),instance.GetType().Name+" keeps the PIN.");
				}
			}
		}

		///<summary>Every string reachable from instance's fields (strings, collections of strings, dictionaries), a few levels deep.</summary>
		private static IEnumerable<string> GetStrings(object? instance,int depth) {
			if(instance==null || depth>3) {
				yield break;
			}
			if(instance is string text) {
				yield return text;
				yield break;
			}
			if(instance is System.Collections.IEnumerable enumerable && !(instance is System.Net.Http.HttpClient)) {
				foreach(object? item in enumerable) {
					foreach(string textItem in GetStrings(item,depth+1)) {
						yield return textItem;
					}
				}
				yield break;
			}
			Type type=instance.GetType();
			if(type.IsPrimitive || type.Namespace==null || !type.Namespace.StartsWith("OpenPmsDentalBusiness",StringComparison.Ordinal) && depth>0) {
				yield break;
			}
			foreach(FieldInfo fieldInfo in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)) {
				foreach(string textField in GetStrings(fieldInfo.GetValue(instance),depth+1)) {
					yield return textField;
				}
			}
		}

		[TestMethod]
		public void PinForAnotherUser_AdminOnly_StateFromTheActiveRecord() {
			using FakeApiServer fakeApiServer=StartServer();
			fakeApiServer.FrontDesk.AddPin(StaffUserNum,"Example Staff 2",isActive:false);
			fakeApiServer.FrontDesk.AddPin(StaffUserNum,"Example Staff 2");
			using Client client=new Client(fakeApiServer,AdminUserNum);
			List<FrontdeskPin> listPins=client.ApiFrontDesk.ListPins().Items;
			FrontdeskPin? frontdeskPin=ApiFrontDesk.FindActiveStaffPin(listPins,StaffUserNum);
			Assert.IsNotNull(frontdeskPin);
			Assert.IsTrue(frontdeskPin!.IsActive);
			Assert.IsNull(ApiFrontDesk.FindActiveStaffPin(listPins,3));
			FrontDeskNewPin frontDeskNewPin=client.ApiFrontDesk.AssignPin(StaffUserNum);
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single(x => x.Method=="POST" && x.PathAndQuery=="/api/v1/frontdesk/pins");
			Assert.AreEqual("{\"UserNum\":2}",recordedRequest.Body);
			AssertPinKeptNowhere(client,frontDeskNewPin.Pin);
			Assert.AreEqual(1,fakeApiServer.FrontDesk.GetPins().Count(x => x.UserNum==StaffUserNum && x.IsActive),"The old PIN is disabled.");
			FrontdeskPin frontdeskPinDisabled=client.ApiFrontDesk.DisablePin(fakeApiServer.FrontDesk.GetPins().Last().PinNum);
			Assert.IsFalse(frontdeskPinDisabled.IsActive);
		}

		[TestMethod]
		public void NewPin_AnswerLost_SentOnce_Message() {
			using FakeApiServer fakeApiServer=StartServer();
			using Client client=new Client(fakeApiServer,StaffUserNum);
			fakeApiServer.FrontDesk.IsNextAssignAnswerLost=true;
			ApiUnavailableException apiUnavailableException=Assert.ThrowsExactly<ApiUnavailableException>(() => client.ApiFrontDesk.AssignPinMe());
			Assert.AreEqual(1,fakeApiServer.FrontDesk.CountAssignRequests,"Not retried: the API keeps no answer to replay.");
			StringAssert.Contains(FrontDeskMessages.GetForNewPin(apiUnavailableException,fakeApiServer.Address),"did not answer");
			Assert.IsFalse(client.ListLog.Any(x => x.Contains(fakeApiServer.FrontDesk.ListPinsMade.Single())));
		}

		[TestMethod]
		public void NewPin_TooMany_429WithRetryAfter_InMinutes() {
			using FakeApiServer fakeApiServer=StartServer();
			fakeApiServer.FrontDesk.NewPinsPerHour=1;
			using Client client=new Client(fakeApiServer,StaffUserNum);
			client.ApiFrontDesk.AssignPinMe();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => client.ApiFrontDesk.AssignPinMe());
			Assert.AreEqual(429,apiException.Status);
			Assert.AreEqual(1200,apiException.RetryAfterSeconds);
			Assert.AreEqual("No more new PINs can be made for this person for now (the front desk setting New PINs per hour). Try again in 20 minutes.",
				FrontDeskMessages.GetForNewPin(apiException,fakeApiServer.Address));
		}

		[TestMethod]
		public void Messages_ForEachFailure() {
			string address="pms.example.com:8443";
			Assert.AreEqual("The OpenPMS API at pms.example.com:8443 is not answering; Front Desk Devices cannot be used until it is back.",
				FrontDeskMessages.Get(new ApiUnavailableException("listFrontdeskDevices","not answering"),address,address));
			Assert.AreEqual("This device is no longer there: it was removed on another computer. Click Refresh.",
				FrontDeskMessages.Get(new ApiException("getFrontdeskDevice",404,"not_found","","No such device."),"device",address));
			Assert.AreEqual("The OpenPMS API makes new PINs only for staff signed in to Open PMS.",
				FrontDeskMessages.Get(new ApiForbiddenException("assignFrontdeskPinMe","staff_required","","x"),"PIN",address));
			Assert.AreEqual("The OpenPMS API is busy. Try again later.",
				FrontDeskMessages.Get(new ApiException("listFrontdeskPins",429,"rate_limited","","Slow down."),"PIN",address));
			Assert.AreEqual(ApiSession.MessageEnded,
				FrontDeskMessages.Get(new ApiException("listFrontdeskPins",401,"session_ended","",ApiSession.MessageEnded),"PIN",address));
			Assert.AreEqual("in a minute",FrontDeskMessages.GetWait(1));
			Assert.AreEqual("in 2 minutes",FrontDeskMessages.GetWait(61));
			Assert.AreEqual("later",FrontDeskMessages.GetWait(null));
		}

		[TestMethod]
		public void PracticeTime_IanaNameFound_BadNamesRefused() {
			ApiPracticeTime apiPracticeTime=ApiPracticeTime.FromName("America/Los_Angeles");
			Assert.IsTrue(apiPracticeTime.IsPracticeZone);
			Assert.AreEqual("",apiPracticeTime.GetNote());
			Assert.AreEqual(TimeSpan.FromHours(-8),apiPracticeTime.TimeZone.GetUtcOffset(new DateTime(2026,1,15,12,0,0,DateTimeKind.Utc)));
			foreach(string name in new[] { "","Not/A_Zone","../../etc","America/Los Angeles",new string('a',65) }) {
				ApiPracticeTime apiPracticeTimeBad=ApiPracticeTime.FromName(name);
				Assert.IsFalse(apiPracticeTimeBad.IsPracticeZone,name);
				Assert.AreEqual("Times are in this computer's time zone.",apiPracticeTimeBad.GetNote());
			}
		}

		[TestMethod]
		public void FieldTable_MatchesTheSettingsType() {
			HashSet<string> hashSetJsonNames=new HashSet<string>(typeof(FrontdeskSettings).GetProperties()
				.Select(x => x.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name).Where(x => x!=null).Select(x => x!));
			CollectionAssert.AreEquivalent(hashSetJsonNames.ToList(),ApiSchemaFields.FrontdeskSettings.Select(x => x.Name).ToList());
			ApiField apiFieldLockout=ApiSchemaFields.FrontdeskSettings.Single(x => x.Name=="LockoutFailures");
			Assert.AreEqual("integer",apiFieldLockout.Type);
			Assert.AreEqual(1m,apiFieldLockout.Minimum);
			Assert.AreEqual("5",apiFieldLockout.DefaultJson);
			Assert.AreEqual("duration-hms",ApiSchemaFields.FrontdeskSettings.Single(x => x.Name=="StaffIdle").Format);
			Assert.IsTrue(ApiSchemaFields.FrontdeskSettings.Single(x => x.Name=="DevicesActAsUserNum").IsNullable);
			Assert.AreEqual("StaffIdle",ApiSchemaFields.FrontdeskSettings[0].Name,"In the schema's order.");
		}

		///<summary>The repository's root, found from the test's folder (the folder that holds tools/api-client).</summary>
		internal static string FindRoot() {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(Directory.Exists(Path.Combine(directoryInfo.FullName,"tools","api-client"))) {
					return directoryInfo.FullName;
				}
			}
			throw new AssertInconclusiveException("The repository's tools/api-client folder is not above the test's folder.");
		}

		[TestMethod]
		public void NothingShown_WithoutAnAddress() {
			Assert.IsNull(ApiConnection.GetAddress(),"The test host has no OpenPMS API address.");
			string source=File.ReadAllText(Path.Combine(FindRoot(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			int start=source.IndexOf("private void RefreshMenuFrontDesk()",StringComparison.Ordinal);
			Assert.IsTrue(start>0);
			string method=source.Substring(start,source.IndexOf("\t\t}",start,StringComparison.Ordinal)-start);
			StringAssert.Contains(method,"hasApi=OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null");
			StringAssert.Contains(method,"_menuItemFrontDeskPin.Available=hasApi && isSignedIn;");
			//UI-ORG-1 (ui-organization.md #4, U8): shown by the address; the click without Security Admin says so.
			StringAssert.Contains(method,"_menuItemFrontDeskDevices.Available=hasApi && isSignedIn;");
			string sourceLf=source.Replace("\r\n","\n");
			StringAssert.Contains(sourceLf,"RefreshMenuReports();\n\t\t\tRefreshMenuFrontDesk();","At start-up.");
			StringAssert.Contains(sourceLf,"RefreshMenuFrontDesk();//API-1: the signed-in user may differ.","At every sign-in.");
		}
	}
}
