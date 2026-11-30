// CRM-1: the CRM's logic without a window, a database or a server (docs/specs/crm.md, sections 11.1, 11.5, 11.6 and 11.7): the card's checks and
// update, the update's JSON, the refresh settings and the activity gate, the badge, what the user may do, the audio checks, the words people read.
// Synthetic data only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommLogicTests {
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));
		private static readonly DateOnly _today=new DateOnly(2026,11,29);

		[TestMethod]
		public void ContactEdit_TheSpecificationsChecks() {
			CommContact commContact=new CommContact { ContactNum=1,Phone="+15555550101",Stage="Lead",Category="Prospect" };
			CommContactEdit commContactEdit=CommContactEdit.From(commContact);
			Assert.AreEqual(0,commContactEdit.GetProblems(commContact,_now,_today).Count,"Nothing entered: nothing wrong.");
			commContactEdit.FName=new string('a',101);
			commContactEdit.Email="alex@example";
			commContactEdit.Birthdate=new DateOnly(1899,12,31);
			commContactEdit.State="wash";
			commContactEdit.Zip="1234";
			commContactEdit.FollowUpAt=_now.AddYears(3);
			Assert.AreEqual(6,commContactEdit.GetProblems(commContact,_now,_today).Count,string.Join(" | ",commContactEdit.GetProblems(commContact,_now,_today)));
			commContactEdit=CommContactEdit.From(commContact);
			commContactEdit.Email="alex.sample@example.com";
			commContactEdit.State="wa";//upper-cased when sent
			commContactEdit.Zip="98101-1234";
			commContactEdit.FollowUpAt=_now.AddDays(2);
			Assert.AreEqual(0,commContactEdit.GetProblems(commContact,_now,_today).Count);
			Assert.AreEqual("WA",commContactEdit.BuildUpdate(commContact).State);
		}

		[TestMethod]
		public void ContactEdit_AnOldFollowUpMayStay() {
			CommContact commContact=new CommContact { ContactNum=1,FollowUpAt=_now.AddDays(-5) };
			CommContactEdit commContactEdit=CommContactEdit.From(commContact);
			commContactEdit.City="Exampleville";
			Assert.AreEqual(0,commContactEdit.GetProblems(commContact,_now,_today).Count,"An unchanged follow-up in the past is not checked.");
			Assert.IsNull(commContactEdit.BuildUpdate(commContact).FollowUpAt,"And not sent.");
		}

		[TestMethod]
		public void ContactUpdate_Json_OnlySetAndCleared() {
			CommContactUpdate commContactUpdate=new CommContactUpdate { Email="sam.sample@example.com",Birthdate=new DateOnly(1990,4,2),
				FollowUpAt=new DateTimeOffset(2026,12,1,9,30,0,TimeSpan.FromHours(-8)) };
			commContactUpdate.Clear("AssignedUserNum");
			Assert.AreEqual(4,commContactUpdate.CountFieldsSent());
			string json=JsonSerializer.Serialize(commContactUpdate,ApiJson.Options);
			Assert.AreEqual("{\"Email\":\"sam.sample@example.com\",\"Birthdate\":\"1990-04-02\",\"AssignedUserNum\":null,"
				+"\"FollowUpAt\":\"2026-12-01T09:30:00-08:00\"}",json);
			Assert.ThrowsExactly<ArgumentException>(() => commContactUpdate.Clear("Phone"),"Phone is not a field updateCommContact changes.");
			Assert.AreEqual(0,new CommContactUpdate().CountFieldsSent());
		}

		[TestMethod]
		public void Availability_Decide() {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			Assert.AreEqual(CrmState.Off,CrmAvailability.Decide(false,true,systemCapabilities));
			Assert.AreEqual(CrmState.NoPermission,CrmAvailability.Decide(true,false,systemCapabilities));
			Assert.AreEqual(CrmState.Unavailable,CrmAvailability.Decide(true,true,null));
			Assert.AreEqual(CrmState.NotServed,CrmAvailability.Decide(true,true,systemCapabilities),"API-0's capabilities serve no comm operation.");
			SystemPart systemPart=new SystemPart { Name="comm",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/comm",Since="1.0",Operations=CrmAvailability.CoreOperationIds.ToList() });
			systemCapabilities.Parts.Add(systemPart);
			Assert.AreEqual(CrmState.Available,CrmAvailability.Decide(true,true,systemCapabilities));
			systemCapabilities.ApiVersion="2.0";
			Assert.AreEqual(CrmState.NotServed,CrmAvailability.Decide(true,true,systemCapabilities),"Another major version.");
		}

		[TestMethod]
		public void RefreshSetting_DefaultBoundsAndActivityGate() {
			Assert.AreEqual(60,CrmRefreshSetting.Parse(null),"No row: the default.");
			Assert.AreEqual(60,CrmRefreshSetting.Parse("soon"));
			Assert.AreEqual(15,CrmRefreshSetting.Parse("5"));
			Assert.AreEqual(3600,CrmRefreshSetting.Parse("99999"));
			Assert.AreEqual(90,CrmRefreshSetting.Parse(" 90 "));
			Assert.AreNotEqual("",CrmRefreshSetting.GetProblem(14));
			Assert.AreEqual("",CrmRefreshSetting.GetProblem(15));
			Assert.AreEqual(10,CrmRefreshSetting.ParseActiveMinutes(null));
			Assert.AreEqual(120,CrmRefreshSetting.ParseActiveMinutes("500"));
			//Review finding 1: no poll while the user is idle, so the session is not kept alive past the practice's log-off-after-inactivity.
			DateTime now=new DateTime(2026,11,29,10,0,0);
			Assert.IsTrue(CrmRefreshSetting.IsUserActive(now.AddMinutes(-9),now,10));
			Assert.IsFalse(CrmRefreshSetting.IsUserActive(now.AddMinutes(-11),now,10));
		}

		[TestMethod]
		public void RefreshState_BadgeAndFailures() {
			CrmRefreshState crmRefreshState=new CrmRefreshState();
			Assert.AreEqual("",crmRefreshState.GetBadgeText(),"Nothing before the first count.");
			Assert.IsTrue(crmRefreshState.Apply(new CountCommInboxResponse { Contacts=3,Items=4,NewestItemNum=12 },_now));
			Assert.AreEqual("3",crmRefreshState.GetBadgeText());
			Assert.IsFalse(crmRefreshState.Apply(new CountCommInboxResponse { Contacts=3,Items=4,NewestItemNum=12 },_now),"Unchanged.");
			Assert.IsTrue(crmRefreshState.Apply(new CountCommInboxResponse { Contacts=3,Items=5,NewestItemNum=13 },_now),"A newer item.");
			Assert.IsTrue(crmRefreshState.Fail(),"The first failure is logged.");
			Assert.IsFalse(crmRefreshState.Fail(),"The next are not.");
			crmRefreshState.Apply(new CountCommInboxResponse { Contacts=0,Items=0 },_now);
			Assert.AreEqual("",crmRefreshState.GetBadgeText(),"Nothing at 0.");
			Assert.IsTrue(crmRefreshState.Fail(),"A failure after a success is logged again.");
			crmRefreshState.Apply(new CountCommInboxResponse { Contacts=250,Items=300 },_now);
			Assert.AreEqual("99+",crmRefreshState.GetBadgeText());
		}

		[TestMethod]
		public void Permissions_HiddenWhereNotServedOrNotGranted() {
			HashSet<string> hashSetAll=new HashSet<string>(ApiOperations.All.Select(x => x.OperationId));
			HashSet<EnumPermType> hashSetGranted=new HashSet<EnumPermType> { EnumPermType.CommContacts };
			CrmPermissions crmPermissions=new CrmPermissions(hashSetAll,x => hashSetGranted.Contains(x));
			Assert.IsTrue(crmPermissions.CanMerge);
			Assert.IsFalse(crmPermissions.CanCreatePatient,"Patient Create.");
			Assert.IsFalse(crmPermissions.CanLinkPatient,"Patient Edit.");
			Assert.IsFalse(crmPermissions.CanPlayRecording,"Listen to Call Recordings.");
			Assert.IsTrue(crmPermissions.CanSeeVoicemail,"Voicemail needs no permission.");
			Assert.IsTrue(crmPermissions.CanEditNote(7,7),"One's own note.");
			Assert.IsFalse(crmPermissions.CanEditNote(9,7),"Another user's note needs Commlog Edit.");
			Assert.IsFalse(crmPermissions.CanEditSettings,"Setup.");
			hashSetGranted.UnionWith(new[] { EnumPermType.PatientCreate,EnumPermType.PatientEdit,EnumPermType.CallRecordingListen,EnumPermType.CommlogEdit });
			Assert.IsTrue(crmPermissions.CanCreatePatient && crmPermissions.CanLinkPatient && crmPermissions.CanPlayRecording && crmPermissions.CanEditNote(9,7));
			hashSetAll.Remove("mergeCommContacts");
			Assert.IsFalse(new CrmPermissions(hashSetAll,x => true).CanMerge,"Not served: hidden.");
		}

		[TestMethod]
		public void Audio_TypeAndSizeChecked_BytesFreedWhenStopped() {
			Assert.AreEqual(CommAudioKind.Wav,CommAudio.Check("audio/wav",FakeCommApi.MakeWav(),out _));
			Assert.AreEqual(CommAudioKind.Mp3,CommAudio.Check("audio/mpeg",new byte[] { 0xFF,0xFB,0x90,0x64 },out _));
			Assert.IsNull(CommAudio.Check("audio/wav",new byte[] { 1,2,3,4,5,6,7,8,9,10,11,12 },out string problemNotWav));
			StringAssert.Contains(problemNotWav,"not one");
			Assert.IsNull(CommAudio.Check("audio/ogg",new byte[] { 1 },out string problemType));
			StringAssert.Contains(problemType,"audio/ogg");
			Assert.IsNull(CommAudio.Check("audio/wav",new byte[CommAudio.MaxBytes+1],out string problemSize));
			Assert.AreEqual(CommAudio.MessageTooLong,problemSize);
			RecordingOutput recordingOutput=new RecordingOutput();
			using CommSoundPlayer commSoundPlayer=new CommSoundPlayer(recordingOutput);
			Assert.AreEqual("",commSoundPlayer.Play(new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav())));
			Assert.IsTrue(commSoundPlayer.IsPlaying);
			recordingOutput.ActionEnded!();
			Assert.IsFalse(commSoundPlayer.IsPlaying,"Freed at the natural end.");
			commSoundPlayer.Play(new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav()));
			commSoundPlayer.Stop();
			Assert.IsFalse(commSoundPlayer.IsPlaying);
			Assert.AreEqual(1,recordingOutput.CountStops);
		}

		private sealed class RecordingOutput:ICommSoundOutput {
			public Action? ActionEnded;
			public int CountStops;

			public string Play(byte[] bytes,CommAudioKind commAudioKind,Action actionEnded) {
				ActionEnded=actionEnded;
				return "";
			}

			public void Stop() {
				CountStops++;
			}
		}

		[TestMethod]
		public void Format_WordsPeopleRead() {
			Assert.AreEqual("(555) 555-0123",CommFormat.FormatPhone("+15555550123"));
			Assert.AreEqual("+445555550123",CommFormat.FormatPhone("+445555550123"),"Another country's number as the API gives it.");
			Assert.AreEqual(CommFormat.NoCallerId,CommFormat.FormatPhone(null));
			Assert.AreEqual("New patient",CommFormat.StageText("NewPatient"));
			Assert.AreEqual("SomethingNew",CommFormat.StageText("SomethingNew"),"An enum value added within v1 is shown as it is.");
			Assert.AreEqual("1:03:12",CommFormat.DurationText("01:03:12"));
			Assert.AreEqual("0:41",CommFormat.DurationText("00:00:41"));
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			Assert.AreEqual(new DateTime(2026,11,29,10,0,0),CommFormat.ToPractice(_now.ToUniversalTime(),timeZoneInfo),"The practice's wall-clock time.");
			Assert.AreEqual(_now,CommFormat.FromPractice(new DateTime(2026,11,29,10,0,0),timeZoneInfo));
			List<string> listLog=new List<string>();
			Assert.AreEqual(TimeZoneInfo.Local,CommFormat.ResolveTimeZone("Nowhere/Nothing",listLog.Add));
			Assert.AreEqual(1,listLog.Count,"An unknown zone is logged.");
		}

		[TestMethod]
		public void Timeline_ChangesWorded_NotesUnderTheirCall() {
			CommTimelineEntry commTimelineEntryCall=new CommTimelineEntry { Kind="Call",Resource="/comm/calls/1",DateTime=_now,Direction="Inbound",
				Summary="Missed call, 0:12",Notes=new List<CommNote> { new CommNote { NoteNum=4,AuthorUserNum=3,Body="Left a\nmessage.",DateTimeCreated=_now } } };
			CommTimelineEntry commTimelineEntryChange=new CommTimelineEntry { Kind="Change",Resource="/audit/2",DateTime=_now.AddMinutes(-5),
				Summary="Sorted as lead by a user",UserNum=3,Change=new CommTimelineChange { Action="Assigned",AssigneeUserNum=3 } };
			List<CommTimelineRow> listRows=CommTimelineRows.Build(new[] { commTimelineEntryCall,commTimelineEntryChange },TimeZoneInfo.Utc,
				x => x==3 ? "alex" : "");
			Assert.AreEqual(3,listRows.Count);
			Assert.AreEqual("In",listRows[0].InOut);
			Assert.IsTrue(listRows[1].IsNote);
			Assert.AreEqual("Left a message.",listRows[1].Text,"On one line.");
			Assert.AreEqual("Assigned to alex",listRows[2].Text);
			Assert.AreEqual("alex",listRows[2].By);
		}

		///<summary>The fields of crm.md 11.8, generated since API-PIN2 (openpms-api-mode.md 3.12), read from a server's answer that has them, and nothing
		///from one of an older specification that does not.</summary>
		[TestMethod]
		public void Extras_ReadWhenTheServerSendsThem() {
			string json="{\"ContactNum\":1,\"Phone\":\"+15555550101\",\"Category\":\"Prospect\",\"Stage\":\"Lead\",\"IsNoCallerId\":false,"
				+"\"DateTimeCreated\":\"2026-11-20T09:00:00-08:00\",\"Contacted\":{\"State\":\"Tried\",\"DateTime\":\"2026-11-28T15:30:00-08:00\"},"
				+"\"Booking\":{\"State\":\"Scheduled\",\"AptNum\":77,\"AptDateTime\":\"2026-12-03T09:00:00-08:00\"},\"ReferralSource\":\"Website\","
				+"\"IsReferralSourceListed\":false,\"ETag\":\"\\\"c1-v4\\\"\"}";
			CommContact commContact=JsonSerializer.Deserialize<CommContact>(json,ApiJson.Options)!;
			Assert.AreEqual("Tried",CommExtras.GetContacted(commContact)!.State);
			Assert.AreEqual(new DateTimeOffset(2026,12,3,9,0,0,TimeSpan.FromHours(-8)),CommExtras.GetBooking(commContact)!.DateTime);
			Assert.AreEqual("Website",CommExtras.GetFilterSource(commContact),"Offered in the source filter, listed or not.");
			Assert.AreEqual("Website",CommFormat.SourceText(commContact),"The Source column.");
			Assert.AreEqual("\"c1-v4\"",CommExtras.GetItemETag(commContact),"A list item's own ETag.");
			string jsonNoDate="{\"ContactNum\":3,\"Phone\":\"+15555550103\",\"Category\":\"Prospect\",\"Stage\":\"Lead\",\"IsNoCallerId\":false,"
				+"\"DateTimeCreated\":\"2026-11-20T09:00:00-08:00\",\"Contacted\":{\"State\":\"Tried\"}}";
			Assert.ThrowsExactly<JsonException>(() => JsonSerializer.Deserialize<CommContact>(jsonNoDate,ApiJson.Options),
				"Contacted without its required DateTime is refused as a whole (openpms-api-mode.md 3.12, item 5).");
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			StringAssert.StartsWith(CommExtras.BookingText(CommExtras.GetBooking(commContact),timeZoneInfo),"Scheduled, ");
			CommContact commContactPinned=JsonSerializer.Deserialize<CommContact>("{\"ContactNum\":2,\"Phone\":null,\"Category\":\"Unreviewed\","
				+"\"Stage\":\"New\",\"IsNoCallerId\":true,\"DateTimeCreated\":\"2026-11-20T09:00:00-08:00\"}",ApiJson.Options)!;
			Assert.IsNull(CommExtras.GetContacted(commContactPinned),"A server of the pinned specification: no column.");
			Assert.AreEqual("",CommExtras.GetFilterSource(commContactPinned));
			Assert.AreEqual("",CommExtras.GetItemETag(commContactPinned));
			CommCall commCall=JsonSerializer.Deserialize<CommCall>("{\"CallNum\":5,\"Direction\":\"Inbound\",\"State\":\"Ended\","
				+"\"DateTimeStart\":\"2026-11-29T09:00:00-08:00\",\"ContactName\":\"Alex Sample\"}",ApiJson.Options)!;
			Assert.AreEqual("Alex Sample",CommExtras.GetContactName(commCall));
		}

		[TestMethod]
		public void StatusBanner_StaleSourceSaysWhatMayBeMissing() {
			TimeZoneInfo timeZoneInfo=CommFormat.ResolveTimeZone("America/Los_Angeles",null);
			GetCommStatusResponse getCommStatusResponse=new GetCommStatusResponse { ServerDateTime=_now };
			getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="Texts",State="Disabled" });
			Assert.AreEqual("",CommFormat.StatusBannerText(getCommStatusResponse,timeZoneInfo),"A source turned off is no problem.");
			getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="CallHistory",State="Stale",DateTimeLastSuccess=_now.AddMinutes(-25) });
			string banner=CommFormat.StatusBannerText(getCommStatusResponse,timeZoneInfo);
			StringAssert.StartsWith(banner,"The phone system's call history has not been read since ");
			StringAssert.EndsWith(banner,"the inbox may be missing calls.");
		}

		[TestMethod]
		public void ForbiddenMessage_UsesDisplayNames() {
			string text=ApiTransportTestAccess.GetPermissionNames("CommContacts,CommlogEdit");
			Assert.IsFalse(text.Contains("CommContacts"),"Not the enum name: "+text);
			StringAssert.Contains(text,", ");
			Assert.AreEqual("SomeFuturePermission",ApiTransportTestAccess.GetPermissionNames("SomeFuturePermission"),"An unknown name is kept.");
		}
	}
}
