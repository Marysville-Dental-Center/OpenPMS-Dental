// READS-TASKS, piece B5 (docs/port-notes/READS-TASKS.md, 6.3): the windows beside the Tasks area over the stand-in API: Search, the tasks of an appointment, choosing a list, the inboxes and the blocked
// lists. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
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
	public class TaskSideReadTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const string TIME="2026-09-01T10:00:00-07:00";
		private const string NO_ANSWER="This could not be read. Please try again.";
		private static readonly DateTime _day=new DateTime(2026,9,1);
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private int _status=200;
		private string _code="";

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => _status==200 ? _api.Answer(x) : new FakeRawAnswer { Status=_status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="No.",["status"]=_status,["code"]=_code }.ToJsonString()) };
			List<B.Def> listDefs=Enumerable.Range(0,21).Select(x => new B.Def { DefNum=100+x,Category=B.DefCat.ProgNoteColors,ItemOrder=x,ItemName="Color "+x,ItemColor=System.Drawing.Color.FromArgb(x,0,0) }).ToList();
			listDefs.Add(new B.Def { DefNum=1,Category=B.DefCat.TaskPriorities,ItemName="Urgent" });
			TasksKit.FillDefs(listDefs.ToArray());
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		#region The windows
		private void Run<TForm>(Func<TForm> funcCreate,Func<TForm,Task> func) where TForm:Form {
			ApiSendAsyncTests.RunInWindow(async form => {
				using TForm window=funcCreate();
				window.ShowInTaskbar=false;
				window.Opacity=0;
				window.Show(form);
				await SettleAsync();
				await func(window);
			});
		}

		private async Task SettleAsync() {
			int count=-1;
			while(count!=_kit.Server.GetRequests().Count) {
				count=_kit.Server.GetRequests().Count;
				await Task.Delay(250);
			}
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Set(Form form,string name,string text) => Get<Control>(form,name).Text=text;

		private static object? Call(Form form,string method,params object?[] arrayArguments) => form.GetType().GetMethod(method,FLAGS)!.Invoke(form,arrayArguments);

		private static string GetRows(Form form,string grid,params int[] arrayColumns) {
			return string.Join("\n",Get<GridOD>(form,grid).ListGridRows.Select(x => string.Join("|",arrayColumns.Select(y => x.Cells[y].Text))));
		}

		private List<(string request,string body)> TakeAsked() {
			lock(_api.ListAsked) {
				List<(string request,string body)> listAsked=_api.ListAsked.ToList();
				_api.ListAsked.Clear();
				return listAsked;
			}
		}
		#endregion The windows

		#region Search
		private static JsonObject MakeHit(long taskNum,string descript,int day,bool isDone=false,long? patNum=null,params JsonObject[] arrayNotes) {
			return new JsonObject { ["TaskNum"]=taskNum,["TaskListNum"]=12,["TaskListPath"]="Office/Front desk",["Descript"]=descript,["TaskStatus"]=isDone ? "Done" : "New",["DateTask"]=null,
				["DateTimeOriginal"]="2026-09-"+day.ToString("00")+"T09:00:00-07:00",["DateTimeEntry"]="2026-09-"+day.ToString("00")+"T09:00:00-07:00",["DateTimeFinished"]=isDone ? "2026-09-20T09:00:00-07:00" : null,
				["UserNum"]=TasksKit.UserNumMe,["ObjectType"]=patNum==null ? "None" : "Patient",["KeyNum"]=patNum,["PriorityDefNum"]=null,["Notes"]=new JsonArray(arrayNotes.Select(x => (JsonNode?)x).ToArray()) };
		}

		private static JsonObject MakeResult(bool hasMore,params JsonObject[] arrayHits) {
			return new JsonObject { ["HasMore"]=hasMore,["ServerDateTime"]=TIME,["Items"]=new JsonArray(arrayHits.Select(x => (JsonNode?)x).ToArray()) };
		}

		[TestMethod]
		public void Search_AsksOnceWithWhatIsTyped_AndShowsTheTasksWithTheirLists() {
			JsonObject jsonObjectNote=TasksKit.ToJson(new B.TaskNote { TaskNoteNum=41,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_day.AddHours(10),Note="Left a message" });
			_api.DictAnswers["/tasks/Search"]=MakeResult(hasMore:true,MakeHit(30,"Older",3,isDone:true),MakeHit(31,"Newer",5,patNum:5,arrayNotes:jsonObjectNote));
			Run(() => new FormTaskSearch(),async form => {
				Assert.AreEqual(0,TakeAsked().Count,"Nothing before Refresh.");
				Assert.IsFalse(Get<Control>(form,"checkReportServer").Visible);
				Set(form,"textIncluding","crown \"Sample, Jane\"");
				Set(form,"textExcluding","lab");
				Set(form,"textTaskList","Front");
				Set(form,"textPatNum","5");
				Call(form,"butRefresh_Click",null,EventArgs.Empty);
				Assert.IsFalse(Get<Control>(form,"butRefresh").Enabled);
				await SettleAsync();
				(string request,string body)=TakeAsked().Single();
				Assert.AreEqual("POST /tasks/Search",request);
				JsonObject jsonObject=JsonNode.Parse(body)!.AsObject();
				Assert.AreEqual("crown \"Sample, Jane\"|lab|Front|5|50",string.Join("|",new[] { "Including","Excluding","TaskListName","PatNum","Limit" }.Select(x => jsonObject[x]?.ToString())));
				Assert.IsFalse(new[] { "UserNum","PriorityDefNum","DateCreatedStart","DateCreatedEnd","DateCompletedStart","DateCompletedEnd" }.Any(x => jsonObject[x]!=null),body);
				Assert.IsTrue(Get<Control>(form,"butRefresh").Enabled);
				Assert.AreEqual("In List: Office/Front desk\nCompleted In List: Office/Front desk",GetRows(form,"gridTasks",2));//the newest first
				string note=Get<GridOD>(form,"gridTasks").ListGridRows[0].Note;
				Assert.AreEqual("Example - Newer\r\n==Example - "+_day.ToShortDateString()+" "+_day.AddHours(10).ToShortTimeString()+" - Left a message",note);
				Assert.AreEqual(B.TaskObjectType.Patient,((B.Task)Call(form,"GetTask",31L)!).ObjectType);//Go To asks nobody
				Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("crown",StringComparison.Ordinal)),"Not in the log.");
			});
		}

		[TestMethod]
		public void Search_WithoutTheLimit_TakesAllPages_EachTaskOnce() {
			List<string> listOffsets=new List<string>();
			_kit.Server.FuncRaw=x => {
				JsonObject jsonObject=JsonNode.Parse(x.Body)!.AsObject();
				listOffsets.Add(jsonObject["Limit"]+"/"+(jsonObject["Offset"]?.ToString()??"0"));
				_api.DictAnswers["/tasks/Search"]=listOffsets.Count==1 ? MakeResult(true,MakeHit(30,"A",3),MakeHit(31,"B",5)) : MakeResult(false,MakeHit(31,"B",5),MakeHit(32,"C",9));
				return _api.Answer(x);
			};
			List<TaskSearchHit> listHits=TaskSideReads.SearchAsync(new TaskSearch(),false,CancellationToken.None).GetAwaiter().GetResult();
			Assert.AreEqual("1000/0, 1000/2",string.Join(", ",listOffsets));
			Assert.AreEqual("32, 31, 30",string.Join(", ",listHits.Select(x => x.TaskNum)));
		}

		[TestMethod]
		public void Search_ForAListThatIsNotThere_SaysSo_AndKeepsTheRows() {
			_api.DictAnswers["/tasks/Search"]=MakeResult(false,MakeHit(30,"A",3));
			Run(() => new FormTaskSearch(new List<long> { 30 }),async form => {
				Assert.AreEqual("[30]",JsonNode.Parse(TakeAsked().Single().body)!["TaskNums"]!.ToJsonString());
				Assert.AreEqual(1,Get<GridOD>(form,"gridTasks").ListGridRows.Count);
				_status=422;
				_code="task_list_not_found";
				Set(form,"textTaskList","None like this");
				Call(form,"butRefresh_Click",null,EventArgs.Empty);
				await SettleAsync();
				_status=503;
				_code="unavailable";
				Call(form,"butRefresh_Click",null,EventArgs.Empty);
				await SettleAsync();
				await Task.Delay(1500);//a call that found nobody is made again
				Assert.AreEqual("Task List not found.|"+NO_ANSWER,string.Join("|",_kit.ListShown));
				Assert.AreEqual(1,Get<GridOD>(form,"gridTasks").ListGridRows.Count);
				Assert.IsTrue(Get<Control>(form,"butRefresh").Enabled);
			});
		}
		#endregion Search

		[TestMethod]
		public void TasksOfAnAppointment_AreOneQuestion() {
			JsonObject jsonObjectTask=FakeTasksApi.MakeTask(new B.Task { TaskNum=31,TaskListNum=12,Descript="Confirm",DescriptOverride="",UserNum=TasksKit.UserNumMe,ObjectType=B.TaskObjectType.Appointment,KeyNum=77,
				DateTimeEntry=_day.AddHours(9),DateTimeOriginal=_day.AddHours(9) });
			jsonObjectTask["TaskListPath"]=new JsonArray("Office","Front desk");
			_api.DictAnswers["/tasks/View"]=FakeTasksApi.MakeView(new[] { jsonObjectTask });
			Run(() => new FormTasksForAppt(77),form => {
				Assert.AreEqual("GET /tasks/View?Tab=Appointment&AptNum=77",TakeAsked().Single().request);
				Assert.AreEqual(_day.ToShortDateString()+"||In List: Office/Front desk",GetRows(form,"gridMain",0,1,2));
				Assert.AreEqual("Example - Confirm",Get<GridOD>(form,"gridMain").ListGridRows[0].Note);
				return Task.CompletedTask;
			});
		}

		#region The three windows of the lists
		private static JsonObject MakeRow(long taskListNum,string descript,long parent=0,string objectType="None",string dateType="None",bool isArchived=false,bool isSubscribed=false) {
			return new JsonObject { ["TaskListNum"]=taskListNum,["Descript"]=descript,["Parent"]=parent==0 ? (long?)null : parent,["DateTL"]=dateType=="None" ? null : "2026-09-01",["DateType"]=dateType,["IsRepeating"]=false,
				["ObjectType"]=objectType,["TaskListStatus"]=isArchived ? "Archived" : "Active",["GlobalTaskFilterType"]="Default",["DateTimeEntry"]=null,["InboxUserNums"]=new JsonArray(),
				["IsArchived"]=isArchived,["IsSubscribed"]=isSubscribed,["IsBlocked"]=false };
		}

		private void ServeTree() {
			B.Security.CurUser.TaskListInBox=13;
			B.Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { B.Security.CurUser },"Userod"));
			_api.DictAnswers["/tasklists/Tree"]=new JsonObject { ["ServerDateTime"]=TIME,["Items"]=new JsonArray(
				MakeRow(12,"Front desk",3,"Patient",isSubscribed:true),MakeRow(13,"Inbox of Example"),MakeRow(3,"Office"),MakeRow(14,"Old",3,"Patient",isArchived:true),MakeRow(15,"Recalls",12,"Patient"),
				MakeRow(16,"Today",dateType:"Day")) };
		}

		[TestMethod]
		public void ChoosingAList_IsOneQuestion_WithPathsAndTheOwnInboxFirst() {
			ServeTree();
			Run(() => new FormTaskListSelect(B.TaskObjectType.Patient),form => {
				Assert.AreEqual("GET /tasklists/Tree",TakeAsked().Single().request);
				Assert.AreEqual("My Inbox: Inbox of Example|\nFront desk|Office\nRecalls|Office>Front desk",GetRows(form,"gridMain",0,1));
				Set(form,"textFilter","reca");
				Assert.AreEqual("Recalls|Office>Front desk",GetRows(form,"gridMain",0,1));
				Set(form,"textFilter","");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIncludeAll").Checked=true;
				Call(form,"FillGrid");
				Assert.AreEqual("My Inbox: Inbox of Example|\nFront desk|Office\nInbox of Example|\nOffice|\nRecalls|Office>Front desk",GetRows(form,"gridMain",0,1));
				Assert.AreEqual(0,TakeAsked().Count);
				return Task.CompletedTask;
			});
		}

		[TestMethod]
		public void Inboxes_OfferTheListsOfTheTopLevel_AndNothingIsSavedWithoutThem() {
			ServeTree();
			Run(() => new FormTaskInboxSetup(),form => {
				Assert.AreEqual("GET /tasklists/Tree",TakeAsked().Single().request);
				OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listMain");
				Assert.AreEqual("none, Inbox of Example, Office",string.Join(", ",Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x))));
				Assert.AreEqual("Example|Inbox of Example",GetRows(form,"gridMain",0,1));
				Assert.IsTrue(Get<Control>(form,"butSave").Enabled);
				return Task.CompletedTask;
			});
			_status=503;
			_code="unavailable";
			Run(() => new FormTaskInboxSetup(),async form => {
				await Task.Delay(1500);
				Assert.IsFalse(Get<Control>(form,"butSave").Enabled);
				Assert.AreEqual(NO_ANSWER,_kit.ListShown.Single());
			});
		}

		[TestMethod]
		public void BlockedLists_AreTheOnesSubscribedTo_WithThoseAboveAndBelow() {
			ServeTree();
			B.UserOdPrefs.FillCacheFromTable(B.Crud.UserOdPrefCrud.ListToTable(new List<B.UserOdPref> {
				new B.UserOdPref { UserOdPrefNum=1,UserNum=TasksKit.UserNumMe,Fkey=15,FkeyType=B.UserOdFkeyType.TaskListBlock,ValueString="1" } },"UserOdPref"));
			Run(() => new FormTaskListBlocks(),form => {
				Assert.AreEqual("GET /tasklists/Tree",TakeAsked().Single().request);
				static string GetText(TreeNode treeNode) => treeNode.Text+(treeNode.Checked ? "*" : "")+"("+string.Join(",",treeNode.Nodes.Cast<TreeNode>().Select(GetText))+")";
				Assert.AreEqual("Office(Front desk(Recalls*()))",string.Join(",",Get<TreeView>(form,"treeSubscriptions").Nodes.Cast<TreeNode>().Select(GetText)));
				return Task.CompletedTask;
			});
		}

		///<summary>READS-SETUP: Predeterminations' setup offers the lists of one answer, and names the archived one that is set. No database exists here.</summary>
		[TestMethod]
		public void PredeterminationsSetup_OffersTheListsOfOneAnswer_AndNamesTheArchivedOneThatIsSet() {
			ServeTree();
			string job="{\"JobNum\":5,\"JobType\":\"PredeterminationFollowUp\",\"Name\":\"Predeterminations\",\"Enabled\":true,\"State\":\"Idle\",\"StartAt\":\""+TIME+"\",\"Trigger\":{\"Kind\":\"Interval\"},"
				+"\"Settings\":{\"DaysBeforeAppointment\":4,\"Task\":{\"TaskListNum\":14}}}";
			_api.DictAnswers["/workflow/jobs"]=new JsonObject { ["Items"]=new JsonArray(JsonNode.Parse(job)),["Next"]=null,["ServerDateTime"]=TIME };
			_api.DictAnswers["/workflow/jobs/5"]=JsonNode.Parse(job)!.AsObject();
			FieldInfo fieldInfoAddress=typeof(ApiConnection).GetField("_apiAddress",FLAGS)!;
			FieldInfo fieldInfoIsRead=typeof(ApiConnection).GetField("_isAddressRead",FLAGS)!;
			(object? address,object? isRead)=(fieldInfoAddress.GetValue(null),fieldInfoIsRead.GetValue(null));
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(_kit.Server.Address,new List<string>());
			try {
				fieldInfoAddress.SetValue(null,ApiAddress.Parse(_kit.Server.Address));
				fieldInfoIsRead.SetValue(null,true);
				ApiConnection.TransportOverride=apiTransport;
				Run(() => new FormPredeterminationSetup(),async form => {
					OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,"comboTaskList");
					for(int i=0;i<20 && !comboBox.Enabled;i++) {
						await Task.Delay(250);
					}
					Assert.IsTrue(comboBox.Enabled,Get<Control>(form,"labelFollowUpStatus").Text);
					CollectionAssert.AreEqual(new[] { "GET /tasklists/Tree" },TakeAsked().Select(x => x.request).Where(x => x.Contains("tasklists",StringComparison.Ordinal)).ToList());
					Assert.AreEqual("The front desk's (the API's default), Front desk, Inbox of Example, Office, Recalls, Old",
						string.Join(", ",Enumerable.Range(0,comboBox.Items.Count).Select(x => comboBox.Items.GetTextShowingAt(x))));
					Assert.AreEqual(5,comboBox.SelectedIndex);
					Assert.AreEqual("4",Get<Control>(form,"textDaysBefore").Text);
				});
			}
			finally {
				ApiConnection.TransportOverride=null;
				ApiConnection.EndSession();
				fieldInfoAddress.SetValue(null,address);
				fieldInfoIsRead.SetValue(null,isRead);
			}
		}
		#endregion The three windows of the lists
	}
}
