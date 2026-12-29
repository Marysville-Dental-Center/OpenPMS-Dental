// API-READS, piece G4 (docs/specs/api-reads.md, sections 1.2, 4.3 and 4.4; docs/port-notes/READS-G4.md): an open screen that follows the events. When it asks and when it doesn't, that nothing it
// needs is lost, that an event of no concern costs nothing on the window's thread, and the budgets: another computer's change within 1 and 2 seconds, a cut noticed within 15 and right 2 seconds after.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiScreenRefreshTests {
		private readonly TimersClock _clock=new TimersClock();

		private static void WaitUntil(Func<bool> func,string what) {
			ApiEventsFollowedTests.WaitUntil(func,what);
		}

		///<summary>One screen on a stream that is not started: the test says what the stream would say.</summary>
		private sealed class Rig:IDisposable {
			public readonly ApiEventStream Stream;
			public readonly ApiScreenRefresh<string> Screen;
			public readonly List<ApiScreenQuestion> ListQuestions=new List<ApiScreenQuestion>();
			public readonly List<string> ListDrawn=new List<string>();
			public readonly List<string> ListLog=new List<string>();
			public int CountInvokes;
			///<summary>For a list that only tells: "changed" and "drawn anew", in turn.</summary>
			public readonly List<string> ListTold=new List<string>();
			///<summary>What the API answers: its number, its patients.</summary>
			public Func<ApiScreenQuestion,ApiScreenAnswer<string>?> FuncAnswer;
			public long Num=100;
			public string Series="s1";
			public long[]? PatNums=new long[] { 7 };
			///<summary>While set, a read waits for it.</summary>
			public ManualResetEventSlim? Hold;

			public Rig(TimeProvider timeProvider,ApiChangedBy? apiChangedBy=null,ApiScreenScope? apiScreenScope=null,bool isOnlyTold=false) {
				Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),timeProvider,isPosition:true,Log);
				Stream.History.NotePosition(new ApiEventPosition(Series,Num,DateTimeOffset.UnixEpoch),out _);
				FuncAnswer=x => new ApiScreenAnswer<string>(new ApiAsOf(Series,Num),"at "+Num,PatNums);
				ApiScreenDescription apiScreenDescription=new ApiScreenDescription("a screen",apiChangedBy??new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*"),
					new ApiChangedByEvents(ApiChangedByMember.All,"task.*") }),apiScreenScope??new ApiScreenScope(),TimeZoneInfo.Utc);
				Screen=new ApiScreenRefresh<string>(apiScreenDescription,ReadAsync,x => { lock(ListDrawn) { ListDrawn.Add(x); } },x => { Interlocked.Increment(ref CountInvokes);x(); },Stream,timeProvider,Log,
					actionChanged:!isOnlyTold ? (Action<bool>?)null : x => { lock(ListTold) { ListTold.Add(x ? "changed" : "drawn anew"); } });
			}

			private void Log(string line) {
				lock(ListLog) {
					ListLog.Add(line);
				}
			}

			private async System.Threading.Tasks.Task<ApiScreenAnswer<string>?> ReadAsync(ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
				ApiScreenAnswer<string>? apiScreenAnswer=FuncAnswer(apiScreenQuestion);
				lock(ListQuestions) {
					ListQuestions.Add(apiScreenQuestion);
				}
				await Task.Yield();
				Hold?.Wait(TimeSpan.FromSeconds(10));
				return apiScreenAnswer;
			}

			public int CountQuestions {
				get {
					lock(ListQuestions) {
						return ListQuestions.Count;
					}
				}
			}

			///<summary>Opens the screen; it then shows Num.</summary>
			public Rig Open() {
				Screen.Start();
				WaitUntil(() => Screen.Shows!=null && !Screen.Freshness.IsOutOfDate,"the first answer");
				return this;
			}

			public void Happens(long num,string type="patient.updated",long? patNum=7) {
				ApiEvent apiEvent=new ApiEvent { EventNum=num,Type=type,PatNum=patNum };
				if(!Stream.History.Add(apiEvent,out _)) {
					return;
				}
				Screen.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,Series));
			}

			public void Hear(ApiEventNewsKind kind,string series="",params string[] preferences) {
				Screen.Hear(new ApiEventNews(kind,series:series,preferences:preferences));
			}

			public string GetTold() {
				lock(ListTold) {
					return string.Join(", ",ListTold);
				}
			}

			public void WaitForQuestions(int count) {
				WaitUntil(() => CountQuestions>=count,"question "+count);
				Thread.Sleep(20);
				Assert.AreEqual(count,CountQuestions);
			}

			public void Dispose() {
				Screen.Dispose();
				Stream.Dispose();
			}
		}

		[TestMethod]
		public void AnEventThatConcernsItMakesItAskOnce() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Num=103;
			rig.Happens(101);
			rig.WaitForQuestions(2);
			WaitUntil(() => rig.Screen.Shows!.Value.Num==103,"103");
			rig.Happens(102);//in it already
			rig.Happens(103);
			rig.Happens(101);
			_clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForQuestions(2);
			Assert.AreEqual(ApiScreenWhy.Opened,rig.ListQuestions[0].Why);
			Assert.AreEqual(ApiScreenWhy.ByItself,rig.ListQuestions[1].Why);
			Assert.IsTrue(rig.ListQuestions[1].IsVersionAllowed);
			CollectionAssert.AreEqual(new[] { "at 100","at 103" },rig.ListDrawn);
		}

		[TestMethod]
		public void EventsOfNoConcernCostNothingOnTheWindowsThread() {
			using Rig rig=new Rig(_clock).Open();
			long numLast=100+ApiEventHistory.MaxEvents-1;
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			for(long num=101;num<=numLast;num++) {
				rig.Happens(num,num%2==0 ? "patient.updated" : "claim.updated",patNum:8);
			}
			Console.WriteLine((stopwatch.Elapsed.TotalMilliseconds*1000/(numLast-100)).ToString("0.0")+" microseconds for each event");
			_clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForQuestions(1);
			Assert.AreEqual(1,rig.CountInvokes,"The first drawing only.");
		}

		///<summary>One save changes an appointment (101) and an adjustment and a claim procedure that this user may not see (102, 103): the stream says 101, and system.screens_changed with 103.</summary>
		[TestMethod]
		public void ASaveWithEventsTheUserMayNotSeeIsOneQuestion() {
			foreach(bool isGeneralFirst in new[] { false,true }) {
				TimersClock timersClock=new TimersClock();
				using Rig rig=new Rig(timersClock,new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.Day,"appointment.*"),
					new ApiChangedByEvents(ApiChangedByMember.PatNum,"adjustment.*","claimproc.*","system.screens_changed") })).Open();
				timersClock.Advance(TimeSpan.FromSeconds(1));
				rig.Num=103;
				rig.Happens(isGeneralFirst ? 103 : 101,isGeneralFirst ? "system.screens_changed" : "appointment.updated");
				rig.Happens(isGeneralFirst ? 101 : 103,isGeneralFirst ? "appointment.updated" : "system.screens_changed");
				rig.WaitForQuestions(2);
				WaitUntil(() => rig.Screen.Shows!.Value.Num==103,"103");
				timersClock.Advance(TimeSpan.FromSeconds(60));
				rig.WaitForQuestions(2);
				//Alone, for a patient who is not on the screen, for one who is, and for the whole practice.
				rig.Num=105;
				rig.Happens(104,"system.screens_changed",patNum:8);
				rig.WaitForQuestions(2);
				rig.Happens(105,"system.screens_changed",patNum:7);
				rig.WaitForQuestions(3);
				WaitUntil(() => rig.Screen.Shows!.Value.Num==105,"105");
				timersClock.Advance(TimeSpan.FromSeconds(60));
				rig.Num=106;
				rig.Happens(106,"system.screens_changed",patNum:null);
				rig.WaitForQuestions(4);
			}
		}

		///<summary>An event that the user may not see and that a screen compares by day, or with nothing, comes without a patient: it concerns every open screen that lists it.</summary>
		[TestMethod]
		public void AnEventTheUserMayNotSee_WithoutAPatient_ConcernsEveryScreenThatListsIt() {
			ApiEvent apiEvent=new ApiEvent { EventNum=101,Type="system.screens_changed" };
			foreach(ApiChangedByMember by in new[] { ApiChangedByMember.Day,ApiChangedByMember.All,ApiChangedByMember.PatNum }) {
				ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(by,"appointment.*","system.screens_changed") });
				foreach(ApiScreenScope apiScreenScope in new[] { new ApiScreenScope(),new ApiScreenScope(new long[] { 7 },new DateTime(2026,12,10)),new ApiScreenScope(new long[0],new DateTime(2026,12,11),null,new long[] { 3 }) }) {
					Assert.IsTrue(apiChangedBy.IsConcerned(apiEvent,apiScreenScope),by.ToString());
				}
				Assert.IsFalse(new ApiChangedBy(new[] { new ApiChangedByEvents(by,"appointment.*") }).IsConcerned(apiEvent,new ApiScreenScope()),"A screen that does not list it.");
				TimersClock timersClock=new TimersClock();
				using Rig rig=new Rig(timersClock,apiChangedBy).Open();
				timersClock.Advance(TimeSpan.FromSeconds(1));
				rig.Num=101;
				rig.Happens(101,"system.screens_changed",patNum:null);
				rig.WaitForQuestions(2);
			}
		}

		///<summary>Also: NewRows. No event tells of a row that newly belongs in the list, so each opening and each Refresh asks the service, though nothing is known to have changed; an event of another patient asks nothing.</summary>
		[TestMethod]
		public void AListThatIsNotToldOfNewRows_AsksWhenItIsOpenedAndAtRefresh() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"recall.*") },isNewRows:true);
			Assert.IsTrue(apiChangedBy.IsNewRows);
			Assert.IsFalse(new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"recall.*") }).IsNewRows);
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(_clock,apiChangedBy).Open();
				rig.WaitForQuestions(1);
				Assert.AreEqual(ApiScreenWhy.Opened,rig.ListQuestions[0].Why);
				_clock.Advance(TimeSpan.FromSeconds(5));
				rig.Happens(101,"recall.created",patNum:8);
				rig.WaitForQuestions(1);
				rig.Screen.Refresh();
				rig.WaitForQuestions(2);
				Assert.AreEqual(ApiScreenWhy.Person,rig.ListQuestions[1].Why);
			}
		}

		///<summary>A list that staff work through: whatever happens is told once, and nothing is asked until somebody asks.</summary>
		[TestMethod]
		public void AListThatOnlyTells_AsksNothingByItself_AndTellsOnce() {
			(string name,Action<Rig> action)[] arrayHappenings=new (string,Action<Rig>)[] {
				("an event",x => x.Happens(101)),
				("events lost",x => x.Hear(ApiEventNewsKind.Lost)),
				("another series",x => {
					x.Stream.History.NotePosition(new ApiEventPosition("s2",100,DateTimeOffset.UnixEpoch),out _);//as the stream does before it tells
					x.Hear(ApiEventNewsKind.SeriesNew,"s2");
				}),
				("a preference",x => x.Hear(ApiEventNewsKind.Preferences,"","EasyNoClinics")),
			};
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*") },isByDate:true,preferences:new[] { "EasyNoClinics" });
			foreach((string name,Action<Rig> action) in arrayHappenings) {
				using Rig rig=new Rig(_clock,apiChangedBy,isOnlyTold:true).Open();
				action(rig);
				action(rig);
				rig.Happens(102);
				rig.Hear(ApiEventNewsKind.UserBack);
				_clock.Advance(TimeSpan.FromDays(1));//midnight too: the days asked for are in the question
				rig.WaitForQuestions(1);
				Assert.AreEqual("changed",rig.GetTold(),name);
				CollectionAssert.AreEqual(new[] { "at 100" },rig.ListDrawn,name);
				rig.Num=102;
				if(name=="another series") {
					rig.Series="s2";
				}
				rig.Screen.Refresh();
				rig.WaitForQuestions(2);
				WaitUntil(() => rig.GetTold()=="changed, drawn anew",name+": the new list");
				WaitUntil(() => rig.ListDrawn.Count==2,name+": drawn");
				_clock.Advance(TimeSpan.FromSeconds(10));
				rig.WaitForQuestions(2);
				rig.Happens(103);
				WaitUntil(() => rig.GetTold()=="changed, drawn anew, changed",name+": the next change");
			}
		}

		[TestMethod]
		public void AListThatOnlyTells_IsSilentAboutWhatItShows_AndOfWhatIsNoConcernOfIt() {
			using Rig rig=new Rig(_clock,isOnlyTold:true);
			rig.Num=105;
			rig.Open();
			rig.Happens(103);//in it already
			rig.Happens(106,patNum:8);
			rig.Hear(ApiEventNewsKind.Connected);
			_clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForQuestions(1);
			Assert.AreEqual("",rig.GetTold());
		}

		///<summary>Until it shows something nobody works with it: it is asked for again as any other screen.</summary>
		[TestMethod]
		public void AListThatOnlyTells_IsAskedForUntilItIsThere() {
			using Rig rig=new Rig(_clock,isOnlyTold:true);
			Func<ApiScreenQuestion,ApiScreenAnswer<string>?> funcAnswer=rig.FuncAnswer;
			rig.FuncAnswer=x => null;
			rig.Screen.Start();
			rig.WaitForQuestions(1);
			rig.FuncAnswer=funcAnswer;
			for(int i=0;i<60 && rig.ListDrawn.Count==0;i++) {
				_clock.Advance(TimeSpan.FromSeconds(1));
				Thread.Sleep(5);
			}
			CollectionAssert.AreEqual(new[] { "at 100" },rig.ListDrawn);
			Assert.AreEqual("",rig.GetTold());
		}

		///<summary>What was asked stays compared after an answer: When, the key and the caller.</summary>
		[TestMethod]
		public void WhatWasAsked_IsComparedAfterEachAnswer() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.All,"procedure.*") { When=new[] { "Kind" } },new ApiChangedByEvents(ApiChangedByMember.Key,"statement.*") });
			using Rig rig=new Rig(_clock,apiChangedBy,new ApiScreenScope().WithRequest(new string[0],key:12)).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Happens(101,"procedure.updated");
			rig.WaitForQuestions(1);
			rig.Num=102;
			ApiEvent apiEvent=new ApiEvent { EventNum=102,Type="statement.updated",Key=12 };
			rig.Stream.History.Add(apiEvent,out _);
			rig.Screen.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,rig.Series));
			rig.WaitForQuestions(2);
		}

		[TestMethod]
		public void AHundredEventsInASecondAreTwoQuestions() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			for(int i=1;i<=100;i++) {
				rig.Num=100+i;
				rig.Happens(100+i,"task.updated");
				if(i==1) {
					rig.WaitForQuestions(2);//the first at once
					WaitUntil(() => rig.Screen.Shows!.Value.Num>=101,"drawn");
				}
			}
			rig.WaitForQuestions(2);
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(3);
			WaitUntil(() => rig.Screen.Shows!.Value.Num==200,"200");
			_clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForQuestions(3);
		}

		[TestMethod]
		public void APatientWhoIsNewInTheAnswer_IsJudgedByEveryEventAboveItsNumber() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			//Patient 8 is changed (101) and moved into the day (102). 101 is of no concern yet. The answer to 102 has 8 in it, but its number says only "up to 100 is certain".
			rig.Happens(101,patNum:8);
			rig.PatNums=new long[] { 7,8 };
			rig.Num=100;
			rig.Happens(102,"task.updated");
			rig.WaitForQuestions(2);
			//It is behind what it was asked for, so the next question waits a little; then the answer has 101 too, and not 102.
			rig.Num=101;
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(3);
			WaitUntil(() => rig.Screen.Shows!.Value.Num==101,"101");
			rig.Num=102;
			_clock.Advance(TimeSpan.FromSeconds(5));
			rig.WaitForQuestions(4);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
		}

		[TestMethod]
		public void AnEventBeforeTheQuestionConcernsTheNewAnswersPatients() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Happens(101,patNum:8);
			_clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForQuestions(1);
			//Asked again for another reason. The answer covers 8 and says "up to 100", because a number below 101 is still open.
			rig.PatNums=new long[] { 7,8 };
			rig.Hear(ApiEventNewsKind.Lost);
			WaitUntil(() => rig.CountQuestions>=2 && rig.Screen.Freshness.IsOutOfDate,"101 is missing now");
			rig.Num=101;
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(3);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			Assert.AreEqual(101L,rig.Screen.Shows!.Value.Num);
		}

		[TestMethod]
		public void AnAnswerThatNamesNoPatientsKeepsWhatWasAskedFor() {
			using Rig rig=new Rig(_clock) { PatNums=null };
			rig.Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Num=101;
			rig.Happens(101,patNum:12345);//the scope that was asked for has every patient
			rig.WaitForQuestions(2);
		}

		///<summary>The next answer shows no lists by name (null): then any list concerns it, and not those of the answer before.</summary>
		[TestMethod]
		public void TheListsAndUsersOfTheLastAnswerCount() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.TaskListNum,"task.updated"),new ApiChangedByEvents(ApiChangedByMember.UserNum,"task.unread.updated") });
			using Rig rig=new Rig(_clock,apiChangedBy);
			long[]? arrayTaskListNums=new long[] { 12 };
			rig.FuncAnswer=x => new ApiScreenAnswer<string>(new ApiAsOf(rig.Series,rig.Num),"at "+rig.Num,rig.PatNums,arrayTaskListNums,new long[] { 5 });
			rig.Open();
			void Happens(long num,string type,long taskListNum,long userNum) {
				ApiEvent apiEvent=new ApiEvent { EventNum=num,Type=type,TaskListNums=new[] { taskListNum },UserNum=userNum };
				Assert.IsTrue(rig.Stream.History.Add(apiEvent,out _));
				rig.Screen.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,rig.Series));
			}
			_clock.Advance(TimeSpan.FromSeconds(1));
			Happens(101,"task.updated",3,5);
			Happens(102,"task.unread.updated",12,6);
			rig.WaitForQuestions(1);
			arrayTaskListNums=null;
			rig.Num=103;
			Happens(103,"task.updated",12,6);
			rig.WaitForQuestions(2);
			WaitUntil(() => rig.Screen.Shows!.Value.Num==103,"103");
			_clock.Advance(TimeSpan.FromSeconds(10));
			rig.Num=104;
			Happens(104,"task.updated",3,6);
			rig.WaitForQuestions(3);
		}

		[TestMethod]
		public void AnEventDuringTheReadIsNotLost() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(false);
			rig.Hold=manualResetEventSlim;
			rig.PatNums=new long[] { 8 };
			rig.Num=101;
			rig.Happens(101);
			rig.WaitForQuestions(2);
			rig.Happens(102,patNum:8);//of no concern by the patients that are shown now
			rig.Num=102;
			manualResetEventSlim.Set();
			WaitUntil(() => rig.Screen.Shows!.Value.Num==101 && rig.Screen.Freshness.IsOutOfDate,"102 is missing");
			_clock.Advance(TimeSpan.FromSeconds(1));
			WaitUntil(() => rig.Screen.Shows!.Value.Num==102,"102");
			rig.WaitForQuestions(3);
		}

		[TestMethod]
		public void WhatWasDroppedAboveItsNumberMakesItAsk() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			for(long num=101;num<=100+ApiEventHistory.MaxEvents+1;num++) {
				rig.Happens(num,"claim.updated");
			}
			rig.Num=100+ApiEventHistory.MaxEvents+1;
			rig.WaitForQuestions(1);
			rig.Hear(ApiEventNewsKind.Gap,"s1");
			rig.WaitForQuestions(2);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			rig.Hear(ApiEventNewsKind.Gap,"s1");
			_clock.Advance(TimeSpan.FromSeconds(5));
			rig.WaitForQuestions(2);
		}

		[TestMethod]
		public void AnotherSeriesIsAskedForAsAWholeAndOnce() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Series="s2";
			rig.Num=5;
			rig.Stream.History.NotePosition(new ApiEventPosition("s2",5,DateTimeOffset.UnixEpoch),out _);
			rig.Hear(ApiEventNewsKind.SeriesNew,"s2");
			rig.Hear(ApiEventNewsKind.Gap,"s2");
			rig.WaitForQuestions(2);
			Assert.IsFalse(rig.ListQuestions[1].IsVersionAllowed);
			WaitUntil(() => rig.Screen.Shows!.Value.Equals(new ApiAsOf("s2",5)),"the new series");
			_clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForQuestions(2);
		}

		[TestMethod]
		public void AnAnswerOfTheFormerSeriesAfterTheStreamKnewTheNewOne() {
			using Rig rig=new Rig(_clock);
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(false);
			rig.Hold=manualResetEventSlim;
			rig.Screen.Start();
			rig.WaitForQuestions(1);//opening; the answer of s1 is on its way
			rig.Stream.History.NotePosition(new ApiEventPosition("s2",5,DateTimeOffset.UnixEpoch),out _);
			rig.Hear(ApiEventNewsKind.Gap,"s2");
			manualResetEventSlim.Set();
			WaitUntil(() => rig.Screen.Shows!=null,"s1 is shown");
			rig.Series="s2";
			rig.Num=5;
			_clock.Advance(TimeSpan.FromSeconds(1));
			WaitUntil(() => rig.Screen.Shows!.Value.Series=="s2","s2");
			rig.WaitForQuestions(2);
		}

		[TestMethod]
		public void TwoSeriesThatDisagreeForAWhileAreOneQuestionAndNotAStormOfThem() {
			using Rig rig=new Rig(_clock);
			rig.Series="s2";//the answers know it already, the stream not yet
			rig.Num=5;
			rig.Screen.Start();
			for(int i=0;i<30;i++) {
				Thread.Sleep(2);
				_clock.Advance(TimeSpan.FromSeconds(1));
			}
			rig.WaitForQuestions(2);
		}

		[TestMethod]
		public void LostEventsReconnectionAndTheUserWhoComesBack() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Hear(ApiEventNewsKind.Lost);
			rig.WaitForQuestions(2);
			Assert.IsTrue(rig.ListQuestions[1].IsVersionAllowed);
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Hear(ApiEventNewsKind.UserBack);
			rig.WaitForQuestions(3);
			Assert.AreEqual(ApiScreenWhy.Person,rig.ListQuestions[2].Why);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			_clock.Advance(TimeSpan.FromSeconds(1));
			//The API is away: after some failures the next question would wait long. The stream is open again: at once.
			Func<ApiScreenQuestion,ApiScreenAnswer<string>?> funcAnswer=rig.FuncAnswer;
			rig.FuncAnswer=x => null;
			rig.Hear(ApiEventNewsKind.Lost);
			rig.WaitForQuestions(4);
			foreach(int seconds in new[] { 1,2,5,10 }) {
				int count=rig.CountQuestions;
				_clock.Advance(TimeSpan.FromSeconds(seconds));
				rig.WaitForQuestions(count+1);
			}
			rig.FuncAnswer=funcAnswer;
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(8);
			rig.Hear(ApiEventNewsKind.Connected);
			rig.WaitForQuestions(9);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Hear(ApiEventNewsKind.Connected);
			rig.Hear(ApiEventNewsKind.Position,"s1");
			rig.WaitForQuestions(9);
		}

		[TestMethod]
		public void MidnightOfThePractice() {
			//09:00 in UTC; the practice's midnight is 08:00 UTC of the next day.
			TimeZoneInfo timeZoneInfo=TimeZoneInfo.CreateCustomTimeZone("test",TimeSpan.FromHours(-8),"test","test");
			foreach(bool isByDate in new[] { true,false }) {
				TimersClock timersClock=new TimersClock();
				int count=0;
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),timersClock,isPosition:true,x => { });
				ApiScreenDescription apiScreenDescription=new ApiScreenDescription("a screen",new ApiChangedBy(new ApiChangedByEvents[0],isByDate:isByDate),new ApiScreenScope(),timeZoneInfo);
				using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(apiScreenDescription,(x,y) => {
					Interlocked.Increment(ref count);
					return Task.FromResult<ApiScreenAnswer<string>?>(new ApiScreenAnswer<string>(new ApiAsOf("s1",1),"x"));
				},x => { },x => x(),apiEventStream,timersClock,x => { });
				apiScreenRefresh.Start();
				WaitUntil(() => apiScreenRefresh.Shows!=null && !apiScreenRefresh.Freshness.IsOutOfDate,"open");
				Thread.Sleep(20);
				timersClock.Advance(new TimeSpan(22,59,59));
				apiScreenRefresh.Hear(new ApiEventNews(ApiEventNewsKind.Position,series:"s1"));//another day in UTC already, and not yet in the practice
				Thread.Sleep(20);
				Assert.AreEqual(1,Volatile.Read(ref count));
				timersClock.Advance(TimeSpan.FromSeconds(3));
				WaitUntil(() => Volatile.Read(ref count)==(isByDate ? 2 : 1),"after midnight");
				WaitUntil(() => !apiScreenRefresh.Freshness.IsOutOfDate,"at rest");
				Thread.Sleep(20);
				timersClock.Advance(TimeSpan.FromHours(23));
				Thread.Sleep(20);
				Assert.AreEqual(isByDate ? 2 : 1,Volatile.Read(ref count));
				timersClock.Advance(TimeSpan.FromHours(1));
				WaitUntil(() => Volatile.Read(ref count)==(isByDate ? 3 : 1),"the second midnight");
			}
		}

		[TestMethod]
		public void AScreenThatChangesWithTime() {
			using Rig rig=new Rig(_clock,new ApiChangedBy(new ApiChangedByEvents[0],isByClock:true)).Open();
			Thread.Sleep(20);
			_clock.Advance(TimeSpan.FromSeconds(59));
			rig.WaitForQuestions(1);
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(2);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			_clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForQuestions(3);
		}

		[TestMethod]
		public void RightsAndPreferencesConcernOnlyTheScreensThatSaySo() {
			foreach(bool isConcerned in new[] { true,false }) {
				TimersClock timersClock=new TimersClock();
				using Rig rig=new Rig(timersClock,isConcerned ? new ApiChangedBy(new ApiChangedByEvents[0],isByRights:true,preferences:new[] { "ShowFeature","Other" }) : null).Open();
				timersClock.Advance(TimeSpan.FromSeconds(1));
				rig.Hear(ApiEventNewsKind.Rights);
				rig.WaitForQuestions(isConcerned ? 2 : 1);
				WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
				timersClock.Advance(TimeSpan.FromSeconds(1));
				rig.Hear(ApiEventNewsKind.Preferences,"","Another");
				rig.WaitForQuestions(isConcerned ? 2 : 1);
				rig.Hear(ApiEventNewsKind.Preferences,"","Another","ShowFeature");
				rig.WaitForQuestions(isConcerned ? 3 : 1);
			}
		}

		[TestMethod]
		public void WhileNobodyUsesTheComputerNothingIsAsked() {
			TimersClock timersClock=new TimersClock();
			FollowedEventsApi followedEventsApi=new FollowedEventsApi(timersClock) { IsAway=true };
			bool isActive=true;
			using ApiEventStream apiEventStream=new ApiEventStream(followedEventsApi.OpenAsync,timersClock,isPosition:true,x => { });
			apiEventStream.Start(() => Volatile.Read(ref isActive));
			int count=0;
			using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(new ApiScreenDescription("a screen",new ApiChangedBy(new ApiChangedByEvents[0],isByClock:true),new ApiScreenScope(),TimeZoneInfo.Utc),
				(x,y) => {
					Interlocked.Increment(ref count);
					return Task.FromResult<ApiScreenAnswer<string>?>(new ApiScreenAnswer<string>(new ApiAsOf("s1",1),"x"));
				},x => { },x => x(),apiEventStream,timersClock,x => { });
			apiScreenRefresh.Start();
			WaitUntil(() => Volatile.Read(ref count)==1 && !apiScreenRefresh.Freshness.IsOutOfDate,"open");
			Volatile.Write(ref isActive,false);
			for(int i=0;i<60;i++) {
				timersClock.Advance(TimeSpan.FromMinutes(10));
			}
			Thread.Sleep(20);
			Assert.AreEqual(1,Volatile.Read(ref count));
			Volatile.Write(ref isActive,true);
			timersClock.Advance(TimeSpan.FromSeconds(6));
			WaitUntil(() => Volatile.Read(ref count)>=2,"somebody is back");
		}

		///<summary>What came while the user was away for so short a time that the stream did not notice.</summary>
		[TestMethod]
		public void AShortAbsenceDelaysTheQuestionAndLosesNothing() {
			FollowedEventsApi followedEventsApi=new FollowedEventsApi(_clock);
			bool isActive=true;
			using ApiEventStream apiEventStream=new ApiEventStream(followedEventsApi.OpenAsync,_clock,isPosition:true,x => { });
			bool isLooked=false;
			apiEventStream.Start(() => {
				bool isActiveNow=Volatile.Read(ref isActive);
				if(apiEventStream.History.Series!="") {
					Volatile.Write(ref isLooked,true);
				}
				return isActiveNow;
			});
			//The stream looks at the user after each line. Its last look at the first "up to N" is before the absence, or it would notice that.
			WaitUntil(() => apiEventStream.IsConnected && Volatile.Read(ref isLooked),"connected");
			Office office=new Office(_clock) { MillisecondsRead=0 };
			using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(DescribeDay(),office.ReadAsync,x => { },x => x(),apiEventStream,_clock,x => { });
			apiScreenRefresh.Start();
			WaitUntil(() => apiScreenRefresh.Shows!=null && !apiScreenRefresh.Freshness.IsOutOfDate,"open");
			_clock.Advance(TimeSpan.FromSeconds(1));
			Volatile.Write(ref isActive,false);
			apiScreenRefresh.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			Thread.Sleep(20);
			Assert.IsTrue(apiScreenRefresh.Freshness.IsOutOfDate);
			Volatile.Write(ref isActive,true);
			_clock.Advance(TimeSpan.FromSeconds(5));
			WaitUntil(() => !apiScreenRefresh.Freshness.IsOutOfDate,"asked");
			Assert.HasCount(1,followedEventsApi.GetOpened());
		}

		[TestMethod]
		public void RefreshAsksForTheWhole() {
			using Rig rig=new Rig(_clock).Open();
			rig.Screen.Refresh();//within the second after the last question
			rig.WaitForQuestions(2);
			Assert.IsFalse(rig.ListQuestions[1].IsVersionAllowed);
			Assert.AreEqual(ApiScreenWhy.Person,rig.ListQuestions[1].Why);
			WaitUntil(() => !rig.Screen.Freshness.IsOutOfDate,"at rest");
			//"Unchanged" leaves the picture and raises the number; the patients stay the same.
			rig.FuncAnswer=x => new ApiScreenAnswer<string>(new ApiAsOf("s1",102),null);
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Happens(101);
			WaitUntil(() => rig.Screen.Shows!.Value.Num==102,"102");
			Assert.HasCount(2,rig.ListDrawn);
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Happens(103,patNum:8);
			rig.WaitForQuestions(3);
		}

		[TestMethod]
		public void AFailureKeepsWhatWasAsked() {
			using Rig rig=new Rig(_clock);
			Func<ApiScreenQuestion,ApiScreenAnswer<string>?> funcAnswer=rig.FuncAnswer;
			rig.FuncAnswer=x => throw new InvalidOperationException("Synthetic Patient");
			rig.Screen.Start();
			rig.WaitForQuestions(0);
			WaitUntil(() => rig.ListLog.Count==1,"logged");
			Assert.AreEqual("Events: a screen could not read again: InvalidOperationException",rig.ListLog[0]);
			rig.FuncAnswer=funcAnswer;
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForQuestions(1);
			Assert.AreEqual(ApiScreenWhy.Opened,rig.ListQuestions[0].Why,"Still the opening: it is written in the audit trail as one.");
		}

		[TestMethod]
		public void AClosedScreenAsksAndDrawsNothing() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(false);
			rig.Hold=manualResetEventSlim;
			rig.Happens(101);
			rig.WaitForQuestions(2);
			rig.Screen.Dispose();
			rig.Screen.Dispose();
			manualResetEventSlim.Set();
			rig.Happens(102);
			rig.Screen.Refresh();
			_clock.Advance(TimeSpan.FromMinutes(5));
			rig.WaitForQuestions(2);
			Assert.HasCount(1,rig.ListDrawn);
		}

		[TestMethod]
		public void TypingIsNotDisturbedAndNothingIsLost() {
			using Rig rig=new Rig(_clock).Open();
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.Screen.Freshness.IsEditing=true;
			rig.Num=101;
			rig.Happens(101);
			_clock.Advance(TimeSpan.FromMinutes(5));
			rig.WaitForQuestions(1);
			Assert.IsTrue(rig.Screen.Freshness.IsChangedElsewhere);
			rig.Screen.Freshness.IsEditing=false;
			rig.Screen.Check();
			rig.WaitForQuestions(2);
		}

		#region The budgets (1.2)
		///<summary>The other computer: writes, and the event follows; a read has what was written before it began.</summary>
		private sealed class Office {
			private readonly object _lock=new object();
			private readonly TimeProvider _timeProvider;
			private readonly List<(long num,long timestamp)> _listWaiting=new List<(long num,long timestamp)>();
			public readonly List<TimeSpan> ListDelays=new List<TimeSpan>();
			public long Num=100;
			public int CountReads;
			public int MillisecondsRead=30;
			///<summary>For a clock that stands still: the answer comes when that clock has come so far, and this is it on its way.</summary>
			public Task? TaskByClock;
			public bool IsReadByClock;

			public Office(TimeProvider timeProvider) {
				_timeProvider=timeProvider;
			}

			public long Save(Action<long> actionSend) {
				lock(_lock) {
					Num++;
					_listWaiting.Add((Num,_timeProvider.GetTimestamp()));
					actionSend(Num);
					return Num;
				}
			}

			public async System.Threading.Tasks.Task<ApiScreenAnswer<string>?> ReadAsync(ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
				long num;
				lock(_lock) {
					num=Num;
					CountReads++;
				}
				Task task=Task.Delay(TimeSpan.FromMilliseconds(MillisecondsRead),IsReadByClock ? _timeProvider : TimeProvider.System,cancellationToken);
				Volatile.Write(ref TaskByClock,task);
				await task;
				return new ApiScreenAnswer<string>(new ApiAsOf("s1",num),num.ToString());
			}

			public void Draw(string text) {
				lock(_lock) {
					long num=long.Parse(text);
					ListDelays.AddRange(_listWaiting.Where(x => x.num<=num).Select(x => _timeProvider.GetElapsedTime(x.timestamp)));
					_listWaiting.RemoveAll(x => x.num<=num);
				}
			}

			public bool IsAllShown {
				get {
					lock(_lock) {
						return _listWaiting.Count==0;
					}
				}
			}
		}

		private static ApiScreenDescription DescribeDay() {
			return new ApiScreenDescription("a day",new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.Day,"appointment.*") },isByDate:true),new ApiScreenScope(dateFirst:new DateTime(2026,12,10)),TimeZoneInfo.Utc);
		}

		///<summary>The program's own part of the budget, from the event to the drawn screen: two thousand changes of another computer at any moment, by a clock that stands still while the computer works. A busy computer
		///changes nothing here, and a wait that the program adds is seen at once. What it may take is known: a change that comes alone is asked for at once, and any other when the second since the last question is over.</summary>
		[TestMethod]
		public void Budget_AnotherComputersChangeIsShownWithinASecondOrTwo() {
			TimeSpan timeSpanRead=TimeSpan.FromMilliseconds(30);
			using ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),_clock,isPosition:true,x => { });
			apiEventStream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
			Office office=new Office(_clock) { IsReadByClock=true,MillisecondsRead=(int)timeSpanRead.TotalMilliseconds };
			System.Collections.Concurrent.ConcurrentQueue<Action> concurrentQueue=new System.Collections.Concurrent.ConcurrentQueue<Action>();//what the window's thread, which is this one, has to do
			using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(DescribeDay(),office.ReadAsync,office.Draw,concurrentQueue.Enqueue,apiEventStream,_clock,x => { });
			//Until the clock may go on: no question is on its way to the office, and no answer to the window.
			void Settle() {
				WaitUntil(() => {
					while(concurrentQueue.TryDequeue(out Action? action)) {
						action();
					}
					bool isAsking=apiScreenRefresh.Freshness.IsOutOfDate && apiScreenRefresh.Freshness.GetWait()==null;
					return !isAsking || Volatile.Read(ref office.TaskByClock)?.IsCompleted==false;
				},"settled");
			}
			void Pass(int milliseconds) {
				for(int i=0;i<milliseconds;i++) {
					_clock.Advance(TimeSpan.FromMilliseconds(1));
					Settle();
				}
			}
			apiScreenRefresh.Start();
			Settle();
			Pass(3000);
			Assert.IsNotNull(apiScreenRefresh.Shows);
			office.CountReads=0;
			long timestampStart=_clock.GetTimestamp();
			Random random=new Random(20261229);
			List<TimeSpan> listDelaysAlone=new List<TimeSpan>();
			for(int i=0;i<2000;i++) {
				office.Save(num => {
					ApiEvent apiEvent=new ApiEvent { EventNum=num,Type="appointment.updated",Days=new[] { new DateTime(2026,12,i%3==0 ? 10 : 9),new DateTime(2026,12,10) } };
					Assert.IsTrue(apiEventStream.History.Add(apiEvent,out _));
					apiScreenRefresh.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				});
				Settle();
				if(i%50==0) {//nothing for a while: the first of these has it before it, too
					Pass(i==0 ? 100 : 1100);
					Pass(1100);
					office.Save(num => {
						ApiEvent apiEvent=new ApiEvent { EventNum=num,Type="appointment.updated",Days=new[] { new DateTime(2026,12,10) } };
						Assert.IsTrue(apiEventStream.History.Add(apiEvent,out _));
						apiScreenRefresh.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
					});
					Settle();
					Pass(100);
					Assert.IsTrue(office.IsAllShown);
					listDelaysAlone.Add(office.ListDelays.Last());
				}
				Pass(random.Next(0,random.Next(2)==0 ? 30 : 250));
			}
			Pass(1100);
			Assert.IsTrue(office.IsAllShown);
			double secondsAll=_clock.GetElapsedTime(timestampStart).TotalSeconds;
			List<TimeSpan> listDelays=office.ListDelays.OrderBy(x => x).ToList();
			Console.WriteLine(listDelays.Count+" changes in "+secondsAll.ToString("0")+" seconds, "+office.CountReads+" reads; seconds in 50 of 100: "+listDelays[listDelays.Count/2].TotalSeconds.ToString("0.000")
				+", in 95: "+listDelays[listDelays.Count*95/100].TotalSeconds.ToString("0.000")+", longest "+listDelays.Last().TotalSeconds.ToString("0.000"));
			Assert.HasCount(2040,listDelays);
			Assert.IsTrue(listDelaysAlone.TrueForAll(x => x==timeSpanRead),"Alone: asked for at once.");
			Assert.IsLessThanOrEqualTo(ApiFreshness.GapForEvents+timeSpanRead,listDelays.Last(),"Any other: when the second since the last question is over.");
			Assert.IsLessThanOrEqualTo(TimeSpan.FromSeconds(1),ApiFreshness.GapForEvents,"What is left of the 2 seconds is for the network, the API and the drawing.");
			Assert.IsLessThanOrEqualTo(0.6,listDelays[listDelays.Count/2].TotalSeconds);
			Assert.IsLessThanOrEqualTo(secondsAll+1,office.CountReads);
		}

		///<summary>Two hundred changes of another computer, at any moment, through the real transport and in real time. Each is shown, the last one too, after which nothing more is sent; and the program asks no more than once a
		///second. The times are the computer's as well as the program's: they are held to the budget where times are measured (OPMS_PERF, a quiet computer), and written always.</summary>
		[TestMethod]
		public void AnotherComputersChangesAreAllShown_ThroughTheRealTransport() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeEventsApi fakeEventsApi=new FakeEventsApi();
			fakeApiServer.Events=fakeEventsApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			using ApiEventStream apiEventStream=new ApiEventStream(apiSession.OpenEventsAsync,TimeProvider.System,isPosition:true,x => { });
			Office office=new Office(TimeProvider.System);
			using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(DescribeDay(),office.ReadAsync,office.Draw,x => x(),apiEventStream,TimeProvider.System,x => { });
			apiEventStream.Start(() => true);
			Assert.IsTrue(fakeEventsApi.WaitForConnection(1,TimeSpan.FromSeconds(10)));
			FakeEventsApi.FakeEventConnection fakeEventConnection=fakeEventsApi.GetConnections().Single();
			Assert.AreEqual("true",fakeEventConnection.Position);
			Assert.AreEqual("",fakeEventConnection.Types);
			fakeEventsApi.SendPosition("s1",100);
			apiScreenRefresh.Start();
			WaitUntil(() => apiScreenRefresh.Shows!=null,"open");
			Random random=new Random(20261227);
			long timestampStart=TimeProvider.System.GetTimestamp();
			using Timer timer=new Timer(x => fakeEventsApi.SendPosition("s1",Volatile.Read(ref office.Num)),null,5000,5000);
			for(int i=0;i<200;i++) {
				office.Save(num => fakeEventsApi.Send(num,"appointment.updated",days:new[] { i%3==0 ? "2026-12-10" : "2026-12-09","2026-12-10" }));
				Thread.Sleep(random.Next(0,random.Next(2)==0 ? 30 : 250));
			}
			timer.Change(Timeout.Infinite,Timeout.Infinite);//a line that waits in a buffer for the next one is not pushed out by it
			WaitUntil(() => office.IsAllShown,"all shown");
			double secondsAll=TimeProvider.System.GetElapsedTime(timestampStart).TotalSeconds;
			List<double> listSeconds=office.ListDelays.Select(x => x.TotalSeconds).OrderBy(x => x).ToList();
			Console.WriteLine("200 changes, "+office.CountReads+" reads; seconds in 50 of 100: "+listSeconds[99].ToString("0.00")+", in 95: "+listSeconds[189].ToString("0.00")+", longest "+listSeconds[199].ToString("0.00"));
			Assert.HasCount(200,listSeconds);
			Assert.IsLessThanOrEqualTo(secondsAll+2,office.CountReads);
			if(Environment.GetEnvironmentVariable("OPMS_PERF")=="1") {
				Assert.IsLessThanOrEqualTo(1.0,listSeconds[99]);
				Assert.IsLessThanOrEqualTo(2.0,listSeconds[189]);
			}
		}

		///<summary>The cable is out for a minute, three times: nobody is told. The clock runs five times as fast.</summary>
		[TestMethod]
		public void Budget_ACutIsNoticedWithin15SecondsAndRight2SecondsAfter() {
			QuickClock quickClock=new QuickClock(5);
			FollowedEventsApi followedEventsApi=new FollowedEventsApi(quickClock) { Num=100 };
			using ApiEventStream apiEventStream=new ApiEventStream(followedEventsApi.OpenAsync,quickClock,isPosition:true,x => { });
			Office office=new Office(quickClock) { MillisecondsRead=20 };//100 ms of the quick clock
			bool isAway=false;
			using ApiScreenRefresh<string> apiScreenRefresh=new ApiScreenRefresh<string>(DescribeDay(),(x,y) => Volatile.Read(ref isAway) ? throw new System.Net.Http.HttpRequestException("Away.") : office.ReadAsync(x,y),
				office.Draw,x => x(),apiEventStream,quickClock,x => { });
			using ITimer timer=quickClock.CreateTimer(x => followedEventsApi.SendPosition(),null,TimeSpan.FromSeconds(5),TimeSpan.FromSeconds(5));
			apiEventStream.Start(() => true);
			apiScreenRefresh.Start();
			WaitUntil(() => apiScreenRefresh.Shows!=null && apiEventStream.IsConnected,"open");
			for(int round=0;round<3;round++) {
				Thread.Sleep(2000+round*370);//so that the first attempt after the cut is made at once, and the cut comes at another moment between two signs
				long timestampCut=quickClock.GetTimestamp();
				Volatile.Write(ref isAway,true);
				followedEventsApi.Cut();
				office.Save(num => Assert.AreEqual(num,followedEventsApi.Change("appointment.updated")));
				WaitUntil(() => !apiEventStream.IsConnected,"noticed");
				double secondsNoticed=quickClock.GetElapsedTime(timestampCut).TotalSeconds;
				Assert.IsFalse(office.IsAllShown);
				while(quickClock.GetElapsedTime(timestampCut)<TimeSpan.FromSeconds(60)) {//12 real seconds less what noticing took: longer than WaitUntil allows when it was noticed early
					Thread.Sleep(2);
				}
				Volatile.Write(ref isAway,false);
				followedEventsApi.IsAway=false;
				long timestampBack=quickClock.GetTimestamp();
				WaitUntil(() => office.IsAllShown,"right again");
				double secondsRight=quickClock.GetElapsedTime(timestampBack).TotalSeconds;
				Console.WriteLine("noticed after "+secondsNoticed.ToString("0.0")+" s, right "+secondsRight.ToString("0.0")+" s after the connection was back");
				//The exact 15 seconds are tested with a clock that the test moves (Stream_NoticesACutAfterThreeSignsMissed). Here time is real and five times as fast, so a busy computer that is late by
				//0.4 seconds adds 2: the budget is held to where times are measured (OPMS_PERF, a quiet computer), and an ordinary run allows one real second more.
				double secondsBusy=Environment.GetEnvironmentVariable("OPMS_PERF")=="1" ? 0 : 5;
				Assert.IsLessThanOrEqualTo(15.5+secondsBusy,secondsNoticed,"15 seconds, and what the timers of a busy computer add at five times the speed.");
				Assert.IsLessThanOrEqualTo(2.0+secondsBusy,secondsRight);
			}
		}
		#endregion
	}
}
