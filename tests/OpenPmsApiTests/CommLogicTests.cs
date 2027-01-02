// CRM-1: the CRM's logic without a window, a database or a server (docs/specs/crm.md, sections 11.1, 11.5, 11.6 and 11.7): the card's checks and
// update, the update's JSON, the refresh settings and the activity gate, the badge, what the user may do, the audio checks, the words people read.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
			Assert.AreEqual(CrmState.NoPermission,CrmAvailability.Decide(false,systemCapabilities));
			Assert.AreEqual(CrmState.Unavailable,CrmAvailability.Decide(true,null));
			Assert.AreEqual(CrmState.NotServed,CrmAvailability.Decide(true,systemCapabilities),"API-0's capabilities serve no comm operation.");
			SystemPart systemPart=new SystemPart { Name="comm",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/comm",Since="1.0",Operations=CrmAvailability.CoreOperationIds.ToList() });
			systemCapabilities.Parts.Add(systemPart);
			Assert.AreEqual(CrmState.Available,CrmAvailability.Decide(true,systemCapabilities));
			systemCapabilities.ApiVersion="2.0";
			Assert.AreEqual(CrmState.NotServed,CrmAvailability.Decide(true,systemCapabilities),"Another major version.");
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
			hashSetGranted.UnionWith(new[] { EnumPermType.PatientEdit,EnumPermType.CallRecordingListen,EnumPermType.CommlogEdit });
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
			//CRM-1b: Stop is enabled only while a sound plays; the player says when that changes.
			List<bool> listPlaying=new List<bool>();
			commSoundPlayer.PlayingChanged+=(sender,e) => listPlaying.Add(commSoundPlayer.IsPlaying);
			Assert.AreEqual("",commSoundPlayer.Play(new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav())));
			Assert.IsTrue(commSoundPlayer.IsPlaying);
			recordingOutput.ActionEnded!();
			Assert.IsFalse(commSoundPlayer.IsPlaying,"Freed at the natural end.");
			commSoundPlayer.Play(new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav()));
			commSoundPlayer.Stop();
			Assert.IsFalse(commSoundPlayer.IsPlaying);
			Assert.AreEqual(1,recordingOutput.CountStops);
			CollectionAssert.AreEqual(new[] { true,false,true,false },listPlaying,"Started, ended, started, stopped.");
			commSoundPlayer.Stop();
			Assert.AreEqual(4,listPlaying.Count,"Stop with nothing playing changes nothing.");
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

			public string Waits="";

			public void Pause() {
				Waits+="P";
			}

			public void Resume() {
				Waits+="R";
			}

			public TimeSpan Position { get; set; }
			public TimeSpan Length => TimeSpan.FromSeconds(65);
		}

		///<summary>PARITY-WEB: what was missed is heard again without all that came before.</summary>
		[TestMethod]
		public void Player_WaitsAndGoesOn_AndGoesToAPlace() {
			RecordingOutput recordingOutput=new RecordingOutput();
			using CommSoundPlayer commSoundPlayer=new CommSoundPlayer(recordingOutput);
			commSoundPlayer.TogglePause();
			commSoundPlayer.Position=TimeSpan.FromSeconds(5);
			Assert.AreEqual((false,"",TimeSpan.Zero),(commSoundPlayer.IsPaused,recordingOutput.Waits,recordingOutput.Position),"nothing plays");
			ApiMedia apiMedia=new ApiMedia(200,"audio/wav",FakeCommApi.MakeWav());
			Assert.AreEqual("",commSoundPlayer.Play(apiMedia));
			commSoundPlayer.TogglePause();
			Assert.IsTrue(commSoundPlayer.IsPaused && commSoundPlayer.IsPlaying,"it waits, and Stop is still there for it");
			commSoundPlayer.Position=TimeSpan.FromSeconds(12);
			Assert.AreEqual("0:12 / 1:05",CommSoundPlayer.GetPlaceText(commSoundPlayer.Position,commSoundPlayer.Length));
			commSoundPlayer.Position=TimeSpan.FromSeconds(90);
			Assert.AreEqual(TimeSpan.FromSeconds(65),commSoundPlayer.Position);
			commSoundPlayer.Position=TimeSpan.FromSeconds(-3);
			Assert.AreEqual(TimeSpan.Zero,commSoundPlayer.Position);
			commSoundPlayer.TogglePause();
			Assert.AreEqual("PR",recordingOutput.Waits);
			commSoundPlayer.TogglePause();
			commSoundPlayer.Play(apiMedia);
			Assert.IsFalse(commSoundPlayer.IsPaused,"another one begins, and doesn't wait");
			recordingOutput.ActionEnded!();
			Assert.AreEqual((false,TimeSpan.Zero),(commSoundPlayer.IsPlaying,commSoundPlayer.Length));
		}

		[TestMethod]
		public void Format_WordsPeopleRead() {
			Assert.AreEqual("(555) 555-0123",CommFormat.FormatPhone("+15555550123"));
			Assert.AreEqual("+445555550123",CommFormat.FormatPhone("+445555550123"),"Another country's number as the API gives it.");
			Assert.AreEqual(CommFormat.NoCallerId,CommFormat.FormatPhone(null));
			Assert.AreEqual("Patient (new patient)",CommFormat.StageText("NewPatient"));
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
			Assert.AreEqual("Call in",listRows[0].What,"CRM-1b's What: the kind and its direction.");
			Assert.IsTrue(listRows[1].IsNote);
			Assert.AreEqual("Left a message.",listRows[1].NoteText,"On one line, spanning the list under its header.");
			StringAssert.StartsWith(listRows[1].Text,"alex, ");
			Assert.AreEqual("",listRows[2].What,"A change has no What.");
			Assert.AreEqual("Assigned to alex",listRows[2].Text);
			Assert.AreEqual("alex",listRows[2].By);
		}

		#region CRM-1b (crm.md 12.7 and 12.12)
		private static readonly TimeZoneInfo _timeZoneInfoPractice=CommFormat.ResolveTimeZone("America/Los_Angeles",null);

		private static CommContact Contact(string stage,string? linkedHow=null,long? patNum=null,bool isNoCallerId=false) {
			return new CommContact { ContactNum=1,Phone=isNoCallerId ? null : "+15555550101",Stage=stage,LinkedHow=linkedHow,PatNum=patNum,
				IsNoCallerId=isNoCallerId,FName=isNoCallerId ? null : "Alex",LName=isNoCallerId ? null : "Sample",DisplayName="Alex Sample" };
		}

		[TestMethod]
		public void ContactQuery_EachTab_AllWithStatus_FactsAndSourceOnlyWhenServed_Invariant() {
			CrmContactFilters crmContactFilters=new CrmContactFilters { Search=" Sample ",Status="Spam",AssignedUserNum=0,Reached="Tried",Booked="None",
				Source="",IsFollowUpDue=true,Sort="Source" };
			Assert.AreEqual("Lead",CrmContactQuery.Build(CrmContactTab.Lead,crmContactFilters,0,true,true).Stage,"A status tab fixes its stage.");
			Assert.AreEqual("Patient",CrmContactQuery.Build(CrmContactTab.Patient,crmContactFilters,0,true,true).Stage,"New and existing patients.");
			Assert.AreEqual("Lost",CrmContactQuery.Build(CrmContactTab.Lost,crmContactFilters,0,true,true).Stage);
			CommContactQuery commContactQuery=CrmContactQuery.Build(CrmContactTab.All,crmContactFilters,200,true,true);
			Assert.AreEqual("Spam",commContactQuery.Stage,"All: the Status filter.");
			Assert.AreEqual("Sample",commContactQuery.Q);
			Assert.AreEqual(0L,commContactQuery.AssignedUserNum);
			Assert.AreEqual("Tried",commContactQuery.Contacted);
			Assert.AreEqual("None",commContactQuery.Booking);
			Assert.AreEqual("",commContactQuery.ReferralSource,"Not known: sent empty.");
			Assert.AreEqual("Source",commContactQuery.Sort);
			Assert.AreEqual(200,commContactQuery.Offset);
			commContactQuery=CrmContactQuery.Build(CrmContactTab.All,crmContactFilters,0,false,false);
			Assert.IsNull(commContactQuery.Contacted,"Not served: not sent.");
			Assert.IsNull(commContactQuery.Booking);
			Assert.IsNull(commContactQuery.ReferralSource);
			Assert.AreEqual("Heard",commContactQuery.Sort,"No source sort without the server's.");
			Assert.AreEqual(5,CrmContactQuery.SortChoices(false).Count);
			Assert.AreEqual("How they heard of us",CrmContactQuery.SortChoices(true).Last().Text);
			Assert.AreEqual(CrmContactQuery.MessageSearchDigits,CrmContactQuery.GetProblem(new CrmContactFilters { Search="55" }));
			Assert.AreEqual("",CrmContactQuery.GetProblem(new CrmContactFilters { Search="Al" }),"A short name is fine.");
			Assert.AreEqual("+15555550123",CrmContactQuery.GetWholeNumber("(555) 555-0123"));
			Assert.AreEqual("+15555550123",CrmContactQuery.GetWholeNumber("1 555 555 0123"));
			Assert.AreEqual("",CrmContactQuery.GetWholeNumber("555-0123"));
			Assert.AreEqual("Not going ahead",CrmContactQuery.TabText(CrmContactTab.Lost));
			Assert.IsTrue(crmContactFilters.IsFiltered);
			crmContactFilters.Clear();
			Assert.IsFalse(crmContactFilters.IsFiltered,"Choosing a tab clears the filters.");
		}

		[TestMethod]
		public void EmptyStates_SearchAllAndAddANumber() {
			CrmEmpty crmEmpty=CrmEmptyState.ForContacts(CrmContactTab.All,new CrmContactFilters());
			Assert.AreEqual("No contacts yet.",crmEmpty.Title);
			Assert.AreEqual("Calls and texts from new numbers will show up here.",crmEmpty.Detail);
			Assert.AreEqual("Nobody here yet.",CrmEmptyState.ForContacts(CrmContactTab.Spam,new CrmContactFilters()).Title);
			crmEmpty=CrmEmptyState.ForContacts(CrmContactTab.Lead,new CrmContactFilters { Search="(555) 555-0123" });
			Assert.AreEqual("No contacts match.",crmEmpty.Title);
			Assert.IsTrue(crmEmpty.IsSearchAllShown,"A status tab offers the same search on All.");
			Assert.AreEqual("Add (555) 555-0123",crmEmpty.AddNumberText);
			crmEmpty=CrmEmptyState.ForContacts(CrmContactTab.All,new CrmContactFilters { Search="(555) 555-0123",IsFollowUpDue=true });
			Assert.IsFalse(crmEmpty.IsSearchAllShown,"Already All.");
			Assert.AreEqual("",crmEmpty.AddNumberPhone,"Something else is filtered too.");
			Assert.AreEqual("",CrmEmptyState.ForContacts(CrmContactTab.All,new CrmContactFilters { Search="Sample" }).AddNumberPhone,"Not a number.");
			Assert.AreEqual("All caught up.",CrmEmptyState.NeedsAttention().Title);
			Assert.AreEqual("Nothing closed in the last 4 days.",CrmEmptyState.RecentlyClosed(4).Title);
			Assert.AreEqual("Nothing closed in the last 1 day.",CrmEmptyState.RecentlyClosed(1).Title);
			Assert.AreEqual("No calls, texts or notes yet.",CrmEmptyState.History().Title);
		}

		[TestMethod]
		public void StatusRow_ButtonsPushedPresses_NoCallerId_NotGoingAheadNeedsAReason() {
			CommContact commContact=Contact("Lead");
			Assert.AreEqual(7,CrmStatusRow.Buttons(commContact).Count);
			Assert.AreEqual(CrmStatusButton.Lead,CrmStatusRow.Pushed("Lead"));
			Assert.AreEqual(CrmStatusButton.Patient,CrmStatusRow.Pushed("NewPatient"));
			Assert.AreEqual(CrmStatusButton.Patient,CrmStatusRow.Pushed("ExistingPatient"));
			Assert.AreEqual(CrmStatusButton.NotGoingAhead,CrmStatusRow.Pushed("Lost"));
			Assert.IsNull(CrmStatusRow.Pushed("SomethingNew"));
			CrmStatusPress crmStatusPress=CrmStatusRow.Press(CrmStatusButton.Lead,commContact,null);
			Assert.AreEqual("Lead",crmStatusPress.Stage,"The pushed one pressed again is sent again (the API closes what was reopened since).");
			Assert.AreEqual("",crmStatusPress.Problem);
			Assert.AreEqual("Patient",CrmStatusRow.Press(CrmStatusButton.Patient,commContact,null).Stage,"Classify's own word.");
			Assert.AreEqual(CrmStatusRow.MessagePickWhy,CrmStatusRow.Press(CrmStatusButton.NotGoingAhead,commContact,null).Problem);
			crmStatusPress=CrmStatusRow.Press(CrmStatusButton.NotGoingAhead,commContact,"Cost");
			Assert.AreEqual("Lost",crmStatusPress.Stage);
			Assert.AreEqual("Cost",crmStatusPress.LostReason);
			Assert.IsFalse(crmStatusPress.IsCorrection);
			Assert.IsNull(CrmStatusRow.PickReason(commContact,"Cost"),"Picked while not Not going ahead: only remembered.");
			CommContact commContactLost=Contact("Lost");
			commContactLost.LostReason="Cost";
			Assert.AreEqual("TooFar",CrmStatusRow.PickReason(commContactLost,"TooFar")!.LostReason,"A new reason while pushed is applied.");
			Assert.IsNull(CrmStatusRow.PickReason(commContactLost,"Cost"));
			Assert.AreEqual("Cost",CrmStatusRow.Press(CrmStatusButton.NotGoingAhead,commContactLost,null).LostReason,"The reason it has.");
			Assert.AreEqual("Why: Cost",CrmStatusRow.ButtonText(CrmStatusButton.WhyNotGoingAhead,"Cost"));
			CommContact commContactNoCallerId=Contact("New",isNoCallerId:true);
			CollectionAssert.AreEqual(new[] { CrmStatusButton.New,CrmStatusButton.Spam,CrmStatusButton.Business },
				CrmStatusRow.Buttons(commContactNoCallerId).ToArray());
			Assert.AreNotEqual("",CrmStatusRow.Press(CrmStatusButton.Lead,commContactNoCallerId,null).Problem,"Not offered: refused.");
			Assert.AreEqual("Spam",CrmStatusRow.Press(CrmStatusButton.Spam,commContactNoCallerId,null).Stage);
			Assert.IsTrue(CrmStatusRow.CanAddToOpenPms(Contact("Lead")));
			Assert.IsTrue(CrmStatusRow.CanAddToOpenPms(Contact("New")));
			Assert.IsFalse(CrmStatusRow.CanAddToOpenPms(Contact("Spam")),"New and Lead only, as on the website.");
			Assert.IsFalse(CrmStatusRow.CanAddToOpenPms(commContactNoCallerId));
			Assert.AreEqual("Not going ahead (Cost)",CommFormat.StatusText(commContactLost));
			StringAssert.StartsWith(CommFormat.StatusMeaning("Lost"),"Not going ahead: ");
		}

		[TestMethod]
		public void StatusRow_PatientLineAndCorrections_EachLinkedKind() {
			Assert.AreEqual("",CrmStatusRow.PatientLine(Contact("Lead")));
			Assert.AreEqual("New patient: booked on Patient #1234 (found automatically).",CrmStatusRow.PatientLine(Contact("NewPatient","AutoBooked",1234)));
			Assert.AreEqual("New patient: on Patient #1234.",CrmStatusRow.PatientLine(Contact("NewPatient","Created",1234)));
			Assert.AreEqual("New patient (no chart linked yet).",CrmStatusRow.PatientLine(Contact("NewPatient")));
			Assert.AreEqual("Already a patient: this number is on Patient #77 (found automatically).",
				CrmStatusRow.PatientLine(Contact("ExistingPatient","AutoMatched",77)));
			Assert.AreEqual("Already a patient: Patient #77.",CrmStatusRow.PatientLine(Contact("ExistingPatient","Linked",77)));
			Assert.AreEqual("Already a patient.",CrmStatusRow.PatientLine(Contact("ExistingPatient")));
			List<CrmCorrection> listCorrections=CrmStatusRow.Corrections(Contact("NewPatient","Created",1234));
			Assert.AreEqual("It was already a patient",listCorrections.Single().Text);
			Assert.AreEqual("ExistingPatient",listCorrections.Single().Stage);
			listCorrections=CrmStatusRow.Corrections(Contact("ExistingPatient","AutoMatched",77));
			CollectionAssert.AreEqual(new[] { "NewPatient","Lead" },listCorrections.Select(x => x.Stage).ToArray());
			Assert.AreEqual("Someone new calling from that number? Make them a Lead",listCorrections[1].Text,"An automatic match the Lead lets go.");
			Assert.AreEqual("Not a patient after all? Make them a Lead",CrmStatusRow.Corrections(Contact("ExistingPatient","Linked",77))[1].Text);
			CrmStatusPress crmStatusPress=CrmStatusRow.Correct(listCorrections[0]);
			Assert.IsTrue(crmStatusPress.IsCorrection,"A correction is classified with IsCorrection.");
			Assert.AreEqual("NewPatient",crmStatusPress.Stage);
			Assert.AreEqual("Patient #1234, created from the CRM",CrmStatusRow.ChartLine(Contact("NewPatient","Created",1234)));
			Assert.AreEqual("Patient #77, found by the number",CrmStatusRow.ChartLine(Contact("ExistingPatient","AutoMatched",77)));
			//NAMES-2: the patient's name as the OpenPMS API gives it, its number kept.
			CommContact commContactNamed=Contact("ExistingPatient","Linked",77);
			commContactNamed.PatientName="Sampleton, Alex";
			Assert.AreEqual("Sampleton, Alex, Patient #77, linked by staff",CrmStatusRow.ChartLine(commContactNamed));
			Assert.AreEqual("Already a patient: Sampleton, Alex, Patient #77.",CrmStatusRow.PatientLine(commContactNamed));
			Assert.AreEqual("",CrmStatusRow.ChartLine(Contact("Lead")));
		}

		private static CommInboxRow InboxRow(CommContact commContact,params string[] arrayReasons) {
			return new CommInboxRow { Contact=commContact,DateTimeWaitingSince=_now.AddMinutes(-20),
				Items=arrayReasons.Select((x,i) => new CommInboxItem { InboxItemNum=i+1,ContactNum=commContact.ContactNum,Reason=x,IsOpen=true,
				DateTimeOpened=_now,DateTimeLastEvent=_now }).ToList() };
		}

		[TestMethod]
		public void InboxStrip_EachReasonMix_AddNoteForACallNoteOnlyRow_NotAFitHiddenForNoCallerId() {
			CrmPermissions crmPermissions=new CrmPermissions(ApiOperations.All.Select(x => x.OperationId),x => true);
			CrmInboxStrip crmInboxStrip=CrmInboxStrip.For(null,crmPermissions,true);
			Assert.IsTrue(crmInboxStrip.IsStatusShown && crmInboxStrip.IsHandleShown && crmInboxStrip.IsNotAFitShown,"All there with nothing selected.");
			Assert.IsFalse(crmInboxStrip.IsOpenEnabled || crmInboxStrip.IsHandleEnabled || crmInboxStrip.IsLeadEnabled);
			crmInboxStrip=CrmInboxStrip.For(InboxRow(Contact("Lead"),"MissedCall","CallNote"),crmPermissions,true);
			Assert.AreEqual(CrmInboxStrip.TextMarkHandled,crmInboxStrip.HandleText);
			Assert.AreEqual("Lead",crmInboxStrip.Pushed);
			Assert.IsTrue(crmInboxStrip.IsHandleEnabled && crmInboxStrip.IsOpenEnabled && crmInboxStrip.IsNotAFitEnabled);
			crmInboxStrip=CrmInboxStrip.For(InboxRow(Contact("ExistingPatient"),"CallNote"),crmPermissions,true);
			Assert.AreEqual(CrmInboxStrip.TextAddNote,crmInboxStrip.HandleText,"Waiting only for a call's note.");
			Assert.AreEqual("Patient",crmInboxStrip.Pushed);
			crmInboxStrip=CrmInboxStrip.For(InboxRow(Contact("New",isNoCallerId:true),"MissedCall"),crmPermissions,true);
			Assert.IsFalse(crmInboxStrip.IsNotAFitShown,"Not for the contact for callers with no caller ID.");
			Assert.IsFalse(crmInboxStrip.IsLeadEnabled || crmInboxStrip.IsPatientEnabled,"Only New, Spam or Business.");
			Assert.IsTrue(crmInboxStrip.IsSpamEnabled);
			Assert.IsNull(crmInboxStrip.Pushed,"New has no button in the strip.");
			crmInboxStrip=CrmInboxStrip.For(InboxRow(Contact("Lead"),"MissedCall"),crmPermissions,false);
			Assert.IsFalse(crmInboxStrip.IsHandleEnabled || crmInboxStrip.IsLeadEnabled,"Writes disabled while the API is not answering.");
			Assert.IsTrue(crmInboxStrip.IsOpenEnabled);
			CrmPermissions crmPermissionsNone=new CrmPermissions(CrmAvailability.CoreOperationIds,x => true);
			crmInboxStrip=CrmInboxStrip.For(InboxRow(Contact("Lead"),"MissedCall"),crmPermissionsNone,true);
			Assert.IsFalse(crmInboxStrip.IsStatusShown || crmInboxStrip.IsHandleShown || crmInboxStrip.IsNotAFitShown,"Not served: hidden.");
		}

		private sealed class FixedTimeProvider:TimeProvider {
			private readonly DateTimeOffset _dateTimeOffset;

			public FixedTimeProvider(DateTimeOffset dateTimeOffset) {
				_dateTimeOffset=dateTimeOffset;
			}

			public override DateTimeOffset GetUtcNow() {
				return _dateTimeOffset.ToUniversalTime();
			}
		}

		[TestMethod]
		public void InboxAge_WordsAndColourAtEachThreshold_ServerClockAhead() {
			CrmInboxAge crmInboxAge=new CrmInboxAge(new FixedTimeProvider(_now),TimeSpan.Zero,15,60);
			Assert.AreEqual("just now",crmInboxAge.WaitingText(_now.AddSeconds(-30)));
			Assert.AreEqual(CrmWaitLevel.None,crmInboxAge.Level(_now.AddMinutes(-14)));
			Assert.AreEqual("14 min",crmInboxAge.WaitingText(_now.AddMinutes(-14)));
			Assert.AreEqual(CrmWaitLevel.Amber,crmInboxAge.Level(_now.AddMinutes(-15)),"Amber from the first threshold.");
			Assert.AreEqual(CrmWaitLevel.Amber,crmInboxAge.Level(_now.AddMinutes(-59)));
			Assert.AreEqual(CrmWaitLevel.Red,crmInboxAge.Level(_now.AddMinutes(-60)),"Red from the second.");
			Assert.AreEqual("3 h 5 min, Overdue",crmInboxAge.WaitingText(_now.AddMinutes(-185)));
			Assert.AreEqual("3 h, Overdue",crmInboxAge.WaitingText(_now.AddHours(-3)));
			Assert.AreEqual("2 days, Overdue",crmInboxAge.WaitingText(_now.AddDays(-2).AddHours(-1)));
			Assert.AreEqual("1 day",CrmInboxAge.DurationWords(TimeSpan.FromHours(25)));
			CrmInboxAge crmInboxAgeNoSetting=new CrmInboxAge(new FixedTimeProvider(_now),TimeSpan.Zero,null,null);
			Assert.AreEqual(CrmWaitLevel.None,crmInboxAgeNoSetting.Level(_now.AddDays(-3)),"No colour without the API's setting (no copy kept).");
			//The server's clock 10 minutes ahead of the workstation's: the wait is the server's.
			CrmInboxAge crmInboxAgeAhead=new CrmInboxAge(new FixedTimeProvider(_now),TimeSpan.FromMinutes(10),15,60);
			Assert.AreEqual(CrmWaitLevel.Amber,crmInboxAgeAhead.Level(_now.AddMinutes(-6)));
		}

		[TestMethod]
		public void ClosedWords_EachResolution_PerItemRowsNewestFirst() {
			CommInboxItem Item(string reason,string resolution,long? byUserNum,string? closedBy=null,string? note=null) {
				return new CommInboxItem { InboxItemNum=1,ContactNum=1,Reason=reason,IsOpen=false,Resolution=resolution,ResolvedByUserNum=byUserNum,
					ClosedByResource=closedBy,ResolutionNote=note,DateTimeOpened=_now.AddHours(-3),DateTimeLastEvent=_now.AddHours(-3),
					DateTimeResolved=_now.AddHours(-1) };
			}
			TimeZoneInfo timeZoneInfo=_timeZoneInfoPractice;
			CommContact commContactLead=Contact("Lead");
			CommCall commCall=new CommCall { CallNum=42,Direction="Outbound",State="Ended",Outcome="OutboundUnanswered",Extension="104",Duration="00:00:31",
				DateTimeStart=_now.AddHours(-1) };
			Assert.AreEqual("Closed automatically: staff called back at "+CommFormat.TimeText(_now.AddHours(-1),timeZoneInfo)+" (ext. 104, no answer, 0:31)",
				CrmClosedWords.How(Item("MissedCall","Responded",null,"/comm/calls/42"),commContactLead,commCall,timeZoneInfo));
			Assert.AreEqual(42L,CrmClosedWords.GetClosingCallNum(Item("MissedCall","Responded",null,"/comm/calls/42")));
			Assert.IsNull(CrmClosedWords.GetClosingCallNum(Item("MissedCall","Responded",null,"/comm/texts/8")));
			StringAssert.StartsWith(CrmClosedWords.How(Item("InboundText","Responded",null,"/comm/texts/8"),commContactLead,null,timeZoneInfo),
				"Closed automatically: staff texted them at ");
			Assert.AreEqual("Closed automatically: booked",CrmClosedWords.How(Item("MissedCall","Booked",null),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Closed automatically: found to be a patient",CrmClosedWords.How(Item("MissedCall","NotALead",null),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Sorted as patient (already a patient)",CrmClosedWords.How(Item("MissedCall","NotALead",3),Contact("ExistingPatient"),null,timeZoneInfo));
			Assert.AreEqual("Sorted as business",CrmClosedWords.How(Item("MissedCall","NotALead",3),Contact("Business"),null,timeZoneInfo));
			CommContact commContactLost=Contact("Lost");
			commContactLost.LostReason="TooFar";
			Assert.AreEqual("Not going ahead: Too far away",CrmClosedWords.How(Item("MissedCall","NotALead",3),commContactLost,null,timeZoneInfo));
			Assert.AreEqual("Sorted as lead",CrmClosedWords.How(Item("NewNumber","Handled",3),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Marked handled",CrmClosedWords.How(Item("MissedCall","Handled",3,null,"Left VM"),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Marked spam",CrmClosedWords.How(Item("MissedCall","MarkedSpam",3),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Follow-up date changed",CrmClosedWords.How(Item("FollowUpDue","FollowUpChanged",3),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Note written",CrmClosedWords.How(Item("CallNote","Noted",3),commContactLead,null,timeZoneInfo));
			Assert.AreEqual("Fax filed",CrmClosedWords.How(Item("IncomingFax","Filed",3),commContactLead,null,timeZoneInfo));
			CommInboxRow commInboxRow=new CommInboxRow { Contact=commContactLead,Items=new List<CommInboxItem> {
				new CommInboxItem { InboxItemNum=5,ContactNum=1,Reason="MissedCall",IsOpen=false,Resolution="Handled",ResolvedByUserNum=3,ResolutionNote="Left VM",
					DateTimeResolved=_now.AddHours(-2) },
				new CommInboxItem { InboxItemNum=6,ContactNum=1,Reason="Voicemail",IsOpen=false,Resolution="Responded",ClosedByResource="/comm/calls/42",
					DateTimeResolved=_now.AddHours(-1) },
				new CommInboxItem { InboxItemNum=7,ContactNum=1,Reason="InboundText",IsOpen=true } } };
			List<CrmClosedRow> listRows=CrmClosedWords.Build(new[] { commInboxRow },timeZoneInfo,x => x==3 ? "alex" : "",
				new Dictionary<long,CommCall> { { 42,commCall } });
			Assert.AreEqual(2,listRows.Count,"One row per closed item.");
			Assert.AreEqual(6L,listRows[0].Item.InboxItemNum,"Newest first.");
			Assert.AreEqual("",listRows[0].By,"Closed on its own.");
			StringAssert.Contains(listRows[0].How,"(ext. 104, no answer, 0:31)");
			Assert.AreEqual("alex",listRows[1].By);
			Assert.AreEqual("Left VM",listRows[1].Note);
			Assert.AreEqual("Missed call",listRows[1].Was);
		}

		[TestMethod]
		public void LiveCalls_BandRows_StaleOff_CallBar() {
			CommLiveCallList commLiveCallList=new CommLiveCallList { IsEnabled=true,ServerDateTime=_now,Items=new List<CommLiveCall> {
				new CommLiveCall { CallNum=1,ContactNum=1,ContactName="Alex Sample",Phone="+15555550101",State="Answered",DateTimeStart=_now.AddSeconds(-151) },
				new CommLiveCall { CallNum=2,Phone="+15555550111",CallerName="SAM EXAMPLE",State="Ringing",DateTimeStart=_now.AddSeconds(-5) } } };
			Assert.AreEqual(CrmLiveBandMode.Rows,CrmLiveCalls.Mode(commLiveCallList));
			List<CrmLiveRow> listRows=CrmLiveCalls.Rows(commLiveCallList);
			Assert.AreEqual("Alex Sample",listRows[0].Caller);
			Assert.AreEqual("Answered",listRows[0].State);
			Assert.AreEqual("2:31",listRows[0].Time);
			Assert.IsTrue(listRows[0].IsKnownContact,"Open.");
			Assert.AreEqual("(555) 555-0111",listRows[1].Caller);
			Assert.AreEqual("SAM EXAMPLE",listRows[1].CallerId,"The name the phone company sends has a column of its own.");
			Assert.AreEqual("",listRows[0].CallerId);
			Assert.AreEqual("Not answered yet",listRows[1].State);
			Assert.IsFalse(listRows[1].IsKnownContact,"Add and open.");
			Assert.AreEqual("1:02:03",CrmLiveCalls.ElapsedText(_now.AddSeconds(-3723),_now));
			Assert.AreEqual(CrmLiveBandMode.Stale,CrmLiveCalls.Mode(new CommLiveCallList { IsEnabled=true,IsStale=true }));
			Assert.AreEqual(CrmLiveBandMode.Hidden,CrmLiveCalls.Mode(new CommLiveCallList { IsEnabled=false }),"Live calls off: nothing.");
			Assert.AreEqual(CrmLiveBandMode.Hidden,CrmLiveCalls.Mode(new CommLiveCallList { IsEnabled=true }),"No call going on: nothing.");
			CommContact commContact=Contact("Lead");
			Assert.AreEqual("On a call with the office now, 2:31. Write what they say in the note below as you talk.",
				CrmLiveCalls.CallBar(commContact,commLiveCallList,new List<CommTimelineEntry>(),_timeZoneInfoPractice));
			commContact.OpenInboxReasons=new List<string> { "CallNote" };
			List<CommTimelineEntry> listEntries=new List<CommTimelineEntry> {
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/9",Key=9,Direction="Inbound",UserNum=3,DateTime=_now.AddMinutes(-30),Summary="Answered, 3:12" },
				new CommTimelineEntry { Kind="Call",Resource="/comm/calls/8",Key=8,Direction="Inbound",UserNum=3,DateTime=_now.AddHours(-2),Summary="Answered, 1:00",
					Notes=new List<CommNote> { new CommNote { NoteNum=1,Body="Done." } } } };
			Assert.AreEqual("No note yet for the call answered at "+CommFormat.TimeText(_now.AddMinutes(-30),_timeZoneInfoPractice)
				+". Write one below: saving it clears it from the inbox.",CrmLiveCalls.CallBar(commContact,null,listEntries,_timeZoneInfoPractice));
			CommTimelineEntry? commTimelineEntryWaiting=CrmLiveCalls.GetCallWaitingForNote(commContact,listEntries);
			Assert.AreEqual(9L,commTimelineEntryWaiting!.Key);
			List<CommTimelineRow> listHistory=CommTimelineRows.Build(listEntries,_timeZoneInfoPractice,x => x==3 ? "alex" : "",commTimelineEntryWaiting);
			Assert.AreEqual("Answered, 3:12, answered by alex. No note yet",listHistory[0].Text);
			commContact.OpenInboxReasons=new List<string>();
			Assert.AreEqual("",CrmLiveCalls.CallBar(commContact,null,listEntries,_timeZoneInfoPractice));
		}

		[TestMethod]
		public void Words_CrmOneBsChangedWords() {
			Assert.AreEqual("Not going ahead",CommFormat.StageText("Lost"));
			Assert.AreEqual("Patient (already a patient)",CommFormat.StageText("ExistingPatient"));
			Assert.AreEqual("Answered: needs a note",CommFormat.InboxReasonText("CallNote"));
			Assert.AreEqual("New number to sort",CommFormat.InboxReasonText("NewNumber"));
			Assert.AreEqual("Called twice, hung up",CommFormat.InboxReasonText("RepeatHangup"));
			Assert.AreEqual("Chose another office",CommFormat.LostReasonText("ChoseElsewhere"));
			Assert.AreEqual(9,CommFormat.LostReasonsNotAFit.Count+CommFormat.LostReasonsTheirChoice.Count,"Every lost reason in one of the two groups.");
			CollectionAssert.AreEquivalent(CommFormat.LostReasons.ToList(),CommFormat.LostReasonsNotAFit.Concat(CommFormat.LostReasonsTheirChoice).ToList());
			CommContact commContact=Contact("Lead");
			commContact.Contacted=new CommContactContacted { State="NotYet" };
			commContact.Booking=new CommContactBooking { State="FirstVisitDone",AptDateTime=new DateTimeOffset(2026,12,1,9,0,0,TimeSpan.FromHours(-8)) };
			Assert.AreEqual("Not reached yet",CommFormat.ReachedText(commContact,_timeZoneInfoPractice));
			Assert.AreEqual("First visit "+new DateTime(2026,12,1).ToString("MMM d",System.Globalization.CultureInfo.CurrentCulture),CommFormat.BookedText(commContact,_timeZoneInfoPractice));
			Func<long,string> funcUserName=x => x==3 ? "alex" : "";
			CommTimelineEntry commTimelineEntry=new CommTimelineEntry { Kind="Change",Resource="/audit/1",UserNum=3,DateTime=_now,
				Change=new CommTimelineChange { Action="Classified",From="New",To="Lead" } };
			Assert.AreEqual("alex marked as Lead",CommTimelineRows.GetText(commTimelineEntry,TimeZoneInfo.Utc,funcUserName));
			commTimelineEntry.Change=new CommTimelineChange { Action="Classified",From="Lead",To="Lost",Reason="Cost" };
			Assert.AreEqual("alex marked as Not going ahead (Cost)",CommTimelineRows.GetText(commTimelineEntry,TimeZoneInfo.Utc,funcUserName));
			commTimelineEntry.UserNum=null;
			commTimelineEntry.Change=new CommTimelineChange { Action="StatusChanged",From="New",To="ExistingPatient" };
			Assert.AreEqual("Found automatically: marked as Patient (already a patient)",CommTimelineRows.GetText(commTimelineEntry,TimeZoneInfo.Utc,funcUserName));
			commTimelineEntry.Change=new CommTimelineChange { Action="StatusChanged",From="NewPatient",To="Lead" };
			Assert.AreEqual("No longer booked: back to Lead",CommTimelineRows.GetText(commTimelineEntry,TimeZoneInfo.Utc,funcUserName));
			CommContact commContactNoName=new CommContact { Phone="+15555550101",DisplayName="(555) 555-0101",CallerName="ALEX" };
			Assert.AreEqual("(555) 555-0101",CrmInboxRows.ContactText(commContactNoName),"Without a name: the number.");
			Assert.AreEqual("ALEX",CrmInboxRows.CallerIdText(commContactNoName));
			Assert.AreEqual("ALEX SAMPLE",CrmInboxRows.CallerIdText(commContactNoName," ALEX SAMPLE "),"The row's own call before the contact's.");
			CommContact commContactNamed=Contact("Lead");
			commContactNamed.CallerName="WIRELESS CALLER";
			Assert.AreEqual(commContactNamed.DisplayName,CrmInboxRows.ContactText(commContactNamed));
			Assert.AreEqual("WIRELESS CALLER",CrmInboxRows.CallerIdText(commContactNamed),"With a name too: what the phone company says can differ.");
			Assert.AreEqual("",CrmInboxRows.CallerIdText(Contact("Lead")));
			CommInboxGridRow commInboxGridRow=CommInboxRows.Build(new[] { new CommInboxRow { Contact=commContactNoName,CallerName="ALEX SAMPLE" } },_timeZoneInfoPractice,_now).Single();
			Assert.AreEqual("(555) 555-0101",commInboxGridRow.Name);
			Assert.AreEqual("ALEX SAMPLE",commInboxGridRow.CallerId);
			Assert.AreEqual("",CrmInboxRows.PhoneText(new CommContact { Phone="+15555550101" }),"The number is already the Contact column.");
			Assert.AreEqual("(555) 555-0101",CrmInboxRows.PhoneText(Contact("Lead")));
		}

		[TestMethod]
		public void SyncRows_StatesProblemsAndCounts() {
			GetCommStatusResponse getCommStatusResponse=new GetCommStatusResponse { ServerDateTime=_now };
			getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="CallHistory",State="Failing",ConsecutiveFailures=3,DateTimeLastError=_now,
				LastError="Not answering",DateTimeLastSuccess=_now.AddHours(-1),StoredRecords=12500,UnparsedRecords=2 });
			getCommStatusResponse.Sources.Add(new CommSourceStatus { Source="Texts",State="Disabled" });
			List<CrmSyncRow> listRows=CrmSyncRows.Build(getCommStatusResponse,_timeZoneInfoPractice);
			Assert.AreEqual("Call history",listRows[0].Source);
			Assert.AreEqual("Down",listRows[0].State);
			Assert.IsTrue(listRows[0].IsProblem);
			Assert.AreEqual("3 failed in a row, last "+CommFormat.TimeText(_now,_timeZoneInfoPractice)+": Not answering",listRows[0].Problem);
			Assert.AreEqual("Off",listRows[1].State);
			Assert.IsFalse(listRows[1].IsProblem);
			Assert.AreEqual("Behind",CrmSyncRows.StateText("Stale"));
		}

		[TestMethod]
		public void Pager_PreviousAndNext() {
			CrmPager crmPager=new CrmPager(100);
			Assert.IsFalse(crmPager.HasPrevious);
			crmPager.Read(0,100);
			Assert.IsTrue(crmPager.HasNext,"A full page: there may be more.");
			Assert.AreEqual("1-100",crmPager.RangeText(100));
			crmPager.Read(crmPager.NextOffset,40);
			Assert.IsTrue(crmPager.HasPrevious);
			Assert.IsFalse(crmPager.HasNext);
			Assert.AreEqual("101-140",crmPager.RangeText(40));
			Assert.AreEqual(0,crmPager.PreviousOffset);
			crmPager.Read(0,3,"");
			Assert.IsFalse(crmPager.HasNext,"The API's Next link says there is none.");
		}
		#endregion CRM-1b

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
			Assert.AreEqual("Booked "+new DateTime(2026,12,3).ToString("MMM d",System.Globalization.CultureInfo.CurrentCulture),CommFormat.BookedText(commContact,timeZoneInfo));
			Assert.AreEqual("Called "+new DateTime(2026,11,28).ToString("MMM d",System.Globalization.CultureInfo.CurrentCulture)+", no answer",CommFormat.ReachedText(commContact,timeZoneInfo));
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
			GetCommStatusResponse getCommStatusTexts=new GetCommStatusResponse { ServerDateTime=_now };
			getCommStatusTexts.Sources.Add(new CommSourceStatus { Source="Texts",State="Stale" });
			Assert.AreEqual("The texts have not been read yet: the inbox may be missing texts.",
				CommFormat.StatusBannerText(getCommStatusTexts,timeZoneInfo),"A plural source takes \"have\".");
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
