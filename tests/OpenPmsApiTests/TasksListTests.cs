// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 11): task lists, subscriptions, the older repeating tasks and the history through the OpenPMS API; the user's
// tasks at start-up and on an event, and a pop-up once. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TasksListTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.ServeCreate<B.TaskList>(ApiOperations.CreateTaskList);
			_kit.ServeRow<B.TaskList>(ApiOperations.UpdateTaskList);
			_kit.ServeDelete<B.TaskList>(ApiOperations.DeleteTaskList);
			foreach(ApiOperation apiOperation in new[] { ApiOperations.MoveTaskList,ApiOperations.ArchiveTaskList,ApiOperations.UnarchiveTaskList }) {
				_kit.Api.Serve(apiOperation,call => {
					JsonObject row=_kit.Api.Documents["/tasklists/"+call.Values[0]];
					TasksKit.Take(row,call.Body);
					row["TaskListStatus"]=apiOperation==ApiOperations.ArchiveTaskList ? "Archived" : "Active";
					return row.DeepClone();
				});
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private B.TaskList StoredList(Action<B.TaskList>? action=null) {
			B.TaskList taskList=new B.TaskList { TaskListNum=11,Descript="Front desk",Parent=3 };
			action?.Invoke(taskList);
			_kit.Store(taskList);
			return taskList;
		}

		#region Lists
		[TestMethod]
		public void AList_IsAddedChangedMovedArchivedAndDeleted() {
			B.TaskList taskList=new B.TaskList { Descript="Front desk",Parent=3 };
			B.TaskLists.Insert(taskList);
			Assert.AreEqual(901,taskList.TaskListNum);
			Assert.IsFalse(_kit.GetBody().ContainsKey("DateTimeEntry"),"the server's");
			taskList=StoredList();
			B.TaskList taskListOld=taskList.Copy();
			taskList.Descript="Reception";
			_kit.TakeRequests();
			B.TaskLists.Update(taskList,taskListOld);
			_kit.AssertBody("{'Descript':'Reception'}");
			_kit.AssertRequests("GET /tasklists/11","PUT /tasklists/11");
			B.TaskLists.Update(taskList,taskListOld);//its answer was lost: it is as it was to be
			_kit.AssertRequests("GET /tasklists/11");
			taskList.Parent=0;
			TaskListSaves.Move(taskList,taskList,3,isClearingDates:true);
			_kit.AssertBody("{'Parent':null,'FromParent':3,'DateTL':null,'DateType':'None','IsRepeating':false,'ClearDates':true}");
			_kit.TakeRequests();
			B.TaskLists.Archive(taskList);
			Assert.AreEqual(B.TaskListStatusEnum.Archived,taskList.TaskListStatus);
			B.TaskLists.Unarchive(taskList);
			_kit.AssertRequests("POST /tasklists/11/Archive","POST /tasklists/11/Unarchive");
			B.TaskLists.Delete(taskList);
			_kit.AssertRequests("GET /tasklists/11","DELETE /tasklists/11");
		}

		///<summary>No answer came, and the user pastes, moves or copies again: the same request goes with the same key, so nothing is there twice. After an answer the next one is another.</summary>
		[TestMethod]
		public void AfterALostAnswer_ThePasteTheMoveAndTheCopy_AreKnownAgain() {
			B.TaskList taskListClip=StoredList();
			B.TaskList taskListNew=taskListClip.Copy();
			taskListNew.Parent=0;
			_kit.Api.Serve(ApiOperations.CopyTask,call => TasksKit.ToJson(new B.Task { TaskNum=99,Descript="Copy" }));
			_kit.Api.Serve(ApiOperations.CopyAlertCategory,call => new JsonObject { ["AlertCategoryNum"]=6,["Description"]="Clinical(Copy)",["InternalName"]="",["IsHQCategory"]=false });
			B.Task taskClip=new B.Task { TaskNum=31 };
			object savedCopy=new object();
			foreach(Action action in new Action[] { () => TaskListSaves.Move(taskListClip,taskListNew.Copy(),3,isClearingDates:false),() => TaskSaves.Copy(taskClip,new B.Task { TaskListNum=14 }),
				() => AlertSaves.CopyCategory(savedCopy,5) })
			{
				_kit.Server.ClearRequests();
				_kit.Api.CountAnswersToLose=10;
				Assert.Throws<ApiException>(action);
				_kit.Api.CountAnswersToLose=0;
				action();
				List<string> listKeys=_kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).ToList();
				Assert.AreEqual(1,listKeys.Distinct().Count(),"one save, however often it was sent");
				action();
				Assert.AreNotEqual(listKeys[0],_kit.Server.GetRequests().Last(x => x.Method=="POST").GetHeader("Idempotency-Key"),"another paste");
			}
		}

		[TestMethod]
		public void AListSomeoneElseChanged_IsRefused_AndItsPlaceIsNotAChange() {
			B.TaskList taskList=StoredList();
			B.TaskList taskListOld=taskList.Copy();
			taskList.Descript="Mine";
			StoredList(x => x.Descript="Theirs");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.TaskLists.Update(taskList,taskListOld));
			_kit.AssertRequests("GET /tasklists/11");
			taskList=StoredList();
			taskListOld=taskList.Copy();
			taskList.Parent=9;
			Assert.ThrowsExactly<InvalidOperationException>(() => B.TaskLists.Update(taskList,taskListOld));
		}

		[TestMethod]
		public void TheRefusals_AreTheProgramsWords() {
			B.TaskList taskList=StoredList();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"into_itself","No");
			StringAssert.StartsWith(Assert.ThrowsExactly<ApiException>(() => TaskListSaves.Move(taskList,taskList,3,false)).Message,"Cannot cut and paste a task list into itself.");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"is_inbox","No");
			Assert.AreEqual("Not allowed to delete task list because it is attached to a user inbox.",Assert.ThrowsExactly<ApiException>(() => B.TaskLists.Delete(taskList)).Message);
			foreach((string kind,string text) in new[] { ("TaskList","child lists"),("Task","child tasks") }) {
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","No",x => {
					x["count"]=1;
					x["references"]=new JsonArray(new JsonObject { ["kind"]=kind,["num"]=5,["text"]="5",["name"]="Example" });
				});
				Assert.AreEqual("Not allowed to delete task list because it still has "+text+" attached.",Assert.ThrowsExactly<ApiException>(() => B.TaskLists.Delete(taskList)).Message);
			}
			Assert.AreEqual(1,_kit.Api.Documents.Count);
		}
		#endregion Lists

		#region Subscriptions, history
		[TestMethod]
		public void ASubscription_OnceAndEnded() {
			_kit.Api.Serve(ApiOperations.CreateTaskSubscription,call => new JsonObject { ["TaskSubscriptionNum"]=61,["TaskListNum"]=11,["UserNum"]=7 });
			Assert.IsTrue(B.TaskSubscriptions.TrySubscList(11,TasksKit.UserNumMe));
			_kit.AssertBody("{'TaskListNum':11}");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"already_subscribed","Yes");
			Assert.IsFalse(B.TaskSubscriptions.TrySubscList(11,TasksKit.UserNumMe));
			_kit.TakeRequests();
			_kit.Api.Documents["/tasksubscriptions"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["TaskSubscriptionNum"]=61 },new JsonObject { ["TaskSubscriptionNum"]=62 }),
				["Next"]=null,["ServerDateTime"]="2026-03-04T09:30:00-08:00" };//62 ended elsewhere meanwhile
			_kit.Api.Documents["/tasksubscriptions/61"]=new JsonObject { ["TaskSubscriptionNum"]=61 };
			_kit.Api.Serve(ApiOperations.DeleteTaskSubscription,call => null,call => "/tasksubscriptions/"+call.Values[0]);
			B.TaskSubscriptions.UnsubscList(11,TasksKit.UserNumMe);
			_kit.AssertRequests("GET /tasksubscriptions?UserNum=7&TaskListNum=11","GET /tasksubscriptions/61","DELETE /tasksubscriptions/61","GET /tasksubscriptions/62");
		}

		[TestMethod]
		public void TheDatedTabs_SayWhetherAnythingChanged() {
			JsonObject MakeAnswer(params long[] arrayTaskNums) {
				return new JsonObject { ["TaskListNums"]=new JsonArray(),["TaskNums"]=new JsonArray(arrayTaskNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
					["DeletedTaskListNums"]=new JsonArray(),["DeletedTaskNums"]=new JsonArray() };
			}
			_kit.Api.Serve(ApiOperations.RefreshDatedTasks,call => MakeAnswer(71));
			Assert.IsTrue(TaskListSaves.RefreshDated(new DateTime(2026,3,4),B.TaskDateType.Week));
			_kit.AssertBody("{'Date':'2026-03-04','DateType':'Week'}");
			_kit.Api.Serve(ApiOperations.RefreshDatedTasks,call => MakeAnswer());
			Assert.IsFalse(TaskListSaves.RefreshDated(new DateTime(2026,3,4),B.TaskDateType.Week));
		}

		[TestMethod]
		public void OldHistory_IsDeletedThroughATime() {
			_kit.Api.Serve(ApiOperations.DeleteTaskHistory,call => new JsonObject { ["DeletedCount"]=12 });
			Assert.AreEqual(12,TaskListSaves.DeleteHistory(new DateTime(2025,1,2)));
			StringAssert.StartsWith((string?)_kit.GetBody()["Through"],"2025-01-02T00:00:00");
		}
		#endregion Subscriptions, history

		#region The user's tasks and pop-ups
		private void ServeMine(params JsonObject[] arrayItems) {
			_kit.Api.Documents["/tasks/Mine"]=new JsonObject { ["Items"]=new JsonArray(arrayItems),["BlockedMakesSound"]=true };
		}

		private static JsonObject MakeItem(long taskNum,Action<JsonObject>? action=null) {
			JsonObject jsonObject=new JsonObject { ["Task"]=TasksKit.ToJson(new B.Task { TaskNum=taskNum,UserNum=8,Descript="Example" }),["TaskETag"]="\"a\"",["IsUnread"]=true,["IsNew"]=true,
				["LastNoteUserNum"]=null,["IsListBlocked"]=false,["IsListArchived"]=false };
			action?.Invoke(jsonObject);
			return jsonObject;
		}

		[TestMethod]
		public void TheUsersTasks_ComeWithWhatDecidesAPopup_AndWriteNothing() {
			_kit.Server.AsOf="s1.100";
			ServeMine(MakeItem(31),MakeItem(32,x => { x["LastNoteUserNum"]=9; x["IsListBlocked"]=true; x["IsListArchived"]=true; x["IsUnread"]=false; }));
			List<B.Task> listTasks=B.Tasks.GetNewTasksThisUser(TasksKit.UserNumMe,0);
			_kit.AssertRequests("GET /tasks/Mine");
			Assert.IsTrue(listTasks[0].IsUnread);
			Assert.IsFalse(listTasks[1].IsUnread);
			MyTaskInfo myTaskInfo=TaskReads.GetInfo(listTasks[1])!;
			Assert.AreEqual(9,myTaskInfo.LastNoteUserNum);
			Assert.IsTrue(myTaskInfo.IsListBlocked && myTaskInfo.IsBlockedMakingSound && myTaskInfo.IsListArchived);
			Assert.IsNull(TaskReads.GetInfo(new B.Task()),"read from the database");
			B.Tasks.GetNewTasksThisUser(TasksKit.UserNumMe,0,new List<long> { 32,31,32 });
			_kit.AssertRequests("GET /tasks/Mine?TaskNums=32,31");
			Assert.AreEqual(0,B.Tasks.GetNewTasksThisUser(TasksKit.UserNumMe,0,new List<long>()).Count);
			_kit.AssertRequests();
			TaskReads.GetMyTasks(0,Enumerable.Range(1,1001).Select(x => (long)x).ToList());
			Assert.AreEqual(3,_kit.TakeRequests().Count,"at most 500 numbers in a call");
		}

		private static ApiEvent MakeEvent(string type,long key) {
			return new ApiEvent { EventNum=1,Type=type,Key=key };
		}

		///<summary>What refreshDatedTasks makes and deletes comes back as task.created, task.updated and task.deleted, without a refresh signal: a dated tab that acted on them would
		///ask again, for ever.</summary>
		[TestMethod]
		public void TheEventsOfADatedTab_AskForNothing() {
			TaskEvents taskEvents=new TaskEvents(listTaskNums => throw new AssertFailedException("read"),(listPopup,listChanged,listTasks) => Assert.Fail("shown"),
				action => Assert.Fail("started"));
			taskEvents.Note(new[] { "task.created","task.updated","task.deleted","tasklist.created","tasklist.deleted" }.Select(x => MakeEvent(x,31)));
			Assert.IsTrue(TaskEvents.AreAllMade(TaskEvents.MakeSignals(new long[] { 31 })),"a pop-up reads no list again, and so asks for no dated tab");
			Assert.IsFalse(TaskEvents.AreAllMade(new List<B.Signalod> { new B.Signalod { SignalNum=5001,IType=B.InvalidType.TaskPopup } }));
			string folder=System.IO.Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDental");
			StringAssert.Contains(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"Main Modules","FormOpenDental.cs")),"!TaskEvents.AreAllMade(listSignalodsTasks)");
			foreach(string file in System.IO.Directory.GetFiles(folder,"*.cs",System.IO.SearchOption.AllDirectories).Where(x => !x.Contains("\\obj\\"))) {
				string text=System.IO.File.ReadAllText(file);
				Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text,@"Subscribe\(""task"),file+" subscribes to events of tasks: only TaskEvents' two types may be.");
			}
		}

		[TestMethod]
		public void EventsWhileARead_AreReadTogether() {
			List<string> listReads=new List<string>();
			List<string> listApplied=new List<string>();
			TaskEvents? taskEvents=null;
			Action? actionWorker=null;
			taskEvents=new TaskEvents(listTaskNums => {
				listReads.Add(string.Join(",",listTaskNums.OrderBy(x => x)));
				if(listReads.Count==1) {//meanwhile
					taskEvents!.Note(new[] { MakeEvent(TaskEvents.TypePopup,33),MakeEvent(TaskEvents.TypeUnread,33) });
					taskEvents.Note(new[] { MakeEvent(TaskEvents.TypeUnread,34) });
				}
				return new List<B.Task>();
			},(listPopup,listChanged,listTasks) => listApplied.Add(string.Join(",",listPopup)+"/"+string.Join(",",listChanged)),action => actionWorker=action);
			taskEvents.Note(new[] { MakeEvent(TaskEvents.TypePopup,31),MakeEvent(TaskEvents.TypeUnread,32) });
			actionWorker!();
			CollectionAssert.AreEqual(new[] { "31,32","33,34" },listReads);
			CollectionAssert.AreEqual(new[] { "31/32","33/34" },listApplied);
		}

		[TestMethod]
		public void AnEventThatCannotBeRead_LeavesItToTheSignal_AndTheNextOneIsRead() {
			int countReads=0;
			int countApplied=0;
			TaskEvents taskEvents=new TaskEvents(listTaskNums => ++countReads==1 ? throw new ApiException("getMyTasks",500,"error","r","No",null,null) : new List<B.Task>(),
				(listPopup,listChanged,listTasks) => countApplied++,action => action());
			taskEvents.Note(new[] { MakeEvent(TaskEvents.TypePopup,31) });
			Assert.AreEqual(0,countApplied);
			taskEvents.Note(new[] { MakeEvent(TaskEvents.TypePopup,32) });
			Assert.AreEqual(1,countApplied);
		}

		[TestMethod]
		public void ATaskToldTwice_PopsUpOnce_AndAgainWhenItIsToldAgain() {
			FakeTimeProvider timeProvider=new FakeTimeProvider();
			TaskPopupOnce taskPopupOnce=new TaskPopupOnce(timeProvider);
			Assert.IsTrue(taskPopupOnce.IsFirst(31,isEvent:true));
			Assert.IsFalse(taskPopupOnce.IsFirst(31,isEvent:false));
			Assert.IsTrue(taskPopupOnce.IsFirst(31,isEvent:false),"changed again: the signal came first");
			Assert.IsFalse(taskPopupOnce.IsFirst(31,isEvent:true));
			Assert.IsTrue(taskPopupOnce.IsFirst(32,isEvent:true));
			timeProvider.Now+=TimeSpan.FromMinutes(11);
			Assert.IsTrue(taskPopupOnce.IsFirst(32,isEvent:false),"the first had no partner");
		}

		private sealed class FakeTimeProvider:TimeProvider {
			public DateTimeOffset Now=new DateTimeOffset(2026,3,4,9,30,0,TimeSpan.Zero);

			public override DateTimeOffset GetUtcNow() {
				return Now;
			}
		}
		#endregion The user's tasks and pop-ups
	}
}
