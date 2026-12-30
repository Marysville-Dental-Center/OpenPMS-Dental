// READS-TASKS, piece B3 (docs/port-notes/READS-TASKS.md, 6.3): the Tasks area over the stand-in API: what it asks and when, what it draws from the answer, a save that brings the tab, the pages after
// the first, refresh by hand, and no answer. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class TasksAreaReadTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const long LIST_FRONT=12;
		private const long LIST_OTHER=30;
		private static readonly DateTime _day=new DateTime(2026,9,1);
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private ApiEventStream _stream=null!;
		private bool _isAway;
		private bool _isEventNew;
		///<summary>What a list that is gone answers.</summary>
		private long _taskListNumGone;
		private readonly List<(B.PrefName prefName,string value)> _listPrefsWere=new List<(B.PrefName prefName,string value)>();

		[TestInitialize]
		public void TestInitialize() {
			OpenPmsDental.FormOpenDental.PatNumCur=0;//the lists ask for the chosen patient, and another class can have left one
			_kit=new TasksKit();
			_kit.Server.FuncRaw=Answer;
			TasksKit.FillDefs();
			B.UserOdPrefs.FillCacheFromTable(B.Crud.UserOdPrefCrud.ListToTable(new List<B.UserOdPref>()));
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;
			_stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,x => { });
			_stream.History.NotePosition(new ApiEventPosition("s1",100,DateTimeOffset.UnixEpoch),out _);
			TaskViewScreen.FuncGetEvents=() => _stream;
			SetPref(B.PrefName.TasksNewTrackedByUser,"1");
		}

		[TestCleanup]
		public void TestCleanup() {
			_listPrefsWere.ForEach(x => B.Prefs.UpdateValueForKey(new B.Pref { PrefName=x.prefName.ToString(),ValueString=x.value }));
			TaskViewScreen.FuncGetEvents=ApiConnection.GetEvents;
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_stream.Dispose();
			_kit.Dispose();
		}

		private void SetPref(B.PrefName prefName,string value) {
			_listPrefsWere.Insert(0,(prefName,B.PrefC.GetString(prefName)));
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=prefName.ToString(),ValueString=value });
		}

		#region The stand-in
		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			if(_isAway) {
				return MakeProblem(503,"unavailable");
			}
			string request=recordedRequest.PathAndQuery.Substring("/api/v1".Length);
			if(_taskListNumGone!=0 && request.Contains("TaskListNum="+_taskListNumGone,StringComparison.Ordinal)) {
				return MakeProblem(404,"not_found");
			}
			if(request!="/tasks/RefreshDated") {
				return _api.Answer(recordedRequest);
			}
			lock(_api.ListAsked) {
				_api.ListAsked.Add(("POST "+request+" "+recordedRequest.GetHeader("Openpms-Screen"),recordedRequest.Body));
			}
			_api.Num++;
			string num=_api.Num.ToString(CultureInfo.InvariantCulture);
			JsonObject jsonObject=new JsonObject { ["TaskListNums"]=new JsonArray(),["TaskNums"]=new JsonArray(31),["DeletedTaskListNums"]=new JsonArray(),["DeletedTaskNums"]=new JsonArray(),
				["Screen"]=new JsonObject { ["Operation"]="getTaskView",["Result"]="There",["ETag"]="\"t"+num+"\"",["AsOf"]="s1."+num,["Body"]=_api.DictAnswers["/tasks/View"].DeepClone() } };
			return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1."+num } };
		}

		private static FakeRawAnswer MakeProblem(int status,string code) {
			return new FakeRawAnswer { Status=status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=status,["code"]=code }.ToJsonString()) };
		}

		private static JsonObject MakeTask(long taskNum,Action<B.Task>? action=null,params B.TaskNote[] arrayTaskNotes) {
			B.Task task=new B.Task { TaskNum=taskNum,Descript="Synthetic "+taskNum,UserNum=TasksKit.UserNumMe,DateTimeEntry=_day.AddHours(9),DescriptOverride="" };
			action?.Invoke(task);
			return FakeTasksApi.MakeTask(task,null,arrayTaskNotes);
		}

		private static B.TaskNote MakeNote(long taskNoteNum,long taskNum,string note) => new B.TaskNote { TaskNoteNum=taskNoteNum,TaskNum=taskNum,UserNum=TasksKit.UserNumMe,DateTimeNote=_day,Note=note };

		private static B.TaskList MakeList(long taskListNum,string descript,long parent=0) => new B.TaskList { TaskListNum=taskListNum,Descript=descript,Parent=parent };

		private void Serve(IEnumerable<JsonObject>? tasks=null,IEnumerable<JsonObject>? lists=null,IEnumerable<JsonObject>? path=null,long[]? taskListNums=null) {
			_api.DictAnswers["/tasks/View"]=FakeTasksApi.MakeView(tasks,lists,path,taskListNums:taskListNums);
		}

		private void Happens(string type,params long[] taskListNums) {
			ApiEvent apiEvent=new ApiEvent { EventNum=++_api.Num,Type=type,Key=31,TaskListNums=taskListNums };
			_stream.History.Add(apiEvent,out _);
			_isEventNew=true;
			foreach(IApiEventFollower apiEventFollower in GetFollowers()) {
				apiEventFollower.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
			}
		}

		///<summary>Those that the stream tells: a tab that is refreshed by hand isn't among them.</summary>
		private List<IApiEventFollower> GetFollowers() {
			return (List<IApiEventFollower>)typeof(ApiEventStream).GetMethod("GetFollowers",FLAGS)!.Invoke(_stream,null)!;
		}

		private int CountAsked {
			get {
				lock(_api.ListAsked) {
					return _api.ListAsked.Count;
				}
			}
		}
		#endregion The stand-in

		#region The window
		///<summary>The area in a window off the screen, as the main window has it.</summary>
		private void Run(Func<UserControlTasks,Task> func,UserControlTasksTab userControlTasksTab=UserControlTasksTab.Main) {
			ApiSendAsyncTests.RunInWindow(async form => {
				form.ClientSize=new System.Drawing.Size(900,500);
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new System.Drawing.Point(-9000,0);
				form.ShowInTaskbar=false;
				form.Show();//what nobody sees asks nothing
				using UserControlTasks userControlTasks=new UserControlTasks { Dock=DockStyle.Fill };
				form.Controls.Add(userControlTasks);
				userControlTasks.InitializeOnStartup();
				await UntilAskedAsync();
				await SettleAsync();
				lock(_api.ListAsked) {
					_api.ListAsked.Clear();
				}
				userControlTasks.TaskTab=userControlTasksTab;
				await UntilAskedAsync();
				await SettleAsync();
				await func(userControlTasks);
			});
		}

		///<summary>On a busy computer the first question may take longer to come than SettleAsync waits for one; it would be counted later.</summary>
		private async Task UntilAskedAsync() {
			long ticks=System.Diagnostics.Stopwatch.GetTimestamp();
			while(CountAsked==0 && System.Diagnostics.Stopwatch.GetElapsedTime(ticks)<TimeSpan.FromSeconds(5)) {
				await Task.Delay(10);
			}
		}

		///<summary>Until nothing is asked for a while: after an event so long that the question it leads to is on its way, a second after the one before at the earliest.</summary>
		private async Task SettleAsync() {
			int milliseconds=_isEventNew ? 1300 : 150;
			_isEventNew=false;
			int count=-1;
			while(count!=CountAsked) {
				count=CountAsked;
				await Task.Delay(milliseconds);
			}
		}

		private static GridOD GetGrid(UserControlTasks userControlTasks) => (GridOD)typeof(UserControlTasks).GetField("gridMain",FLAGS)!.GetValue(userControlTasks)!;

		private static object? Call(UserControlTasks userControlTasks,string method,params object?[] arrayArguments) {
			return typeof(UserControlTasks).GetMethods(FLAGS).Single(x => x.Name==method && x.GetParameters().Length==arrayArguments.Length).Invoke(userControlTasks,arrayArguments);
		}

		private static void Click(UserControlTasks userControlTasks,int row,int column) {
			GetGrid(userControlTasks).SetSelected(row,true);
			Call(userControlTasks,"gridMain_CellClick",null,new ODGridClickEventArgs(column,row,MouseButtons.Left));
		}

		private static string GetRows(UserControlTasks userControlTasks) {
			return string.Join(" | ",GetGrid(userControlTasks).ListGridRows.Select(x => x.Cells[x.Cells.Count-1].Text));
		}

		private static string GetText(long taskNum) => _day.ToShortDateString()+" "+_day.AddHours(9).ToShortTimeString()+" - Example - Synthetic "+taskNum;
		#endregion The window

		[TestMethod]
		public void ATab_IsOneCall_AndShowsTheAnswerInItsOrder() {
			Serve(new[] { MakeTask(33),MakeTask(31) },new[] { FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk"),newCount:4),FakeTasksApi.MakeList(MakeList(LIST_OTHER,"Assistants")) });
			_api.DictAnswers["/tasks/View"]["Counts"]=new JsonObject { ["Open"]=6,["Patient"]=null };
			Run(async userControlTasks => {
				Assert.AreEqual("GET /tasks/View?Tab=Main",_api.ListAsked.Single().request);
				Assert.AreEqual("Front desk(4) | Assistants | "+GetText(33)+" | "+GetText(31),GetRows(userControlTasks));
				Call(userControlTasks,"FillGrid",null,false,false);//the same question: what is shown is followed
				UserControlTasks.RefreshTasksForAllInstances(new List<B.Signalod> { new B.Signalod { IType=B.InvalidType.TaskList,FKey=0 } });
				await SettleAsync();
				Assert.AreEqual(1,CountAsked);
			});
		}

		[TestMethod]
		public void AList_IsOneCall_WithItsPathAsItIsNow() {
			Serve(lists:new[] { FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk")) });
			Run(async userControlTasks => {
				Serve(new[] { MakeTask(31) },path:new[] { MakePath(MakeList(LIST_FRONT,"Front office")) },taskListNums:new[] { LIST_FRONT });
				Click(userControlTasks,0,4);
				Assert.AreEqual("",GetRows(userControlTasks),"no rows of the list before under the new path");
				await SettleAsync();
				Assert.AreEqual("GET /tasks/View?Tab=Main&TaskListNum=12&TopTaskListNum=12&SortByAppointment=false",_api.ListAsked.Last().request);
				Assert.AreEqual(2,CountAsked);
				Assert.AreEqual(GetText(31),GetRows(userControlTasks));
				TreeView treeView=(TreeView)typeof(UserControlTasks).GetField("tree",FLAGS)!.GetValue(userControlTasks)!;
				StringAssert.StartsWith(treeView.Nodes[0].Text,"Front office");
			});
		}

		private static JsonObject MakePath(B.TaskList taskList,long? inboxUserNum=null) {
			return new JsonObject { ["TaskList"]=TasksKit.ToJson(taskList),["TaskListETag"]="\"a\"",["InboxUserNum"]=inboxUserNum,["IsArchived"]=false };
		}

		[TestMethod]
		public void AnEventOfAnotherList_AsksNothing_AndOneOfThisList_Once() {
			Serve(new[] { MakeTask(31) },taskListNums:new[] { LIST_FRONT });
			Run(async userControlTasks => {
				Happens("task.updated",LIST_OTHER);
				await SettleAsync();
				Assert.AreEqual(1,CountAsked);
				Serve(new[] { MakeTask(31),MakeTask(32) },taskListNums:new[] { LIST_FRONT });
				GetGrid(userControlTasks).SetSelected(0,true);
				Happens("task.created",LIST_FRONT);
				await SettleAsync();
				Assert.AreEqual(2,CountAsked);
				Assert.AreEqual(GetText(31)+" | "+GetText(32),GetRows(userControlTasks));
				Assert.AreEqual(31,GetGrid(userControlTasks).SelectedTag<B.Task>().TaskNum);
			});
		}

		[TestMethod]
		public void TheTabOfADay_BringsItsRepeatingTasksWithOneSave_WhichAnswersWithTheTab() {
			SetPref(B.PrefName.TasksUseRepeating,"1");
			Serve(new[] { MakeTask(31,x => x.FromNum=5) },taskListNums:new long[] { 0 });
			Run(async userControlTasks => {
				string date=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				Assert.AreEqual("POST /tasks/RefreshDated getTaskView?Tab=Day&Date="+date,string.Join(" | ",_api.ListAsked.Select(x => x.request)));
				Assert.AreEqual(1,GetGrid(userControlTasks).ListGridRows.Count);
				Happens("task.updated",0);
				await SettleAsync();
				Assert.AreEqual("GET /tasks/View?Tab=Day&Date="+date,_api.ListAsked.Last().request,"for an event it is only read");
				Assert.AreEqual(2,CountAsked);
			},UserControlTasksTab.RepeatingByDate);
		}

		[TestMethod]
		public void WithoutAnAnswer_TheRowsStay_AndTheGridSaysSo() {
			Serve(new[] { MakeTask(31) },taskListNums:new[] { LIST_FRONT });
			Run(async userControlTasks => {
				Assert.AreEqual("Tasks",GetGrid(userControlTasks).Title);
				_isAway=true;
				Happens("task.updated",LIST_FRONT);
				await Task.Delay(1500);
				Assert.AreEqual("Tasks (not up to date)",GetGrid(userControlTasks).Title);
				Assert.AreEqual(GetText(31),GetRows(userControlTasks));
				_isAway=false;
				DateTime dateTimeEnd=DateTime.UtcNow.AddSeconds(20);
				while(GetGrid(userControlTasks).Title!="Tasks" && DateTime.UtcNow<dateTimeEnd) {
					await Task.Delay(50);
				}
				Assert.AreEqual("Tasks",GetGrid(userControlTasks).Title);
			});
		}

		[TestMethod]
		public void AListThatIsGone_LeadsBackToTheTab() {
			Serve(lists:new[] { FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk")) });
			Run(async userControlTasks => {
				_taskListNumGone=LIST_FRONT;
				Click(userControlTasks,0,4);
				await SettleAsync();
				Assert.AreEqual("GET /tasks/View?Tab=Main",_api.ListAsked.Last().request);
				Assert.AreEqual("Front desk",GetRows(userControlTasks));
			});
		}

		[TestMethod]
		public void RefreshedByHand_NothingIsAskedBefore_NorForAnEvent() {
			SetPref(B.PrefName.EnterpriseManualRefreshMainTaskLists,"1");
			Serve(new[] { MakeTask(31) },new[] { FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk")) },taskListNums:new long[] { 0 });
			Run(async userControlTasks => {
				Assert.AreEqual(0,CountAsked);
				Assert.AreEqual("",GetRows(userControlTasks));
				Call(userControlTasks,"butRefresh_Click",null,null);
				await SettleAsync();
				Assert.AreEqual(1,CountAsked);
				Happens("task.updated",0);
				await SettleAsync();
				Assert.AreEqual(1,CountAsked);
				Click(userControlTasks,0,4);//into the list, which is asked for
				await SettleAsync();
				Assert.AreEqual(2,CountAsked);
				Call(userControlTasks,"tabControl_Selecting",null,((OpenPmsDental.UI.TabControl)typeof(UserControlTasks).GetField("tabControl",FLAGS)!.GetValue(userControlTasks)!).SelectedIndex);
				await SettleAsync();
				Assert.AreEqual(2,CountAsked,"back on the tab, what was read by hand is shown");
				Assert.AreEqual("Front desk | "+GetText(31),GetRows(userControlTasks));
			});
		}

		[TestMethod]
		public void MoreTasksThanAPage_ComeWithAClick_AndAgainAfterAnEvent() {
			Serve(new[] { MakeTask(31),MakeTask(32) },taskListNums:new[] { LIST_FRONT });
			JsonObject jsonObjectFirst=_api.DictAnswers["/tasks/View"];
			jsonObjectFirst["TaskCount"]=3;
			jsonObjectFirst["Next"]="/api/v1/tasks/View?Tab=Main&Offset=2";
			JsonObject jsonObjectSecond=FakeTasksApi.MakeView(new[] { MakeTask(33) });
			jsonObjectSecond["TaskCount"]=3;
			_kit.Server.FuncRaw=x => {
				_api.DictAnswers["/tasks/View"]=x.PathAndQuery.Contains("Offset=2",StringComparison.Ordinal) ? jsonObjectSecond : jsonObjectFirst;
				return Answer(x);
			};
			Run(async userControlTasks => {
				Assert.AreEqual(GetText(31)+" | "+GetText(32)+" | 2 of 3 tasks are shown. Click here for more.",GetRows(userControlTasks));
				Click(userControlTasks,2,4);
				await SettleAsync();
				Assert.AreEqual("GET /tasks/View?Tab=Main&Offset=2",_api.ListAsked.Last().request);
				Assert.AreEqual(GetText(31)+" | "+GetText(32)+" | "+GetText(33),GetRows(userControlTasks));
				Happens("task.updated",LIST_FRONT);
				await SettleAsync();
				Assert.AreEqual(4,CountAsked,"the first page, and the one that was asked for");
				Assert.AreEqual(3,GetGrid(userControlTasks).ListGridRows.Count);
			});
		}

		[TestMethod]
		public void NotesThatDidNotCome_AreSaid() {
			JsonObject jsonObjectTask=MakeTask(31,null,MakeNote(41,31,"Second to last"),MakeNote(42,31,"Last"));
			jsonObjectTask["NoteCount"]=37;
			Serve(new[] { jsonObjectTask },taskListNums:new[] { LIST_FRONT });
			Run(userControlTasks => {
				StringAssert.Contains(GetRows(userControlTasks),"Synthetic 31\r\n(35 earlier notes: open the task to read them)\r\n==Example");
				return Task.CompletedTask;
			});
		}

		///<summary>Each fill added the open tasks to the list of those shown with all their notes once more, and a click on "-" took only one of them away.</summary>
		[TestMethod]
		public void OneClickOnMinus_ClosesATask_AlsoAfterSeveralFills() {
			Serve(new[] { MakeTask(31,null,MakeNote(41,31,"First"),MakeNote(42,31,"Last")) },taskListNums:new[] { LIST_FRONT });
			Run(async userControlTasks => {
				Call(userControlTasks,"FillGrid",null,false,false);
				Call(userControlTasks,"FillGrid",null,false,false);
				Assert.AreEqual("-",GetGrid(userControlTasks).ListGridRows[0].Cells[1].Text);
				Click(userControlTasks,0,1);
				await SettleAsync();
				Assert.AreEqual("+",GetGrid(userControlTasks).ListGridRows[0].Cells[1].Text);
			});
		}

		private static string CallAndRead(UserControlTasks userControlTasks,string method,params object?[] arrayArguments) {
			using MessageBoxesClosed messageBoxesClosed=new MessageBoxesClosed();
			Call(userControlTasks,method,arrayArguments);
			return string.Join(" | ",messageBoxesClosed.ListTexts);
		}

		[TestMethod]
		public void DeletingAList_ThatHoldsSomething_SaysWhat_AndOneOfAnInbox_ThatItIs() {
			JsonObject list=FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk"));
			Serve(lists:new[] { list });
			Run(userControlTasks => {
				GetGrid(userControlTasks).SetSelected(0,true);
				Serve(new[] { MakeTask(31),MakeTask(32,x => x.ReminderGroupId="g1") },new[] { FakeTasksApi.MakeList(MakeList(15,"Recalls",LIST_FRONT)) });
				string text=CallAndRead(userControlTasks,"Delete_Clicked");
				StringAssert.Contains(text,"1 normal tasks\r\n1 reminder tasks\r\n2 filtered tasks\r\n1 task lists");
				Serve();
				StringAssert.Contains(CallAndRead(userControlTasks,"Delete_Clicked"),"Delete this empty list?");
				return Task.CompletedTask;
			});
			list=FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk"));
			list["InboxUserNum"]=99;
			Serve(lists:new[] { list });
			Run(userControlTasks => {
				GetGrid(userControlTasks).SetSelected(0,true);
				_api.DictAnswers["/tasks/View"]=FakeTasksApi.MakeView();
				StringAssert.Contains(CallAndRead(userControlTasks,"Delete_Clicked"),"it is attached to a user inbox");
				return Task.CompletedTask;
			});
		}

		[TestMethod]
		public void AnAttachment_OfATaskThatIsGone_SaysSo_AndWithoutAnAnswerToo() {
			Serve(new[] { MakeTask(31) });
			Run(userControlTasks => {
				B.TaskAttachment taskAttachment=new B.TaskAttachment { TaskAttachmentNum=71,TaskNum=31,Description="Synthetic" };
				StringAssert.Contains(CallAndRead(userControlTasks,"NavAtt_Clicked",taskAttachment),"Please select a valid task.");
				_api.DictAnswers["/tasks/31/Edit"]=FakeTasksApi.MakeEdit(new B.Task { TaskNum=31,Descript="Synthetic",UserNum=TasksKit.UserNumMe,DateTimeEntry=_day,DescriptOverride="" });
				StringAssert.Contains(CallAndRead(userControlTasks,"NavAtt_Clicked",taskAttachment),"Could not open attachment.");
				_isAway=true;
				Assert.AreEqual("",CallAndRead(userControlTasks,"NavAtt_Clicked",taskAttachment));
				Assert.AreEqual("This could not be read. Please try again.",_kit.ListShown.Single());
				_isAway=false;
				return Task.CompletedTask;
			});
		}

		///<summary>With a text in the filter the row that was selected again was looked up in the lists before the filter, so another list was selected.</summary>
		[TestMethod]
		public void WithAFilterText_TheSameListStaysSelected() {
			Serve(lists:new[] { FakeTasksApi.MakeList(MakeList(LIST_OTHER,"Assistants")),FakeTasksApi.MakeList(MakeList(LIST_FRONT,"Front desk")),FakeTasksApi.MakeList(MakeList(14,"Front office")) });
			Run(async userControlTasks => {
				GetGrid(userControlTasks).SetSelected(2,true);
				((Control)typeof(UserControlTasks).GetField("textListFilter",FLAGS)!.GetValue(userControlTasks)!).Text="front";
				await SettleAsync();
				Assert.AreEqual("Front desk | Front office",GetRows(userControlTasks));
				Assert.AreEqual(14,GetGrid(userControlTasks).SelectedTag<B.TaskList>()?.TaskListNum);
				Assert.AreEqual(1,CountAsked,"the filter by text asks nothing");
			});
		}
	}
}
