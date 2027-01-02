// READS-TASKS, piece B2 (docs/port-notes/READS-TASKS.md, 6.3): the user's tasks kept by the events: what is asked for and how often, what is held afterwards, and what pops up. On a clock that the test
// moves; no window and no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MyTasksTests {
		private const long LIST_MINE=11;
		private const long LIST_ABOVE=3;
		private const long LIST_OTHER=77;

		[TestInitialize]
		public void TestInitialize() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		private static B.Task MakeTask(long taskNum,Action<B.Task>? action=null) {
			B.Task task=new B.Task { TaskNum=taskNum,TaskListNum=LIST_MINE,UserNum=8,Descript="Example "+taskNum };
			action?.Invoke(task);
			return task;
		}

		private static B.Task MakeReminder(long taskNum,DateTime dateTimeDue) {
			return MakeTask(taskNum,x => { x.ReminderGroupId="g"+taskNum; x.ReminderType=B.TaskReminderType.Once; x.DateTimeEntry=dateTimeDue; });
		}

		///<summary>A service in memory, the stream, and the follower between them.</summary>
		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly ApiEventStream Stream;
			public readonly MyTasksFollower Follower;
			public readonly Dictionary<long,B.Task> DictStored=new Dictionary<long,B.Task>();
			public readonly List<MyTasksQuestion> ListAsked=new List<MyTasksQuestion>();
			public readonly List<MyTasksNews> ListNews=new List<MyTasksNews>();
			public long Num=100;
			///<summary>The answer says it is so much older than it should be.</summary>
			public long CountBehind;
			public bool IsAway;
			///<summary>Called while a question is on its way.</summary>
			public Action? ActionAsked;

			public Rig(params B.Task[] arrayTasks) {
				foreach(B.Task task in arrayTasks) {
					DictStored[task.TaskNum]=task;
				}
				Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,x => { });
				Stream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
				Follower=new MyTasksFollower(0,TasksKit.UserNumMe,ReadAsync,x => { lock(ListNews) { ListNews.Add(x); } },x => x(),Stream,Clock,x => { });
			}

			private System.Threading.Tasks.Task<MyTasksAnswer> ReadAsync(MyTasksQuestion myTasksQuestion,CancellationToken cancellationToken) {
				ApiAsOf asOf=new ApiAsOf("s1",Num-CountBehind);
				JsonObject jsonObject=new JsonObject { ["BlockedMakesSound"]=false,["TaskListNums"]=FakeTasksApi.ToArray(new[] { LIST_MINE }),
					["Items"]=new JsonArray(DictStored.Values.Where(x => myTasksQuestion.TaskNums?.Contains(x.TaskNum)!=false).Select(x => (JsonNode?)MakeItem(x)).ToArray()) };
				Action? action=ActionAsked;
				ActionAsked=null;
				action?.Invoke();
				lock(ListAsked) {
					ListAsked.Add(myTasksQuestion);
				}
				if(IsAway) {
					throw new ApiException("getMyTasks",0,"no_answer","r","No",null,null);
				}
				return System.Threading.Tasks.Task.FromResult(TaskReads.ReadAnswer(asOf,FakeTasksApi.FromNetwork(jsonObject)));
			}

			private static JsonObject MakeItem(B.Task task) {
				bool isNew=task.TaskStatus==B.TaskStatusEnum.New;
				return new JsonObject { ["Task"]=TasksKit.ToJson(task),["TaskETag"]="\"a\"",["IsUnread"]=isNew,["IsNew"]=isNew,["LastNoteUserNum"]=null,["IsListBlocked"]=false,["IsListArchived"]=false };
			}

			///<summary>Everything was read once, and a next call may be made.</summary>
			public Rig Open() {
				Follower.Start();
				WaitForCalls(1);
				WaitForNews(1);
				Clock.Advance(TimeSpan.FromSeconds(10));
				return this;
			}

			///<summary>A change with its event; lists: the task's, with those above it.</summary>
			public void Happens(string type,long? key,long[]? lists,long? userNum=null) {
				ApiEvent apiEvent=new ApiEvent { EventNum=++Num,Type=type,Key=key,TaskListNums=lists,UserNum=userNum };
				Stream.History.Add(apiEvent,out _);
				Follower.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
			}

			///<summary>Exactly so many, also a little later.</summary>
			public void WaitForCalls(int count) {
				WaitUntil(() => { lock(ListAsked) { return ListAsked.Count>=count; } },"call "+count);
				Thread.Sleep(30);
				Assert.AreEqual(count,ListAsked.Count);
			}

			public MyTasksNews WaitForNews(int count) {
				WaitUntil(() => { lock(ListNews) { return ListNews.Count>=count; } },"news "+count);
				return ListNews[count-1];
			}

			public string GetHeld() {
				lock(ListNews) {//the next news can be added at this moment
					return string.Join(",",ListNews.Last().Tasks.Select(x => x.TaskNum));
				}
			}

			public string GetPopups() {
				lock(ListNews) {
					return string.Join(" ",ListNews.Select(x => string.Join(",",x.Popups.Select(y => y.TaskNum))).Where(x => x!=""));
				}
			}

			public string GetNumbersAsked(int index) => ListAsked[index].TaskNums==null ? "all" : string.Join(",",ListAsked[index].TaskNums!);

			public void Dispose() {
				Follower.Dispose();
				Stream.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(func,TimeSpan.FromSeconds(10)),"Waited for "+what+".");
		}

		[TestMethod]
		public void TheStart_IsOneCall_AndPopsUpNothingByItself() {
			using Rig rig=new Rig(MakeTask(31),MakeTask(32));
			Assert.IsFalse(rig.Follower.IsSettled);
			rig.Open();
			Assert.AreEqual("all",rig.GetNumbersAsked(0));
			Assert.IsFalse(rig.ListAsked[0].IsBackground,"somebody signed in");
			Assert.IsTrue(rig.ListNews[0].IsFirst);
			Assert.AreEqual("31,32",rig.GetHeld());
			Assert.AreEqual("",rig.GetPopups());
			Assert.IsTrue(rig.Follower.IsSettled);
			rig.Clock.Advance(TimeSpan.FromHours(3));
			rig.WaitForCalls(1);
		}

		[TestMethod]
		public void ThreeEventsAtOnce_AreOneCallWithThreeNumbers() {
			using Rig rig=new Rig(MakeTask(31),MakeTask(32)).Open();
			rig.Happens("task.updated",31,new[] { LIST_MINE,LIST_ABOVE });//the first at once
			rig.WaitForCalls(2);
			rig.DictStored[33]=MakeTask(33);
			rig.DictStored.Remove(32);//done
			rig.Happens("task.popup",33,new[] { LIST_MINE });
			rig.Happens("task.updated",32,new[] { LIST_MINE });
			rig.Happens("task.unread.updated",33,new[] { LIST_MINE });
			rig.Happens("task.deleted",34,new[] { LIST_MINE });
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForCalls(3);
			rig.WaitForNews(3);
			Assert.AreEqual("31",rig.GetNumbersAsked(1));
			Assert.AreEqual("32,33,34",rig.GetNumbersAsked(2));
			Assert.IsTrue(rig.ListAsked[2].IsBackground);
			Assert.AreEqual("31,33",rig.GetHeld());
			Assert.AreEqual("33",rig.GetPopups(),"also when a mark follows the event that pops it up");
			rig.Clock.Advance(TimeSpan.FromMinutes(5));
			rig.WaitForCalls(3);
		}

		///<summary>The old list and the new one stand in the event of a task that was moved.</summary>
		[TestMethod]
		public void AnotherList_CostsNothing_AndATaskThatWasMovedGoesOrComes() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			rig.Happens("task.updated",40,new[] { LIST_OTHER });
			rig.Happens("task.popup",40,new[] { LIST_OTHER,LIST_ABOVE });
			rig.Happens("appointment.updated",5,null);
			rig.WaitForCalls(1);
			rig.DictStored.Clear();
			rig.DictStored[40]=MakeTask(40);
			rig.Happens("task.updated",31,new[] { LIST_MINE,LIST_OTHER });
			rig.Happens("task.updated",40,new[] { LIST_OTHER,LIST_MINE });
			rig.Clock.Advance(TimeSpan.FromSeconds(2));
			WaitUntil(() => rig.GetHeld()=="40","the other task");
			Assert.AreEqual("",rig.GetPopups());
		}

		[TestMethod]
		public void WhatDecidesWhichTasksTheseAre_AsksForAll() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			int count=1;
			void Expect(string what,Action action) {
				action();
				rig.Clock.Advance(TimeSpan.FromSeconds(2));
				rig.WaitForCalls(++count);
				rig.WaitForNews(count);
				Assert.AreEqual("all",rig.GetNumbersAsked(count-1),what);
			}
			Expect("the user follows a list",() => rig.Happens("tasksubscription.created",1,null,TasksKit.UserNumMe));
			Expect("a list",() => rig.Happens("tasklist.updated",9,new[] { LIST_OTHER }));
			Expect("rights",() => rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Rights)));
			Expect("a preference",() => rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Preferences,preferences:new[] { "TasksNewTrackedByUser" })));
			rig.Happens("tasksubscription.created",1,null,TasksKit.UserNumMe+1);
			rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Preferences,preferences:new[] { "PracticeTitle" }));
			rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.WaitForCalls(count);
			Assert.IsTrue(rig.ListNews.Skip(1).All(x => !x.IsFirst));
		}

		[TestMethod]
		public void AnAnswerFromBeforeTheEvent_IsNotTaken_AndAskedForAgain() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			rig.CountBehind=1;
			rig.Happens("task.popup",31,new[] { LIST_MINE });
			rig.WaitForCalls(2);
			Assert.AreEqual(1,rig.ListNews.Count);
			Assert.IsFalse(rig.Follower.IsSettled);
			rig.CountBehind=0;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForNews(2);
			rig.WaitForCalls(3);
			Assert.AreEqual("31",rig.GetPopups());
		}

		[TestMethod]
		public void AnEventWhileARead_IsNotLost() {
			using Rig rig=new Rig(MakeTask(31));
			rig.ActionAsked=() => {
				rig.DictStored[32]=MakeTask(32);
				rig.Happens("task.popup",32,new[] { LIST_MINE });
			};
			rig.Follower.Start();
			rig.WaitForNews(1);
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForNews(2);
			rig.WaitForCalls(2);
			Assert.AreEqual("32",rig.GetNumbersAsked(1));
			Assert.AreEqual("31,32",rig.GetHeld());
			Assert.AreEqual("32",rig.GetPopups());
		}

		///<summary>What was never told is found when everything is read again: a new task that was not there pops up, and nothing that was there does so twice.</summary>
		[TestMethod]
		public void AfterLostEvents_WhatCameMeanwhilePopsUpOnce() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			rig.DictStored[32]=MakeTask(32);
			rig.DictStored[33]=MakeTask(33,x => x.TaskStatus=B.TaskStatusEnum.Viewed);
			rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			rig.WaitForNews(2);
			Assert.AreEqual("31,32,33",rig.GetHeld());
			Assert.AreEqual("32",rig.GetPopups());
			rig.Clock.Advance(TimeSpan.FromSeconds(2));
			rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			rig.WaitForNews(3);
			Assert.AreEqual("32",rig.GetPopups());
		}

		[TestMethod]
		public void WhileTheApiIsAway_WhatIsHeldStays_AndItIsAskedMoreAndMoreSeldom() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			rig.IsAway=true;
			rig.Happens("task.updated",31,new[] { LIST_MINE });
			rig.WaitForCalls(2);
			WaitUntil(() => rig.Follower.IsSettled,"what is held counts");
			for(int i=0;i<120;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
				Thread.Sleep(2);
			}
			Assert.IsTrue(rig.ListAsked.Count<=9,"In two minutes: "+rig.ListAsked.Count);
			Assert.AreEqual(1,rig.ListNews.Count);
			rig.IsAway=false;
			rig.Follower.Hear(new ApiEventNews(ApiEventNewsKind.Connected));
			rig.Clock.Advance(TimeSpan.FromSeconds(2));
			rig.WaitForNews(2);
		}

		[TestMethod]
		public void AnotherClinic_IsAskedForAtOnce_AndIsAFirstAnswerAgain() {
			using Rig rig=new Rig(MakeTask(31)).Open();
			Assert.IsFalse(rig.Follower.SetClinic(0));
			Assert.IsTrue(rig.Follower.SetClinic(4));
			rig.WaitForNews(2);
			rig.WaitForCalls(2);
			Assert.AreEqual(4,rig.ListAsked[1].ClinicNum);
			Assert.IsNull(rig.ListAsked[1].TaskNums);
			Assert.IsTrue(rig.ListNews[1].IsFirst);
		}

		[TestMethod]
		public void AfterTheSignInEnds_NothingIsAsked() {
			Rig rig=new Rig(MakeTask(31)).Open();
			Assert.AreEqual(1,rig.Stream.CountFollowers);
			rig.Dispose();
			Assert.AreEqual(0,rig.Stream.CountFollowers);
			rig.Happens("task.popup",31,new[] { LIST_MINE });
			rig.Clock.Advance(TimeSpan.FromSeconds(10));
			rig.WaitForCalls(1);
		}

		#region What the window shows of it
		[TestMethod]
		public void TheFigureAndTheReminders_ComeFromWhatIsHeld() {
			DateTime dateTimeNow=new DateTime(2026,3,4,9,30,0);
			B.Task[] arrayTasks=new[] { MakeTask(31),MakeTask(32,x => x.TaskStatus=B.TaskStatusEnum.Viewed),MakeReminder(33,dateTimeNow.AddHours(-1)),MakeReminder(34,dateTimeNow.AddHours(1)) };
			MyTasksShown myTasksShown=MyTasksShown.Make(arrayTasks,isTrackedByUser:false,isRepeating:false,dateTimeNow);
			CollectionAssert.AreEqual(new long[] { 31 },myTasksShown.TaskNumsNew);
			CollectionAssert.AreEqual(new long[] { 33,34 },myTasksShown.Reminders.Select(x => x.TaskNum).ToArray());
			myTasksShown=MyTasksShown.Make(arrayTasks,isTrackedByUser:false,isRepeating:true,dateTimeNow);
			CollectionAssert.AreEqual(new long[] { 31,33 },myTasksShown.TaskNumsNew,"with repeating tasks a reminder is a task from its time on");
			Assert.AreEqual(0,myTasksShown.Reminders.Count);
			arrayTasks[1].IsUnread=true;
			CollectionAssert.AreEqual(new long[] { 32 },MyTasksShown.Make(arrayTasks,isTrackedByUser:true,isRepeating:false,dateTimeNow).TaskNumsNew);
		}

		[TestMethod]
		public void ATaskOfAnArchivedList_CountsNowhere() {
			JsonObject jsonObjectItem=new JsonObject { ["Task"]=TasksKit.ToJson(MakeTask(31)),["TaskETag"]="\"a\"",["IsUnread"]=true,["IsNew"]=true,["LastNoteUserNum"]=null,["IsListBlocked"]=false,
				["IsListArchived"]=true };
			MyTasksAnswer myTasksAnswer=TaskReads.ReadAnswer(new ApiAsOf("s1",1),FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(jsonObjectItem),["BlockedMakesSound"]=false,
				["TaskListNums"]=new JsonArray() }));
			Assert.AreEqual(1,myTasksAnswer.Tasks.Count);
			Assert.AreEqual(0,MyTasksShown.Make(myTasksAnswer.Tasks,isTrackedByUser:false,isRepeating:false,DateTime.Now).TaskNumsNew.Count);
		}

		///<summary>A reminder pops up at its time from what is held, without a question; after the computer slept once.</summary>
		[TestMethod]
		public void AReminder_PopsUpAtItsTime_WithoutACall_AlsoAfterTheComputerSlept() {
			DateTime dateTimeNow=new DateTime(2026,3,4,9,30,0);
			B.TaskReminderCatchUp taskReminderCatchUp=new B.TaskReminderCatchUp();
			using Rig rig=new Rig(MakeReminder(33,dateTimeNow.AddMinutes(1)),MakeReminder(34,dateTimeNow.AddMinutes(30))).Open();
			taskReminderCatchUp.Start(dateTimeNow,Array.Empty<B.Task>());
			string GetDue(DateTime dateTime) => string.Join(",",taskReminderCatchUp.GetDue(MyTasksShown.Make(rig.ListNews.Last().Tasks,false,false,dateTime).Reminders,dateTime,6,false).Select(x => x.TaskNum));
			Assert.AreEqual("",GetDue(dateTimeNow.AddSeconds(55)));
			Assert.AreEqual("33",GetDue(dateTimeNow.AddSeconds(61)));
			Assert.AreEqual("34",GetDue(dateTimeNow.AddHours(8)));
			Assert.AreEqual("",GetDue(dateTimeNow.AddHours(9)));
			rig.WaitForCalls(1);
		}
		#endregion What the window shows of it

		[TestMethod]
		public void TheQuestionAsItGoesOut() {
			using TasksKit tasksKit=new TasksKit();
			tasksKit.Server.AsOf="s1.100";
			tasksKit.Api.Documents["/tasks/Mine"]=new JsonObject { ["Items"]=new JsonArray(),["BlockedMakesSound"]=true,["TaskListNums"]=new JsonArray(11) };
			MyTasksAnswer myTasksAnswer=TaskReads.ReadMyTasksAsync(new MyTasksQuestion(0,null,isBackground:false),CancellationToken.None).GetAwaiter().GetResult();
			tasksKit.AssertRequests("GET /tasks/Mine");
			Assert.AreEqual(new ApiAsOf("s1",100),myTasksAnswer.AsOf);
			CollectionAssert.AreEqual(new long[] { 11 },myTasksAnswer.TaskListNums!.ToArray());
			TaskReads.ReadMyTasksAsync(new MyTasksQuestion(0,new long[] { 31,32 },isBackground:true),CancellationToken.None).GetAwaiter().GetResult();
			tasksKit.AssertRequests("GET /tasks/Mine?TaskNums=31,32");
			tasksKit.Api.Documents["/tasks/Mine"].Remove("TaskListNums");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => TaskReads.ReadMyTasksAsync(new MyTasksQuestion(0,null,false),CancellationToken.None).GetAwaiter().GetResult()).Code,
				"not taken for no list: nothing would be heard any more");
		}

		///<summary>Switched off, as before version 1.0: the main window does as it did then.</summary>
		[TestMethod]
		public void OffInThisBuild() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.IsFalse(TaskReads.IsOn());
		}
	}
}
