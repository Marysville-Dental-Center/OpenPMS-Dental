// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, 6.3): the question of each tab and list, every member of the answers to getTaskView, getTaskEdit, searchTasks and getTaskListTree, the names that
// the texts get, and the words for what a task is about. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TaskViewReadsTests {
		private static readonly DateTime _day=new DateTime(2026,9,1);

		[TestInitialize]
		public void TestInitialize() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		private static string Ask(TaskViewQuestion taskViewQuestion) => string.Join("&",taskViewQuestion.ToQuery().Select(x => x.Key+"="+x.Value));

		private static B.Task MakeTask(long taskNum,Action<B.Task>? action=null) {
			B.Task task=new B.Task { TaskNum=taskNum,Descript="Synthetic: call the lab",UserNum=TasksKit.UserNumMe,DateTimeEntry=_day.AddHours(9),DescriptOverride="" };
			action?.Invoke(task);
			return task;
		}

		private static JsonObject MakeAboutAppointment(string aptStatus="Scheduled",string? aptDateTime="2026-09-14T10:00:00-07:00") {
			JsonObject jsonObject=FakeTasksApi.MakeAboutPatient(5,"Sample","Jane");
			jsonObject["Appointment"]=new JsonObject { ["AptNum"]=71,["AptStatus"]=aptStatus,["AptDateTime"]=aptDateTime,["ProcDescript"]="PerEx, BWX",["Note"]="Late" };
			return jsonObject;
		}

		private static TaskViewAnswer Read(JsonObject jsonObject) => TaskViewAnswer.Read(FakeTasksApi.FromNetwork(jsonObject));

		private static void AssertRefused(Action action,string name) {
			ApiException apiException=Assert.ThrowsExactly<ApiException>(action,name);
			Assert.AreEqual("invalid_answer",apiException.Code,name);
			StringAssert.Contains(apiException.Message,name);
		}

		#region The question
		[TestMethod]
		public void Question_OfEachTab_HasWhatTheTabKnows() {
			TaskViewQuestion Make(TaskViewTab taskViewTab) => new TaskViewQuestion { Tab=taskViewTab,PatNum=5,AptNum=71,Date=_day,FinishedSince=_day.AddDays(-7),ClinicNum=2 };
			foreach((TaskViewTab taskViewTab,string expected) in new[] {
				(TaskViewTab.User,"Tab=User&PatNum=5&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.New,"Tab=New&PatNum=5&ClinicNum=2"),
				(TaskViewTab.Open,"Tab=Open&PatNum=5&ClinicNum=2"),
				(TaskViewTab.Patient,"Tab=Patient&PatNum=5&ClinicNum=2"),
				(TaskViewTab.Appointment,"Tab=Appointment&PatNum=5&AptNum=71&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Main,"Tab=Main&PatNum=5&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Reminders,"Tab=Reminders&PatNum=5&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Repeating,"Tab=Repeating&PatNum=5&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Day,"Tab=Day&PatNum=5&Date=2026-09-01&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Week,"Tab=Week&PatNum=5&Date=2026-09-01&FinishedSince=2026-08-25&ClinicNum=2"),
				(TaskViewTab.Month,"Tab=Month&PatNum=5&Date=2026-09-01&FinishedSince=2026-08-25&ClinicNum=2"),
			}) {
				Assert.AreEqual(expected,Ask(Make(taskViewTab)));
			}
			Assert.AreEqual(Enum.GetValues<TaskViewTab>().Length,11,"Each tab stands above.");
			Assert.AreEqual("Tab=New",Ask(new TaskViewQuestion { Tab=TaskViewTab.New }),"What was not chosen is not sent.");
		}

		[TestMethod]
		public void Question_OfAList_HasTheListsFilters_AndATopLevelDoesNot() {
			TaskViewQuestion taskViewQuestion=new TaskViewQuestion { Tab=TaskViewTab.Main,TaskListNum=12,TopTaskListNum=3,IncludeArchived=true,SortByAppointment=false,Filter=B.EnumTaskFilterType.Clinic,
				FilterClinicNums=new long[] { 0,2,2 },FilterRegions=new long[] { 9 },FilterPatNum=5,FilterDateFrom=_day,FilterDateTo=_day.AddDays(1) };
			Assert.AreEqual("Tab=Main&TaskListNum=12&TopTaskListNum=3&IncludeArchived=true&SortByAppointment=false&Filter=Clinic&FilterClinicNums=0,2&FilterPatNum=5&FilterDateFrom=2026-09-01"
				+"&FilterDateTo=2026-09-02",Ask(taskViewQuestion));
			taskViewQuestion.TaskListNum=0;
			taskViewQuestion.Filter=B.EnumTaskFilterType.Region;
			Assert.AreEqual("Tab=Main&IncludeArchived=true&Filter=Region&FilterRegions=9",Ask(taskViewQuestion));
			taskViewQuestion.Filter=B.EnumTaskFilterType.None;
			Assert.AreEqual("Tab=Main&IncludeArchived=true&Filter=None",Ask(taskViewQuestion));
			taskViewQuestion.Tab=TaskViewTab.New;
			taskViewQuestion.TaskListNum=12;
			Assert.AreEqual("Tab=New&IncludeArchived=true&Filter=None",Ask(taskViewQuestion),"New shows no list.");
		}

		[TestMethod]
		public void Question_ForMore_AndForTheSameAgain() {
			TaskViewQuestion taskViewQuestion=new TaskViewQuestion { Tab=TaskViewTab.Main,TaskListNum=12 };
			Assert.AreEqual("Tab=Main&TaskListNum=12&Offset=500",Ask(taskViewQuestion.After(500)));
			Assert.AreEqual("Tab=Main&TaskListNum=12&Limit=700",Ask(taskViewQuestion.After(500).Again(700)));
			Assert.AreEqual("Tab=Main&TaskListNum=12&Limit=1000",Ask(taskViewQuestion.Again(1500)));
			Assert.AreEqual("Tab=Main&TaskListNum=12",Ask(taskViewQuestion.Again(3)));
		}

		///<summary>Over the wire, and in the header of a save: the same question.</summary>
		[TestMethod]
		public void Question_IsOneCall_AndASaveCanNameIt() {
			using TasksKit tasksKit=new TasksKit();
			FakeTasksApi fakeTasksApi=new FakeTasksApi();
			tasksKit.Server.FuncRaw=fakeTasksApi.Answer;
			fakeTasksApi.DictAnswers["/tasks/View"]=FakeTasksApi.MakeView(new[] { FakeTasksApi.MakeTask(MakeTask(31)) },patNums:new long[] { 5 },taskListNums:new long[] { 12 });
			ApiCall apiCall=new TaskViewQuestion { Tab=TaskViewTab.Main,TaskListNum=12,Filter=B.EnumTaskFilterType.Clinic,FilterClinicNums=new long[] { 1,2 } }.ToCall();
			ApiResponse<JsonObject> apiResponse=TaskCalls.GetSession().Send<JsonObject>(apiCall);
			ApiScreenAnswer<TaskViewAnswer> apiScreenAnswer=TaskViewAnswer.ToScreen(apiResponse.AsOf!.Value,apiResponse.Value,apiResponse.ETag);
			Assert.AreEqual(31,apiScreenAnswer.Body!.Tasks.Single().Task.TaskNum);
			CollectionAssert.AreEqual(new long[] { 5 },apiScreenAnswer.PatNums!.ToArray());
			CollectionAssert.AreEqual(new long[] { 12 },apiScreenAnswer.TaskListNums!.ToArray());
			CollectionAssert.AreEqual(new[] { TasksKit.UserNumMe },apiScreenAnswer.UserNums!.ToArray());
			Assert.AreEqual("\"t100\"",apiScreenAnswer.ETag);
			Assert.AreEqual("GET /tasks/View?Tab=Main&TaskListNum=12&Filter=Clinic&FilterClinicNums=1,2",Uri.UnescapeDataString(fakeTasksApi.ListAsked.Single().request));
			Assert.AreEqual("getTaskView?Tab=Main&TaskListNum=12&Filter=Clinic&FilterClinicNums=1,2",Uri.UnescapeDataString(ApiNamedScreen.Of(apiCall,typeof(JsonObject))!.Text));
			ApiScreenAnswer<TaskViewAnswer> apiScreenAnswerUnchanged=TaskViewAnswer.ToScreen(apiResponse.AsOf!.Value,null,"\"t100\"");
			Assert.IsNull(apiScreenAnswerUnchanged.Body);
		}

		///<summary>What is searched for stands in no address and in no header.</summary>
		[TestMethod]
		public void Search_SendsItsWordsInTheBody() {
			using TasksKit tasksKit=new TasksKit();
			FakeTasksApi fakeTasksApi=new FakeTasksApi();
			tasksKit.Server.FuncRaw=fakeTasksApi.Answer;
			fakeTasksApi.DictAnswers["/tasks/Search"]=new JsonObject { ["Items"]=new JsonArray(),["HasMore"]=false,["ServerDateTime"]="2026-09-01T10:00:00-07:00" };
			TaskCalls.GetSession().Send<JsonObject>(TaskSearchReads.ToCall(new TaskSearch { Including="crown Sample",PatNum=5 }));
			(string request,string body)=fakeTasksApi.ListAsked.Single();
			Assert.AreEqual("POST /tasks/Search",request);
			Assert.AreEqual("{\"Including\":\"crown Sample\",\"PatNum\":5}",body);
			Assert.IsFalse(tasksKit.ListLog.Any(x => x.Contains("crown",StringComparison.Ordinal)),"Not in the log.");
		}
		#endregion The question

		#region The answer
		[TestMethod]
		public void View_EveryMemberArrives() {
			B.TaskList taskListTop=new B.TaskList { TaskListNum=3,Descript="Office" };
			B.TaskList taskListOpen=new B.TaskList { TaskListNum=12,Descript="Front desk",Parent=3 };
			B.TaskList taskListBelow=new B.TaskList { TaskListNum=15,Descript="Recalls",Parent=12 };
			JsonObject jsonObjectTask=FakeTasksApi.MakeTask(MakeTask(31,x => { x.TaskListNum=12; x.ObjectType=B.TaskObjectType.Patient; x.KeyNum=5; }),FakeTasksApi.MakeAboutPatient(5,"Sample","Jane","Janie","Q"),
				new B.TaskNote { TaskNoteNum=41,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_day.AddHours(10),Note="First" },
				new B.TaskNote { TaskNoteNum=42,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_day.AddHours(11),Note="Second" });
			jsonObjectTask["IsUnread"]=true;
			jsonObjectTask["IsNew"]=true;
			jsonObjectTask["TaskListDescript"]="Front desk";
			jsonObjectTask["TaskListPath"]=new JsonArray("Office","Front desk");
			jsonObjectTask["HasAttachments"]=true;
			jsonObjectTask["Attachments"]=new JsonArray(new JsonObject { ["TaskAttachmentNum"]=51,["DocNum"]=null,["Description"]="Lab slip" });
			jsonObjectTask["NoteCount"]=23;
			JsonObject jsonObject=FakeTasksApi.MakeView(new[] { jsonObjectTask },new[] { FakeTasksApi.MakeList(taskListBelow,newCount:4,"Office","Front desk") },
				new[] { MakePathItem(taskListTop,null),MakePathItem(taskListOpen,8) },new long[] { 5 },new long[] { 12 });
			jsonObject["TaskCount"]=36;
			jsonObject["NewCount"]=6;
			jsonObject["Counts"]=new JsonObject { ["Open"]=9,["Patient"]=2 };
			jsonObject["Next"]="/api/v1/tasks/View?Tab=Main&Offset=1";
			TaskViewAnswer taskViewAnswer=Read(jsonObject);
			Assert.AreEqual("Office,0;Front desk,8",string.Join(";",taskViewAnswer.Path.Select(x => x.TaskList.Descript+","+x.InboxUserNum)));
			TaskViewListRow taskViewListRow=taskViewAnswer.Lists.Single();
			Assert.AreEqual(4,taskViewListRow.TaskList.NewTaskCount);
			Assert.AreEqual("Office/Front desk/",taskViewListRow.TaskList.ParentDesc,"As the program's own read has it.");
			Assert.AreEqual("\"list15\"",taskViewListRow.ETag);
			Assert.IsTrue(taskViewListRow.IsSubscribed);
			TaskViewRow taskViewRow=taskViewAnswer.Tasks.Single();
			Assert.AreEqual("\"task31\"",taskViewRow.ETag);
			Assert.IsTrue(taskViewRow.Task.IsUnread);
			Assert.IsTrue(taskViewRow.IsNew);
			Assert.AreEqual("Front desk",taskViewRow.Task.ParentDesc);
			Assert.AreEqual(_day.AddHours(9),taskViewRow.Task.DateTimeEntry);
			Assert.AreEqual("Office/Front desk",string.Join("/",taskViewRow.TaskListPath));
			Assert.AreEqual("Sample, 'Janie' Jane Q",taskViewRow.Task.PatientName);
			TaskViewAttachment taskViewAttachment=taskViewRow.Attachments.Single();
			Assert.AreEqual((51L,0L,"Lab slip"),(taskViewAttachment.TaskAttachmentNum,taskViewAttachment.DocNum,taskViewAttachment.Description));
			Assert.AreEqual("First,Second",string.Join(",",taskViewRow.Notes.Select(x => x.Note)));
			Assert.AreEqual(23,taskViewRow.NoteCount);
			Assert.AreEqual("36,6,9,2",string.Join(",",taskViewAnswer.TaskCount,taskViewAnswer.NewCount,taskViewAnswer.CountOpen,taskViewAnswer.CountPatient));
			Assert.IsTrue(taskViewAnswer.HasMore);
		}

		private static JsonObject MakePathItem(B.TaskList taskList,long? inboxUserNum) {
			return new JsonObject { ["TaskList"]=TasksKit.ToJson(taskList),["TaskListETag"]="\"p\"",["InboxUserNum"]=inboxUserNum,["IsArchived"]=false };
		}

		///<summary>The order is the answer's, whatever the program's own would be.</summary>
		[TestMethod]
		public void View_KeepsTheOrder() {
			TaskViewAnswer taskViewAnswer=Read(FakeTasksApi.MakeView(new long[] { 33,31,32 }.Select(x => FakeTasksApi.MakeTask(MakeTask(x,y => y.DateTimeEntry=_day.AddHours(x%7))))));
			CollectionAssert.AreEqual(new long[] { 33,31,32 },taskViewAnswer.Tasks.Select(x => x.Task.TaskNum).ToArray());
		}

		///<summary>Null is said, and means something; missing is refused, and never read as "none".</summary>
		[TestMethod]
		public void View_AMissingMember_IsRefused() {
			JsonObject jsonObject=FakeTasksApi.MakeView(new[] { FakeTasksApi.MakeTask(MakeTask(31)) },new[] { FakeTasksApi.MakeList(new B.TaskList { TaskListNum=15,Descript="Recalls" }) });
			jsonObject["TaskListNums"]=null;
			TaskViewAnswer taskViewAnswer=Read(jsonObject);
			Assert.IsNull(taskViewAnswer.TaskListNums,"Any list.");
			Assert.IsNull(taskViewAnswer.CountPatient);
			Assert.IsFalse(taskViewAnswer.HasMore);
			foreach(string name in new[] { "Path","Lists","Tasks","TaskCount","NewCount","References","Counts","TaskListNums","UserNums","Covers" }) {
				JsonObject jsonObjectWithout=FakeTasksApi.FromNetwork(jsonObject);
				jsonObjectWithout.Remove(name);
				AssertRefused(() => TaskViewAnswer.Read(jsonObjectWithout),name);
			}
			foreach(string name in new[] { "Task","TaskETag","IsUnread","IsNew","TaskListDescript","TaskListPath","Attachments","About","Notes","NoteCount" }) {
				JsonObject jsonObjectWithout=FakeTasksApi.FromNetwork(jsonObject);
				jsonObjectWithout["Tasks"]![0]!.AsObject().Remove(name);
				AssertRefused(() => TaskViewAnswer.Read(jsonObjectWithout),name);
			}
			foreach(string name in new[] { "TaskList","TaskListETag","Above","InboxUserNum","NewCount","IsSubscribed","IsBlocked","IsArchived" }) {
				JsonObject jsonObjectWithout=FakeTasksApi.FromNetwork(jsonObject);
				jsonObjectWithout["Lists"]![0]!.AsObject().Remove(name);
				AssertRefused(() => TaskViewAnswer.Read(jsonObjectWithout),name);
			}
		}

		///<summary>The error names the member, not what stood in it.</summary>
		[TestMethod]
		public void View_AWrongMember_IsRefusedWithoutItsValue() {
			JsonObject jsonObject=FakeTasksApi.MakeView(new[] { FakeTasksApi.MakeTask(MakeTask(31),FakeTasksApi.MakeAboutPatient(5,"Sample","Jane")) });
			jsonObject["Tasks"]![0]!["About"]!["PatNum"]="Jane Sample";
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Read(jsonObject));
			StringAssert.Contains(apiException.ToString(),"About");
			Assert.IsFalse(apiException.ToString().Contains("Jane",StringComparison.Ordinal));
		}

		[TestMethod]
		public void Edit_EveryMemberArrives_AndWhatIsNotRequiredMayBeMissing() {
			B.Task task=MakeTask(31,x => { x.TaskListNum=12; x.ObjectType=B.TaskObjectType.Patient; x.KeyNum=5; });
			B.TaskList taskList=new B.TaskList { TaskListNum=12,Descript="Front desk" };
			JsonObject jsonObject=FakeTasksApi.MakeEdit(task,taskList,5,new B.TaskNote { TaskNoteNum=41,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_day,Note="First" });
			TaskEditAnswer taskEditAnswer=TaskEditAnswer.Read(FakeTasksApi.FromNetwork(jsonObject));
			Assert.IsTrue(taskEditAnswer.Task.IsUnread);
			Assert.AreEqual("Front desk",taskEditAnswer.Task.ParentDesc);
			Assert.AreEqual("First",taskEditAnswer.Notes.Single().Note);
			Assert.IsTrue(taskEditAnswer.May.EditDescription);
			Assert.IsFalse(taskEditAnswer.May.Delete);
			CollectionAssert.AreEqual(new long[] { 5 },taskEditAnswer.PatNums.ToArray(),"By PatNum, which the specification requires.");
			Assert.IsNull(taskEditAnswer.TaskListNums);
			Assert.IsNull(taskEditAnswer.UserNums);
			Assert.IsNull(taskEditAnswer.Readers);
			Assert.IsNull(taskEditAnswer.History);
			Assert.IsNull(taskEditAnswer.ReminderCount);
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5,6) };
			jsonObject["TaskListNums"]=new JsonArray(12,3);
			jsonObject["UserNums"]=null;
			jsonObject["TaskListPath"]=new JsonArray("Office","Front desk");
			jsonObject["About"]=FakeTasksApi.MakeAboutPatient(5,"Sample","Jane");
			jsonObject["ReminderCount"]=2;
			jsonObject["Readers"]=new JsonArray(new JsonObject { ["UserNum"]=8,["IsUnread"]=true });
			jsonObject["Attachments"]=new JsonArray(MakeAttachment(51,81,new JsonObject { ["Description"]="Lab slip",["DateCreated"]="2026-09-01T09:00:00-07:00",["DocCategory"]=140,["PatNum"]=5 }),
				MakeAttachment(52,82,null));
			JsonObject jsonObjectHist=TasksKit.ToJson(new B.TaskHist(task) { TaskHistNum=61,UserNumHist=8,DateTStamp=_day.AddHours(12),IsNoteChange=true });
			jsonObject["History"]=new JsonArray(jsonObjectHist);
			taskEditAnswer=TaskEditAnswer.Read(FakeTasksApi.FromNetwork(jsonObject));
			CollectionAssert.AreEquivalent(new long[] { 5,6 },taskEditAnswer.PatNums.ToArray());
			CollectionAssert.AreEquivalent(new long[] { 3,12 },taskEditAnswer.TaskListNums!.ToArray());
			Assert.IsNull(taskEditAnswer.UserNums,"Any user.");
			Assert.AreEqual("Sample, Jane",taskEditAnswer.Task.PatientName);
			Assert.AreEqual(2,taskEditAnswer.ReminderCount);
			Assert.AreEqual(8,taskEditAnswer.Readers!.Single().UserNum);
			Assert.AreEqual("51,True,Lab slip,140;52,False,,0",string.Join(";",taskEditAnswer.Attachments.Select(x => string.Join(",",x.TaskAttachment.TaskAttachmentNum,x.HasDocument,x.DocumentDescription,x.DocCategory))));
			Assert.AreEqual(_day.AddHours(9),taskEditAnswer.Attachments[0].DateCreated);
			B.TaskHist taskHist=taskEditAnswer.History!.Single();
			Assert.AreEqual("61,8,True,31,Synthetic: call the lab",string.Join(",",taskHist.TaskHistNum,taskHist.UserNumHist,taskHist.IsNoteChange,taskHist.TaskNum,taskHist.Descript));
			Assert.AreEqual(_day.AddHours(12),taskHist.DateTStamp);
			foreach(string name in new[] { "Task","TaskETag","TaskList","InboxUserNum","PatNum","Notes","Attachments","IsUnread","May" }) {
				JsonObject jsonObjectWithout=FakeTasksApi.FromNetwork(jsonObject);
				jsonObjectWithout.Remove(name);
				AssertRefused(() => TaskEditAnswer.Read(jsonObjectWithout),name);
			}
		}

		private static JsonObject MakeAttachment(long taskAttachmentNum,long docNum,JsonObject? document) {
			JsonObject jsonObject=TasksKit.ToJson(new B.TaskAttachment { TaskAttachmentNum=taskAttachmentNum,TaskNum=31,DocNum=docNum,Description="Attached",TextValue="" });
			jsonObject["Document"]=document;
			return jsonObject;
		}

		[TestMethod]
		public void Edit_AsksForItsPartsOnlyWhenWanted() {
			Assert.IsNull(TaskEditAnswer.ToCall(31).Query);
			Assert.AreEqual("Parts=Readers,History",string.Join("&",TaskEditAnswer.ToCall(31,TaskEditParts.Readers|TaskEditParts.History).Query!.Select(x => x.Key+"="+x.Value)));
			Assert.AreEqual("getTaskEdit?TaskNum=31",ApiNamedScreen.Of(TaskEditAnswer.ToCall(31),typeof(JsonObject))!.Text);
		}

		[TestMethod]
		public void Search_EveryMemberArrives() {
			JsonObject jsonObject=new JsonObject { ["HasMore"]=true,["ServerDateTime"]="2026-09-01T10:00:00-07:00",["Items"]=new JsonArray(new JsonObject {
				["TaskNum"]=31,["TaskListNum"]=null,["TaskListPath"]="",["Descript"]="Synthetic: call the lab",["TaskStatus"]="Done",["DateTask"]="2026-09-01",["DateTimeOriginal"]=null,
				["DateTimeEntry"]="2026-09-01T09:00:00-07:00",["DateTimeFinished"]="2026-09-02T09:00:00-07:00",["UserNum"]=7,["ObjectType"]="Patient",["KeyNum"]=5,["PriorityDefNum"]=null,["Notes"]=new JsonArray() }) };
			TaskSearchHit taskSearchHit=TaskSearchReads.Read(FakeTasksApi.FromNetwork(jsonObject),out bool hasMore).Single();
			Assert.IsTrue(hasMore);
			Assert.IsTrue(taskSearchHit.IsDone);
			Assert.AreEqual(_day,taskSearchHit.DateTask);
			Assert.AreEqual(DateTime.MinValue,taskSearchHit.DateTimeOriginal);
			Assert.AreEqual(_day.AddHours(9),taskSearchHit.DateTimeEntry);
			Assert.AreEqual(_day.AddDays(1).AddHours(9),taskSearchHit.DateTimeFinished);
			Assert.AreEqual((B.TaskObjectType.Patient,5L,0L,0L),(taskSearchHit.ObjectType,taskSearchHit.KeyNum,taskSearchHit.TaskListNum,taskSearchHit.PriorityDefNum));
			JsonObject jsonObjectWithout=FakeTasksApi.FromNetwork(jsonObject);
			jsonObjectWithout["Items"]![0]!.AsObject().Remove("DateTimeFinished");
			AssertRefused(() => TaskSearchReads.Read(jsonObjectWithout,out _),"DateTimeFinished");
		}

		///<summary>Lists that are each other's parent end the path; they do not hang the window.</summary>
		[TestMethod]
		public void Tree_GivesEachListItsPath() {
			JsonObject MakeItem(long taskListNum,string descript,long? parent) => new JsonObject { ["TaskListNum"]=taskListNum,["Descript"]=descript,["Parent"]=parent,["DateTL"]=null,["DateType"]="None",
				["IsRepeating"]=false,["ObjectType"]="None",["TaskListStatus"]="Active",["GlobalTaskFilterType"]="Default",["DateTimeEntry"]=null,["InboxUserNums"]=FakeTasksApi.ToArray(new long[] { 7,8 }),
				["IsArchived"]=false,["IsSubscribed"]=taskListNum==12,["IsBlocked"]=false };
			TaskListTreeAnswer taskListTreeAnswer=TaskListTreeAnswer.Read(FakeTasksApi.FromNetwork(new JsonObject { ["ServerDateTime"]="2026-09-01T10:00:00-07:00",
				["Items"]=new JsonArray(MakeItem(12,"Front desk",3),MakeItem(3,"Office",null),MakeItem(20,"A",21),MakeItem(21,"B",20)) }));
			CollectionAssert.AreEqual(new long[] { 12,3,20,21 },taskListTreeAnswer.Rows.Select(x => x.TaskList.TaskListNum).ToArray(),"The answer's order.");
			Assert.AreEqual("Office/Front desk/",taskListTreeAnswer.GetPathText(12));
			Assert.AreEqual("B/A/",taskListTreeAnswer.GetPathText(20));
			Assert.AreEqual("",taskListTreeAnswer.GetPathText(99));
			Assert.IsTrue(taskListTreeAnswer.Get(12)!.IsSubscribed);
			CollectionAssert.AreEqual(new long[] { 7,8 },taskListTreeAnswer.Get(3)!.InboxUserNums.ToArray());
		}
		#endregion The answer

		#region Names
		[TestMethod]
		public void Names_ComeFromTheReferences_AndNothingIsReadForOneThatIsMissing() {
			JsonObject jsonObject=FakeTasksApi.MakeView(new[] {
				FakeTasksApi.MakeTask(MakeTask(31,x => x.Descript="Call about claim #1234")),FakeTasksApi.MakeTask(MakeTask(32,x => x.Descript="Call about claim #1235")),
				FakeTasksApi.MakeTask(MakeTask(33,x => x.Descript="Call about claim #1236")) });
			jsonObject["References"]=new JsonArray(
				new JsonObject { ["Kind"]="Claim",["Num"]=1234,["Text"]="claim #1234",["Name"]="the claim of Sample, Jane, 09/01/2026" },
				new JsonObject { ["Kind"]="Claim",["Num"]=1235,["Text"]="claim #1235",["Name"]="the claim of Somebody",["Withheld"]=true },
				new JsonObject { ["Kind"]="Spaceship",["Num"]=1236,["Text"]="claim #1236",["Name"]="never" });
			TaskViewAnswer taskViewAnswer=Read(jsonObject);
			(Dictionary<long,string> dictDescripts,Dictionary<long,string> _)=B.TaskTextNames.Name(taskViewAnswer.Tasks.Select(x => x.Task).ToList(),new List<B.TaskNote>(),taskViewAnswer.CreateNamer(false));
			string GetShown(long taskNum) => B.TaskTextNames.Get(dictDescripts,taskNum,taskViewAnswer.Tasks.First(x => x.Task.TaskNum==taskNum).Task.Descript);
			StringAssert.Contains(GetShown(31),"Sample, Jane");
			Assert.AreEqual("Call about claim #1235",GetShown(32),"Withheld: as stored.");
			Assert.AreEqual("Call about claim #1236",GetShown(33),"Not named: as stored.");
		}

		[TestMethod]
		public void Names_MoreThanAThousand() {
			List<ApiRecordReference> listReferences=Enumerable.Range(1,1500).Select(x => new ApiRecordReference { Kind="Patient",Num=x,Text="patient #"+x,Name="Sample"+x+", Jane" }).ToList();
			Assert.AreEqual(1500,TaskReferenceNames.GetBook(listReferences).Count);
			Assert.AreEqual(0,TaskReferenceNames.GetBook(null).Count);
			Assert.AreEqual(0,TaskReferenceNames.GetBook(new[] { new ApiRecordReference { Kind="Patient",Num=5,Name="two\r\nlines" },new ApiRecordReference { Kind="1",Num=5,Name="x" },
				new ApiRecordReference { Kind="Patient",Num=0,Name="x" } }).Count);
		}
		#endregion Names

		#region What a task is about
		[TestMethod]
		public void About_EveryKindOfTask() {
			string GetText(JsonObject? about,Action<B.Task>? action=null) {
				return Read(FakeTasksApi.MakeView(new[] { FakeTasksApi.MakeTask(MakeTask(31,action),about) })).Tasks.Single().GetTextBefore("Alex");
			}
			void AboutPatient(B.Task task) {
				task.ObjectType=B.TaskObjectType.Patient;
				task.KeyNum=5;
			}
			void AboutAppointment(B.Task task) {
				task.ObjectType=B.TaskObjectType.Appointment;
				task.KeyNum=71;
			}
			string appt="Sample, Jane "+new DateTime(2026,9,14,10,0,0)+" PerEx, BWX Late - ";
			string done="Done:"+_day.AddDays(1).ToShortDateString()+" - ";
			void Finish(B.Task task) {
				task.TaskStatus=B.TaskStatusEnum.Done;
				task.DateTimeFinished=_day.AddDays(1);
			}
			Assert.AreEqual("Alex - ",GetText(null));
			Assert.AreEqual("",GetText(null,x => x.Descript="==Alex wrote"));
			Assert.AreEqual("",GetText(null,x => x.UserNum=0));
			Assert.AreEqual("Sample, Jane - Alex - ",GetText(FakeTasksApi.MakeAboutPatient(5,"Sample","Jane"),AboutPatient));
			Assert.AreEqual("(patient deleted) - Alex - ",GetText(FakeTasksApi.MakeGone(),AboutPatient));
			Assert.AreEqual(appt+"Alex - ",GetText(MakeAboutAppointment(),AboutAppointment));
			Assert.AreEqual("Sample, Jane Unscheduled PerEx, BWX Late - Alex - ",GetText(MakeAboutAppointment("UnschedList",null),AboutAppointment));
			Assert.AreEqual("(appointment deleted) - Alex - ",GetText(FakeTasksApi.MakeGone(),AboutAppointment));
			//TB2: the appointment's text no longer takes the place of "Done:".
			Assert.AreEqual(done+appt+"Alex - ",GetText(MakeAboutAppointment(),x => { AboutAppointment(x); Finish(x); }));
			Assert.AreEqual(done+"(appointment deleted) - Alex - ",GetText(FakeTasksApi.MakeGone(),x => { AboutAppointment(x); Finish(x); }));
			Assert.AreEqual(done+"Sample, Jane - Alex - ",GetText(FakeTasksApi.MakeAboutPatient(5,"Sample","Jane"),x => { AboutPatient(x); Finish(x); }));
		}

		///<summary>A name that nobody read is not said to be of a deleted patient.</summary>
		[TestMethod]
		public void About_AnUnknownName_IsNotSaidToBeGone() {
			B.Task task=MakeTask(31,x => { x.ObjectType=B.TaskObjectType.Patient; x.KeyNum=5; });
			Assert.AreEqual("Alex - ",B.TaskAboutText.GetBefore(task,null,null,"Alex"));
			Assert.AreEqual("(patient deleted) - Alex - ",B.TaskAboutText.GetBefore(task,"",null,"Alex"));
		}
		#endregion What a task is about
	}
}
