// SREL-1 (docs/specs/scheduling-releases.md; docs/port-notes/SREL-1.md): scheduling releases. The logic without a window (the state lines, the
// urgency and ASAP rule, the group's values to the request, the checks) and the client against the fake API (create, update with If-Match, 412,
// 422, null fields, withdraw and hand to staff, paging, the preview, a server without releases). SREL-3 (owner, 2026-12-09): a release by hand
// leaves the latest date to the API (the provider's, else the rule set's); "any time" sent, read, turned on and off, and offered only when the API's
// capabilities list it. Fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SchedulingReleaseTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeSchedulingApi Fake { get; }=new FakeSchedulingApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public SchedulingReleaseApiClient Client { get; }

			public Rig(bool isServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				if(isServed) {
					FakeApiServer.Scheduling=Fake;
				}
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new SchedulingReleaseApiClient(() => ApiSession);
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static readonly DateTime _today=new DateTime(2026,3,2);

		private static SchedulingRelease MakeRelease(string mode,string state,string? urgency=null) {
			return new SchedulingRelease { ReleaseNum=5,PatNum=4,PlannedAptNum=40,Mode=mode,State=state,ProvNum=3,DateEarliest=new DateOnly(2026,3,3),
				DateLatest=new DateOnly(2026,4,30),Preferences=urgency==null ? null : new SchedulingReleasePreferences { Urgency=urgency },
				Windows=mode==SchedulingReleaseLogic.ModeSelf ? new List<SchedulingReleaseWindow>() : null };
		}

		private static SchedulingReleaseWindow MakeWindow(string start="08:00",string end="12:00") {
			return new SchedulingReleaseWindow { DateFrom=new DateOnly(2026,3,9),DateTo=new DateOnly(2026,3,27),Days=new List<string> { "Tuesday","Thursday" },
				Start=start,End=end };
		}

		#region Logic
		[TestMethod]
		public void AsapBox_FollowsTheUrgency_AndTickingItMakesTheUrgencyAsap() {
			Assert.IsTrue(SchedulingReleaseLogic.IsAsap("Soon"));
			Assert.IsTrue(SchedulingReleaseLogic.IsAsap("Asap"));
			Assert.IsFalse(SchedulingReleaseLogic.IsAsap("Routine"));
			Assert.IsFalse(SchedulingReleaseLogic.IsAsap("ByDate"));
			Assert.AreEqual("Asap",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"Routine"));
			Assert.AreEqual("Asap",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"ByDate"));
			Assert.AreEqual("Soon",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"Soon"),"Soon is already ASAP: it stays.");
			Assert.AreEqual("Routine",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,"Soon"));
			Assert.AreEqual("Routine",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,"Asap"));
			Assert.AreEqual("ByDate",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,"ByDate"),"By date is not ASAP: it stays.");
			Assert.AreEqual("Routine",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,null));
		}

		[TestMethod]
		public void StateText_ForEveryState() {
			CultureInfo cultureOld=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			try {
				Func<long,DateTime?> funcDate=aptNum => aptNum==77 ? new DateTime(2026,3,12) : (DateTime?)null;
				Assert.AreEqual("Online until Apr 30",SchedulingReleaseLogic.GetStateText(MakeRelease("SelfSchedule","Open"),funcDate));
				SchedulingRelease releaseWaiting=MakeRelease("SelfSchedule","Waiting");
				releaseWaiting.WaitingFor.Add("Signature");
				Assert.AreEqual("Waiting for signature",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Add("PriorVisit");
				Assert.AreEqual("Waiting for signature and prior visit",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Remove("Signature");
				Assert.AreEqual("Waiting for prior visit",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Add("SavedPlan");//TP-DECLINE: no open or chosen treatment option holds a procedure
				Assert.AreEqual("Waiting for a saved plan and prior visit",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Remove("PriorVisit");
				Assert.AreEqual("Waiting for a saved plan",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Add("Signature");
				releaseWaiting.WaitingFor.Add("PriorVisit");
				Assert.AreEqual("Waiting for a saved plan, signature and prior visit",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate));
				releaseWaiting.WaitingFor.Clear();
				Assert.AreEqual("Waiting for signature",SchedulingReleaseLogic.GetStateText(releaseWaiting,funcDate),"No reason given: signature, as before.");
				Assert.AreEqual("Options all taken",SchedulingReleaseLogic.GetStateText(MakeRelease("SelfSchedule","Exhausted"),funcDate));
				Assert.AreEqual("Staff - ASAP",SchedulingReleaseLogic.GetStateText(MakeRelease("StaffSchedule","Open","Asap"),funcDate));
				Assert.AreEqual("Staff - By date",SchedulingReleaseLogic.GetStateText(MakeRelease("StaffSchedule","Open","ByDate"),funcDate));
				SchedulingRelease releaseBooked=MakeRelease("SelfSchedule","Booked");
				releaseBooked.BookedAptNum=77;
				Assert.AreEqual("Booked Mar 12",SchedulingReleaseLogic.GetStateText(releaseBooked,funcDate));
				releaseBooked.BookedAptNum=78;
				Assert.AreEqual("Booked",SchedulingReleaseLogic.GetStateText(releaseBooked,funcDate),"The booked appointment is not found: no date.");
				Assert.AreEqual("Expired Apr 30",SchedulingReleaseLogic.GetStateText(MakeRelease("SelfSchedule","Expired"),funcDate));
				Assert.AreEqual("",SchedulingReleaseLogic.GetStateText(MakeRelease("SelfSchedule","Withdrawn"),funcDate),"Withdrawn: not released.");
				Assert.AreEqual("",SchedulingReleaseLogic.GetStateText(null,funcDate));
				SchedulingRelease releaseAuto=MakeRelease("SelfSchedule","Open");
				releaseAuto.RuleName="Fillings";
				Assert.AreEqual("Auto: Fillings, online until Apr 30",SchedulingReleaseLogic.GetStateText(releaseAuto,funcDate));
			}
			finally {
				CultureInfo.CurrentCulture=cultureOld;
			}
		}

		[TestMethod]
		public void ShownRelease_AnOpenOneFirst_ElseTheLatestBookedOrExpired_NeverAWithdrawnOne() {
			SchedulingRelease releaseWithdrawn=MakeRelease("SelfSchedule","Withdrawn");
			releaseWithdrawn.ReleaseNum=1;
			releaseWithdrawn.DateTimeCreated=new DateTimeOffset(2026,3,1,9,0,0,TimeSpan.Zero);
			SchedulingRelease releaseOpen=MakeRelease("StaffSchedule","Open","Routine");
			releaseOpen.ReleaseNum=2;
			releaseOpen.DateTimeCreated=new DateTimeOffset(2026,2,1,9,0,0,TimeSpan.Zero);
			SchedulingRelease releaseOnlyWithdrawn=MakeRelease("SelfSchedule","Withdrawn");
			releaseOnlyWithdrawn.ReleaseNum=3;
			releaseOnlyWithdrawn.PlannedAptNum=50;
			SchedulingRelease releaseExpiredOld=MakeRelease("SelfSchedule","Expired");
			releaseExpiredOld.ReleaseNum=4;
			releaseExpiredOld.PlannedAptNum=60;
			releaseExpiredOld.DateTimeCreated=new DateTimeOffset(2026,1,1,9,0,0,TimeSpan.Zero);
			SchedulingRelease releaseBooked=MakeRelease("SelfSchedule","Booked");
			releaseBooked.ReleaseNum=6;
			releaseBooked.PlannedAptNum=60;
			releaseBooked.DateTimeCreated=new DateTimeOffset(2026,2,1,9,0,0,TimeSpan.Zero);
			Dictionary<long,SchedulingRelease> dict=SchedulingReleaseLogic.GetShownByPlannedApt(
				new[] { releaseWithdrawn,releaseOpen,releaseOnlyWithdrawn,releaseExpiredOld,releaseBooked });
			Assert.AreEqual(2,dict[40].ReleaseNum,"The open release, though a newer one was withdrawn.");
			Assert.IsFalse(dict.ContainsKey(50),"Only withdrawn: nothing shown.");
			Assert.AreEqual(6,dict[60].ReleaseNum,"The latest of Booked and Expired.");
		}

		[TestMethod]
		public void Validate_SaysWhatIsWrong_InStaffWords() {
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks,DateEarliest=_today.AddDays(10),
				DateLatest=_today.AddDays(5) };
			draft.ListWindows.Add(MakeWindow());
			draft.ListWindows.Add(MakeWindow("13:00","12:00"));
			draft.ListWindows.Add(MakeWindow("8:00","12:00"));
			draft.AfterAptNum=41;
			draft.AfterMinDays=14;
			draft.AfterMaxDays=7;
			draft.NotePatient=new string('x',SchedulingReleaseLogic.MaxNotePatientLength+1);
			List<string> listErrors=SchedulingReleaseLogic.Validate(draft,_today);
			CollectionAssert.AreEqual(new[] {
				"The latest date is before the earliest date.",
				"The most days after the other visit are fewer than the least.",
				"The note to the patient is longer than 500 characters.",
				"Option 2: the end is not after the start.",
				"Option 3: times are written HH:MM.",
			},listErrors);
			Assert.AreEqual(0,SchedulingReleaseLogic.Validate(new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.NotReleased,
				DateLatest=_today.AddDays(-1) },_today).Count,"Not released: nothing to check.");
			Assert.AreEqual("The latest date has passed.",SchedulingReleaseLogic.Validate(new SchedulingReleaseDraft {
				Choice=SchedulingReleaseChoice.StaffSchedule,DateLatest=_today.AddDays(-1) },_today).Single());
		}

		[TestMethod]
		public void Times_AreHoursAndMinutes_AndOnlyAnEndMayBeMidnight() {
			Assert.IsTrue(SchedulingReleaseLogic.TryParseTime("07:30",false,out int minutes));
			Assert.AreEqual(450,minutes);
			Assert.IsTrue(SchedulingReleaseLogic.TryParseTime("24:00",true,out minutes));
			Assert.AreEqual(1440,minutes);
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime("24:00",false,out _));
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime("24:30",true,out _));
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime("12:60",false,out _));
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime("1200",false,out _));
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime("-1:00",false,out _));
			Assert.IsFalse(SchedulingReleaseLogic.TryParseTime(null,false,out _));
			Assert.AreEqual("a day is not a weekday.",SchedulingReleaseLogic.ValidateWindow(new SchedulingReleaseWindow { DateFrom=new DateOnly(2026,3,9),
				DateTo=new DateOnly(2026,3,9),Days=new List<string> { "Funday" },Start="08:00",End="09:00" }));
		}

		[TestMethod]
		public void ToCreate_EmptyValuesTakeThePreset_StaffSendsNoWindows() {
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks };
			SchedulingReleaseCreate create=SchedulingReleaseLogic.ToCreate(draft,40);
			Assert.AreEqual("SelfSchedule",create.Mode);
			Assert.AreEqual(40,create.PlannedAptNum);
			Assert.IsNull(create.ProvNum,"The planned appointment's provider.");
			Assert.IsNull(create.OperatoryNums,"The preset's operatories.");
			Assert.IsNull(create.Windows,"The preset's windows.");
			Assert.IsNull(create.DateEarliest,"Tomorrow.");
			Assert.IsNull(create.DateLatest,"The provider's latest date, else the rule set's (SREL-3).");
			Assert.IsNull(create.AnyTime,"Left out: a server without it reads the request as before.");
			Assert.IsNull(create.Preferences,"Only a staff release has preferences.");
			Assert.IsNull(create.NotePatient);
			Assert.AreEqual(true,create.Notify);
			draft.ListWindows.Add(MakeWindow());
			draft.AfterAptNum=41;
			draft.AfterMinDays=14;
			draft.ListOperatoryNums.Add(2);
			create=SchedulingReleaseLogic.ToCreate(draft,40);
			Assert.AreEqual("08:00",create.Windows!.Single().Start);
			Assert.AreEqual(41,create.After!.AptNum);
			Assert.AreEqual(14,create.After.MinDays);
			CollectionAssert.AreEqual(new long[] { 2 },create.OperatoryNums);
			draft.Choice=SchedulingReleaseChoice.StaffSchedule;
			draft.Urgency="Soon";
			draft.ListPartsOfDay.Add("Morning");
			draft.NeedsAssistant=true;
			create=SchedulingReleaseLogic.ToCreate(draft,40);
			Assert.AreEqual("StaffSchedule",create.Mode);
			Assert.IsNull(create.Windows,"Windows are SelfSchedule only.");
			Assert.AreEqual("Soon",create.Preferences!.Urgency);
			CollectionAssert.AreEqual(new[] { "Morning" },create.Preferences.PartsOfDay);
			Assert.AreEqual(true,create.Preferences.NeedsAssistant);
		}

		[TestMethod]
		public void ToUpdate_OnlyWhatChanged_ClearedFieldsAsNull_NothingWhenUnchanged() {
			SchedulingRelease schedulingRelease=MakeRelease("SelfSchedule","Open");
			schedulingRelease.NotePatient="Bring your night guard.";
			schedulingRelease.After=new SchedulingReleaseSequence { AptNum=41,MinDays=14 };
			schedulingRelease.OperatoryNums=new List<long> { 2 };
			SchedulingReleaseDraft draft=SchedulingReleaseLogic.ToDraft(schedulingRelease);
			Assert.IsNull(SchedulingReleaseLogic.ToUpdate(draft,schedulingRelease,out List<string> listNull),"Unchanged: nothing to send.");
			Assert.AreEqual(0,listNull.Count);
			Assert.IsFalse(SchedulingReleaseLogic.IsModeChange(draft,schedulingRelease));
			draft.NotePatient="";
			draft.AfterAptNum=0;
			draft.DateLatest=new DateTime(2026,5,15);
			draft.ListOperatoryNums.Clear();
			SchedulingReleaseUpdate update=SchedulingReleaseLogic.ToUpdate(draft,schedulingRelease,out listNull)!;
			CollectionAssert.AreEquivalent(new[] { "After","NotePatient" },listNull);
			Assert.AreEqual(new DateOnly(2026,5,15),update.DateLatest);
			Assert.IsNull(update.DateEarliest,"Not changed: not sent.");
			Assert.IsNull(update.OperatoryNums,"An empty list cannot be sent: the release keeps its operatories.");
			Assert.IsNull(update.Windows);
			Assert.IsNull(update.Preferences,"A self-schedule release has no preferences.");
			Assert.AreEqual(false,update.Notify,"A change tells the patient only when staff tick it.");
			draft.Choice=SchedulingReleaseChoice.StaffSchedule;
			Assert.IsTrue(SchedulingReleaseLogic.IsModeChange(draft,schedulingRelease));
			draft.Choice=SchedulingReleaseChoice.NotReleased;
			Assert.IsTrue(SchedulingReleaseLogic.IsModeChange(draft,schedulingRelease));
		}

		[TestMethod]
		public void PreviewText_CountAndWhyItWouldWait() {
			CultureInfo cultureOld=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			try {
				Assert.AreEqual("12 open times in the next 3 weeks.",SchedulingReleaseLogic.GetPreviewText(new SchedulingReleasePreview { Count=12 }));
				Assert.AreEqual("1 open time in the next 3 weeks.",SchedulingReleaseLogic.GetPreviewText(new SchedulingReleasePreview { Count=1 }));
				SchedulingReleasePreview preview=new SchedulingReleasePreview { Count=0 };
				preview.WaitingFor.Add("Signature");
				preview.WaitingFor.Add("PriorVisit");
				Assert.AreEqual("No open times in the next 3 weeks: give more options or a later date. The patient can book once the treatment plan is "
					+"signed and the prior visit is scheduled.",SchedulingReleaseLogic.GetPreviewText(preview));
			}
			finally {
				CultureInfo.CurrentCulture=cultureOld;
			}
		}
		[TestMethod]
		public void TrackerText_StateThenPreferencesThenNote_AndOptionsAllTakenFirst() {
			CultureInfo cultureOld=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			try {
				SchedulingRelease releaseStaff=MakeRelease("StaffSchedule","Open","ByDate");
				releaseStaff.Preferences!.PartsOfDay=new List<string> { "Morning" };
				releaseStaff.Preferences.NeedsAssistant=true;
				releaseStaff.NoteStaff="Call after 3 pm.";
				Assert.AreEqual("Staff - By date; mornings only, needs an assistant, by Apr 30; Call after 3 pm.",
					SchedulingReleaseLogic.GetTrackerText(releaseStaff,x => null));
				Assert.AreEqual("Options all taken",SchedulingReleaseLogic.GetTrackerText(MakeRelease("SelfSchedule","Exhausted"),x => null));
				List<SchedulingRelease> listReleases=new List<SchedulingRelease> { MakeRelease("SelfSchedule","Open"),MakeRelease("SelfSchedule","Waiting"),
					MakeRelease("SelfSchedule","Exhausted") };
				CollectionAssert.AreEqual(new[] { "Exhausted","Waiting","Open" },
					listReleases.OrderBy(SchedulingReleaseLogic.GetTrackerRank).Select(x => x.State).ToList());
			}
			finally {
				CultureInfo.CurrentCulture=cultureOld;
			}
		}

		[TestMethod]
		public void AnyTime_ToCreate_ToUpdate_ToDraft() {
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks,IsAnyTime=true };
			draft.ListWindows.Add(MakeWindow());
			draft.ListOperatoryNums.Add(2);
			SchedulingReleaseCreate create=SchedulingReleaseLogic.ToCreate(draft,40);
			Assert.AreEqual(true,create.AnyTime);
			Assert.IsNull(create.OperatoryNums,"Any time: no operatories sent.");
			Assert.IsNull(create.Windows,"Any time: no windows sent.");
			draft.Choice=SchedulingReleaseChoice.StaffSchedule;
			Assert.IsNull(SchedulingReleaseLogic.ToCreate(draft,40).AnyTime,"Only a release the patient books.");
			//Read back: the choice is any time.
			SchedulingRelease schedulingRelease=MakeRelease("SelfSchedule","Open");
			schedulingRelease.AnyTime=true;
			schedulingRelease.OperatoryNums=new List<long>();
			SchedulingReleaseDraft draftRead=SchedulingReleaseLogic.ToDraft(schedulingRelease);
			Assert.IsTrue(draftRead.IsAnyTime);
			Assert.IsNull(SchedulingReleaseLogic.ToUpdate(draftRead,schedulingRelease,out _),"Unchanged: nothing sent.");
			Assert.IsFalse(SchedulingReleaseLogic.ToDraft(MakeRelease("SelfSchedule","Open")).IsAnyTime,"A server without AnyTime: not any time.");
			//Turned off, with times: AnyTime false and the times.
			draftRead.IsAnyTime=false;
			draftRead.ListWindows.Add(MakeWindow());
			SchedulingReleaseUpdate update=SchedulingReleaseLogic.ToUpdate(draftRead,schedulingRelease,out _)!;
			Assert.AreEqual(false,update.AnyTime);
			Assert.AreEqual(1,update.Windows!.Count);
			Assert.IsFalse(SchedulingReleaseLogic.IsModeChange(draftRead,schedulingRelease),"Between the online choices: an update, not a new release.");
			//Turned on: AnyTime true, nothing else of the options.
			SchedulingRelease releaseTimes=MakeRelease("SelfSchedule","Open");
			releaseTimes.Windows!.Add(MakeWindow());
			releaseTimes.OperatoryNums=new List<long> { 2 };
			SchedulingReleaseDraft draftOn=SchedulingReleaseLogic.ToDraft(releaseTimes);
			draftOn.IsAnyTime=true;
			draftOn.ListWindows.Clear();
			draftOn.ListOperatoryNums.Clear();
			update=SchedulingReleaseLogic.ToUpdate(draftOn,releaseTimes,out _)!;
			Assert.AreEqual(true,update.AnyTime);
			Assert.IsNull(update.Windows);
			Assert.IsNull(update.OperatoryNums);
		}
		#endregion Logic

		#region Client
		[TestMethod]
		public void Create_ThenUpdateWithIfMatch_TheApiSetsThePriorityFromTheUrgency() {
			using Rig rig=new Rig();
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.StaffSchedule,Urgency="Soon",NoteStaff="Mornings only." };
			ApiResponse<SchedulingRelease> response=rig.Client.Create(SchedulingReleaseLogic.ToCreate(draft,40),"key-40-1");
			SchedulingRelease schedulingRelease=response.Value!;
			Assert.AreEqual(201,response.Status);
			Assert.AreEqual("StaffSchedule",schedulingRelease.Mode);
			Assert.AreEqual("ASAP",rig.Fake.DictPriorities[40],"Soon is the appointment's ASAP.");
			Assert.IsFalse(string.IsNullOrEmpty(response.ETag));
			SchedulingReleaseDraft draftNew=SchedulingReleaseLogic.ToDraft(schedulingRelease);
			draftNew.Urgency=SchedulingReleaseLogic.UrgencyAfterAsapBox(false,draftNew.Urgency);
			draftNew.NoteStaff="";
			SchedulingReleaseUpdate update=SchedulingReleaseLogic.ToUpdate(draftNew,schedulingRelease,out List<string> listNull)!;
			ApiResponse<SchedulingRelease> responseUpdate=rig.Client.Update(schedulingRelease.ReleaseNum,response.ETag,update,listNull);
			Assert.AreEqual("Routine",responseUpdate.Value!.Preferences!.Urgency);
			Assert.IsNull(responseUpdate.Value.NoteStaff,"Cleared with an explicit null.");
			Assert.AreEqual("Normal",rig.Fake.DictPriorities[40]);
			string bodyPut=rig.Fake.ListBodies.Last(x => x.Item1.StartsWith("PUT",StringComparison.Ordinal)).Item2;
			using JsonDocument jsonDocument=JsonDocument.Parse(bodyPut);
			Assert.AreEqual(JsonValueKind.Null,jsonDocument.RootElement.GetProperty("NoteStaff").ValueKind);
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("DateLatest",out _),"Only what changed is sent.");
			Assert.AreNotEqual(response.ETag,responseUpdate.ETag);
		}

		[TestMethod]
		public void Update_ChangedElsewhere_Is412_AndAClosedRelease_Is422() {
			using Rig rig=new Rig();
			SchedulingRelease schedulingRelease=rig.Fake.Add(4,40,"SelfSchedule","Open",new DateOnly(2026,4,30));
			ApiResponse<SchedulingRelease> response=rig.Client.Get(schedulingRelease.ReleaseNum);
			rig.Fake.ChangeElsewhere(schedulingRelease.ReleaseNum);
			SchedulingReleaseUpdate update=new SchedulingReleaseUpdate { DateLatest=new DateOnly(2026,5,15) };
			ApiException apiException=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.Update(schedulingRelease.ReleaseNum,response.ETag,update));
			Assert.AreEqual(412,apiException.Status);
			SchedulingRelease releaseBooked=rig.Fake.Add(4,41,"SelfSchedule","Booked",new DateOnly(2026,4,30));
			ApiResponse<SchedulingRelease> responseBooked=rig.Client.Get(releaseBooked.ReleaseNum);
			apiException=Assert.Throws<ApiException>(() => rig.Client.Update(releaseBooked.ReleaseNum,responseBooked.ETag,update));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("release_not_open",apiException.Code);
			apiException=Assert.Throws<ApiException>(() => rig.Client.Create(new SchedulingReleaseCreate { PlannedAptNum=40,Mode="SelfSchedule" },
				"key-40-2"));
			Assert.AreEqual(409,apiException.Status,"One open release per planned appointment.");
		}

		[TestMethod]
		public void Withdraw_HandToStaff_MakesAStaffRelease_WithThePreferences() {
			using Rig rig=new Rig();
			SchedulingRelease schedulingRelease=rig.Fake.Add(4,40,"SelfSchedule","Exhausted",new DateOnly(2026,4,30));
			ApiResponse<SchedulingRelease> response=rig.Client.Get(schedulingRelease.ReleaseNum);
			SchedulingRelease releaseStaff=rig.Client.Withdraw(schedulingRelease.ReleaseNum,response.ETag,handToStaff:true,
				new SchedulingReleasePreferences { Urgency="Asap" },"Call after 3 pm.",notify:true,"key-w-1").Value!;
			Assert.AreEqual("StaffSchedule",releaseStaff.Mode);
			Assert.AreEqual("Open",releaseStaff.State);
			Assert.AreEqual("Call after 3 pm.",releaseStaff.NoteStaff);
			Assert.AreEqual("Withdrawn",schedulingRelease.State);
			Assert.AreEqual("ASAP",rig.Fake.DictPriorities[40]);
			ApiResponse<SchedulingRelease> responseStaff=rig.Client.Get(releaseStaff.ReleaseNum);
			SchedulingRelease releaseWithdrawn=rig.Client.Withdraw(releaseStaff.ReleaseNum,responseStaff.ETag,handToStaff:false,
				new SchedulingReleasePreferences { Urgency="Asap" },"ignored",notify:false,"key-w-2").Value!;
			Assert.AreEqual("Withdrawn",releaseWithdrawn.State);
			string bodyWithdraw=rig.Fake.ListBodies.Last(x => x.Item1.EndsWith("/Withdraw",StringComparison.Ordinal)).Item2;
			using JsonDocument jsonDocument=JsonDocument.Parse(bodyWithdraw);
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("Preferences",out _),"A plain withdrawal sends no preferences.");
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("NoteStaff",out _));
		}

		[TestMethod]
		public void Lists_PageByPage_ByPatientAndByState() {
			using Rig rig=new Rig();
			for(int i=0;i<SchedulingReleaseApiClient.PageSize+30;i++) {
				rig.Fake.Add(9,900+i,"SelfSchedule",i%2==0 ? "Exhausted" : "Open",new DateOnly(2026,4,30));
			}
			rig.Fake.Add(4,40,"StaffSchedule","Open",new DateOnly(2026,4,30));
			Assert.AreEqual(SchedulingReleaseApiClient.PageSize+30,rig.Client.ListForPatient(9).Count,"Every page.");
			Assert.AreEqual(1,rig.Client.ListForPatient(4).Count);
			Assert.AreEqual((SchedulingReleaseApiClient.PageSize+30)/2,rig.Client.ListInState("Exhausted",0).Count);
		}

		[TestMethod]
		public void Preview_SendsTheDraft_AndAnswersTheCount() {
			using Rig rig=new Rig();
			rig.Fake.PreviewCount=0;
			rig.Fake.ListPreviewWaitingFor.Add("Signature");
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks };
			draft.ListWindows.Add(MakeWindow());
			SchedulingReleasePreview preview=rig.Client.Preview(SchedulingReleaseLogic.ToCreate(draft,40),_today,SchedulingReleaseLogic.PreviewDays);
			Assert.AreEqual(0,preview.Count);
			Assert.AreEqual(new DateOnly(2026,3,22),preview.To);
			CollectionAssert.AreEqual(new[] { "Signature" },preview.WaitingFor);
			Assert.AreEqual(0,rig.Fake.ListReleases.Count,"The preview makes nothing.");
		}

		[TestMethod]
		public void Save_CreatesUpdatesWithdrawsHandsToStaffAndReplaces_AsTheGroupAsks() {
			using Rig rig=new Rig();
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.NotReleased };
			SchedulingReleaseSave save=SchedulingReleaseSave.Run(rig.Client,draft,null,"",40,"k1");
			Assert.AreEqual(SchedulingReleaseSaveKind.Nothing,save.Kind);
			draft.Choice=SchedulingReleaseChoice.PatientBooks;
			save=SchedulingReleaseSave.Run(rig.Client,draft,null,"",40,"k2");
			Assert.AreEqual(SchedulingReleaseSaveKind.Created,save.Kind);
			Assert.AreEqual("SelfSchedule",save.Release!.Mode);
			draft=SchedulingReleaseLogic.ToDraft(save.Release);
			Assert.AreEqual(SchedulingReleaseSaveKind.Nothing,SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k3").Kind,
				"Unchanged: nothing sent.");
			draft.DateLatest=new DateTime(2026,5,29);
			save=SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k4");
			Assert.AreEqual(SchedulingReleaseSaveKind.Updated,save.Kind);
			Assert.AreEqual(new DateOnly(2026,5,29),save.Release!.DateLatest);
			draft.Choice=SchedulingReleaseChoice.StaffSchedule;
			draft.Urgency="Asap";
			save=SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k5");
			Assert.AreEqual(SchedulingReleaseSaveKind.HandedToStaff,save.Kind);
			Assert.AreEqual("StaffSchedule",save.Release!.Mode);
			Assert.AreEqual("ASAP",rig.Fake.DictPriorities[40]);
			draft=SchedulingReleaseLogic.ToDraft(save.Release);
			draft.Choice=SchedulingReleaseChoice.PatientBooks;
			save=SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k6");
			Assert.AreEqual(SchedulingReleaseSaveKind.Replaced,save.Kind,"Staff to patient: withdrawn, and a new release made.");
			Assert.AreEqual("SelfSchedule",save.Release!.Mode);
			draft=SchedulingReleaseLogic.ToDraft(save.Release);
			draft.Choice=SchedulingReleaseChoice.NotReleased;
			save=SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k7");
			Assert.AreEqual(SchedulingReleaseSaveKind.Withdrawn,save.Kind);
			Assert.AreEqual(0,rig.Fake.ListReleases.Count(x => SchedulingReleaseLogic.IsOpen(x)),"No release is open any more.");
		}

		[TestMethod]
		public void AsapRemoval_LowersAnOpenStaffReleaseOnly() {
			using Rig rig=new Rig();
			DateOnly dateLatest=new DateOnly(2026,4,30);
			rig.Fake.Add(4,40,SchedulingReleaseLogic.ModeStaff,SchedulingReleaseLogic.StateOpen,dateLatest,"Asap");
			rig.Fake.Add(4,41,SchedulingReleaseLogic.ModeSelf,SchedulingReleaseLogic.StateOpen,dateLatest);
			rig.Fake.Add(4,42,SchedulingReleaseLogic.ModeStaff,SchedulingReleaseLogic.StateOpen,dateLatest,"ByDate");
			Assert.IsTrue(SchedulingReleaseAsapRemoval.Run(rig.Client,4,40,"k1"),"An open staff release marked ASAP is lowered.");
			Assert.AreEqual("Routine",rig.Fake.ListReleases.Single(x => x.PlannedAptNum==40 && SchedulingReleaseLogic.IsOpen(x)).Preferences!.Urgency);
			Assert.AreEqual("Normal",rig.Fake.DictPriorities[40],"The API sets the planned appointment's priority from the urgency sent.");
			Assert.IsFalse(SchedulingReleaseAsapRemoval.Run(rig.Client,4,40,"k2"),"Already Routine: nothing sent.");
			Assert.IsFalse(SchedulingReleaseAsapRemoval.Run(rig.Client,4,41,"k3"),"A patient-booking release has no urgency.");
			Assert.IsFalse(SchedulingReleaseAsapRemoval.Run(rig.Client,4,42,"k4"),"By date is not ASAP.");
			Assert.IsFalse(SchedulingReleaseAsapRemoval.Run(rig.Client,4,43,"k5"),"No release.");
			using Rig rigNotServed=new Rig(isServed:false);
			Assert.IsFalse(SchedulingReleaseAsapRemoval.Run(rigNotServed.Client,4,40,"k6"),"An API without releases: nothing.");
		}

		[TestMethod]
		public void UrgencyFollowsTheAsapBox_TheAppointmentsPriorityIsTheRecord() {
			Assert.AreEqual("Asap",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"Routine"),"A new staff release of an ASAP appointment starts ASAP.");
			Assert.AreEqual("Asap",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"ByDate"),"A release read as By date, the appointment ASAP: ASAP.");
			Assert.AreEqual("Soon",SchedulingReleaseLogic.UrgencyAfterAsapBox(true,"Soon"),"Soon counts as ASAP: kept.");
			Assert.AreEqual("Routine",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,"Asap"),"Taken off the ASAP List: Routine.");
			Assert.AreEqual("ByDate",SchedulingReleaseLogic.UrgencyAfterAsapBox(false,"ByDate"),"Not ASAP either way: kept.");
		}

		[TestMethod]
		public void AServerWithoutReleases_IsNotServed_AndEveryCallSaysSo() {
			using Rig rig=new Rig(isServed:false);
			Assert.IsFalse(rig.Client.IsServed());
			SchedulingReleaseNotServedException exception=Assert.ThrowsExactly<SchedulingReleaseNotServedException>(() => rig.Client.ListForPatient(4));
			Assert.AreEqual(SchedulingReleaseApiClient.MessageNotServed,exception.Message);
		}

		[TestMethod]
		public void AnyTime_Served_SentReadAndTurnedOff() {
			using Rig rig=new Rig();
			Assert.IsTrue(rig.Client.IsAnyTimeServed(),"The capabilities list the feature AnyTime for /scheduling/releases.");
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks,IsAnyTime=true };
			SchedulingReleaseSave save=SchedulingReleaseSave.Run(rig.Client,draft,null,"",40,"k1");
			Assert.AreEqual(SchedulingReleaseSaveKind.Created,save.Kind);
			Assert.AreEqual(true,save.Release!.AnyTime);
			using(JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Last(x => x.Item1=="POST /scheduling/releases").Item2)) {
				Assert.IsTrue(jsonDocument.RootElement.GetProperty("AnyTime").GetBoolean());
				Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("Windows",out _));
				Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("OperatoryNums",out _));
			}
			draft=SchedulingReleaseLogic.ToDraft(save.Release);
			Assert.IsTrue(draft.IsAnyTime,"Read back as any time.");
			Assert.AreEqual(SchedulingReleaseSaveKind.Nothing,SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k2").Kind);
			draft.IsAnyTime=false;
			draft.ListWindows.Add(MakeWindow());
			save=SchedulingReleaseSave.Run(rig.Client,draft,save.Release,save.ETag,40,"k3");
			Assert.AreEqual(SchedulingReleaseSaveKind.Updated,save.Kind,"The same release, updated.");
			Assert.AreEqual(false,save.Release!.AnyTime);
			Assert.AreEqual(1,save.Release.Windows!.Count);
		}

		[TestMethod]
		public void AnyTime_NotListed_NotOffered_AndNeverSent() {
			using Rig rig=new Rig();
			rig.Fake.IsAnyTimeServed=false;
			Assert.IsTrue(rig.Client.IsServed());
			Assert.IsFalse(rig.Client.IsAnyTimeServed(),"A server older than AnyTime: the choice is not offered.");
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft { Choice=SchedulingReleaseChoice.PatientBooks,IsAnyTime=true };
			SchedulingReleaseNotServedException exception=Assert.ThrowsExactly<SchedulingReleaseNotServedException>(
				() => SchedulingReleaseSave.Run(rig.Client,draft,null,"",40,"k1"));
			Assert.AreEqual(SchedulingReleaseApiClient.MessageAnyTimeNotServed,exception.Message);
			Assert.AreEqual(0,rig.Fake.ListReleases.Count,"Nothing sent.");
			draft.IsAnyTime=false;
			Assert.AreEqual(SchedulingReleaseSaveKind.Created,SchedulingReleaseSave.Run(rig.Client,draft,null,"",40,"k2").Kind,"The other choices work as before.");
			using JsonDocument jsonDocument=JsonDocument.Parse(rig.Fake.ListBodies.Last(x => x.Item1=="POST /scheduling/releases").Item2);
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("AnyTime",out _),"Left out.");
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			SystemPart systemPart=FakeSchedulingApi.MakePart();
			systemPart.Resources[0].Features=new List<string> { "AnyTime" };
			systemPart.Enabled=false;
			systemCapabilities.Parts.Add(systemPart);
			Assert.IsFalse(ApiRouting.IsFeatureServed(systemCapabilities,"/scheduling/releases","AnyTime"),"A part turned off.");
			systemPart.Enabled=true;
			Assert.IsTrue(ApiRouting.IsFeatureServed(systemCapabilities,"/scheduling/releases","AnyTime"));
			Assert.IsFalse(ApiRouting.IsFeatureServed(systemCapabilities,"/scheduling/rules","AnyTime"),"Listed for another resource.");
		}
		#endregion Client
	}
}
