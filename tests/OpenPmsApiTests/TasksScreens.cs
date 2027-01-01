// READS-TASKS, piece B9 (docs/port-notes/READS-TASKS.md, 1.6 and 6.3): the screens of the tasks and of the mailbox for their budgets (ReadBudgets.tsv). The program's own open screens and readers ask and take
// the answers, on a thread that stands for the window's; the drawing itself is the same both ways and is not measured. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class TasksScreens {
		private const int TASKS=60;
		private const int LISTS=20;
		private const int MESSAGES=200;
		private const string ADDRESS="ann@example.com";
		private static readonly DateTime _day=new DateTime(2026,9,1);
		private static readonly ConditionalWeakTable<ReadRig,Office> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Office>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Tasks, a tab or a list",x => Of(x).ShowTab(),x => Of(x).ReadTabDirect()) { Prepare=x => Of(x),Settle=x => Of(x).Settle() };
			yield return new ReadScreen("Edit Task opens",x => Of(x).ShowTask(),x => Of(x).ReadTaskDirect()) { Prepare=x => Of(x),Settle=x => Of(x).Settle() };
			yield return new ReadScreen("Search tasks",x => Of(x).Search(),x => Of(x).SearchDirect()) { Prepare=x => Of(x) };
			yield return new ReadScreen("A mailbox",x => Of(x).ShowMailbox(),x => Of(x).ReadMailboxDirect()) { Prepare=x => Of(x),Settle=x => Of(x).Settle() };
			yield return new ReadScreen("A message",x => Of(x).ShowMessage(),x => Of(x).ReadMessageDirect()) { Prepare=x => Of(x) };
		}

		private static Office Of(ReadRig readRig) => _conditionalWeakTable.GetValue(readRig,x => new Office(x));

		///<summary>Lists, tasks and a mailbox, served by the rig's stand-in, and where times are taken also in a scratch database behind the rig's relay.</summary>
		private sealed class Office {
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly FakeTasksApi _fakeTasksApi=new FakeTasksApi();
			private readonly List<long> _listTaskNums=new List<long>();
			private readonly List<long> _listEmailMessageNums=new List<long>();
			private readonly long _userNum=7;

			public Office(ReadRig readRig) {
				bool isDatabase=readRig.Database!="";
				string dbName="";
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				if(isDatabase) {
					dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
				}
				else {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
				}
				B.Security.CurUser=new B.Userod { UserNum=_userNum,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				ApiRows.FuncGetSessionOverride=() => readRig.Session;
				readRig.Server.FuncRaw=_fakeTasksApi.Answer;
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",_fakeTasksApi.Num,DateTimeOffset.Now),out _);
				TaskViewScreen.FuncGetEvents=() => apiEventStream;
				MailboxReads.FuncGetEvents=() => apiEventStream;
				FillTasks(isDatabase);
				FillMailbox(isDatabase);
				if(isDatabase) {
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				readRig.ListAtEnd.Add(() => {
					apiEventStream.Dispose();
					TaskViewScreen.FuncGetEvents=ApiConnection.GetEvents;
					MailboxReads.FuncGetEvents=ApiConnection.GetEvents;
					PracticeClock.FuncGetPracticeTimeOverride=null;
					ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
				});
			}

			///<summary>Every third task is about a patient, every third about an appointment; each has two notes.</summary>
			private void FillTasks(bool isDatabase) {
				List<JsonObject> listLists=new List<JsonObject>();
				for(int i=0;i<LISTS;i++) {
					B.TaskList taskList=new B.TaskList { TaskListNum=i+1,Descript="List "+i };
					if(isDatabase) {
						B.Crud.TaskListCrud.Insert(taskList);
					}
					listLists.Add(FakeTasksApi.MakeList(taskList));
				}
				List<JsonObject> listTasks=new List<JsonObject>();
				List<JsonNode?> listHits=new List<JsonNode?>();
				for(int i=0;i<TASKS;i++) {
					long patNum=i+1;
					long aptNum=i+1;
					if(isDatabase && i%3>0) {
						patNum=B.Crud.PatientCrud.Insert(new B.Patient { LName="Sampleton",FName="Sam",PatStatus=B.PatientStatus.Patient,Birthdate=new DateTime(1980,3,4) });
						aptNum=i%3==2 ? B.Crud.AppointmentCrud.Insert(new B.Appointment { PatNum=patNum,AptDateTime=_day,AptStatus=B.ApptStatus.Scheduled,Pattern="/XX/" }) : 0;
					}
					B.TaskObjectType taskObjectType=(B.TaskObjectType)(i%3);
					B.Task task=new B.Task { TaskNum=i+1,Descript="Synthetic "+i,DescriptOverride="",UserNum=_userNum,DateTimeEntry=_day.AddMinutes(i),DateTimeOriginal=_day.AddMinutes(i),ObjectType=taskObjectType,
						KeyNum=taskObjectType==B.TaskObjectType.Patient ? patNum : taskObjectType==B.TaskObjectType.Appointment ? aptNum : 0 };
					if(isDatabase) {
						task.TaskNum=B.Crud.TaskCrud.Insert(task);
					}
					_listTaskNums.Add(task.TaskNum);
					B.TaskNote[] arrayTaskNotes=Enumerable.Range(1,2).Select(x => new B.TaskNote { TaskNoteNum=i*2+x,TaskNum=task.TaskNum,UserNum=_userNum,DateTimeNote=_day.AddHours(x),Note="A note "+x }).ToArray();
					if(isDatabase) {
						arrayTaskNotes.ToList().ForEach(x => B.Crud.TaskNoteCrud.Insert(x));
					}
					listTasks.Add(FakeTasksApi.MakeTask(task,taskObjectType==B.TaskObjectType.Patient ? FakeTasksApi.MakeAboutPatient(patNum,"Sampleton","Sam") : null,arrayTaskNotes));
					if(i<TaskSideReads.SearchLimit) {
						listHits.Add(new JsonObject { ["TaskNum"]=task.TaskNum,["TaskListNum"]=null,["TaskListPath"]="",["Descript"]=task.Descript,["TaskStatus"]="New",["DateTask"]=null,
							["DateTimeOriginal"]="2026-09-01T09:00:00-07:00",["DateTimeEntry"]="2026-09-01T09:00:00-07:00",["DateTimeFinished"]=null,["UserNum"]=_userNum,["ObjectType"]="None",["KeyNum"]=null,
							["PriorityDefNum"]=null,["Notes"]=new JsonArray() });
					}
					if(i==1) {
						_fakeTasksApi.DictAnswers["/tasks/"+task.TaskNum.ToString(CultureInfo.InvariantCulture)+"/Edit"]=FakeTasksApi.MakeEdit(task,null,patNum,arrayTaskNotes);
					}
				}
				_fakeTasksApi.DictAnswers["/tasks/View"]=FakeTasksApi.MakeView(listTasks,listLists,taskListNums:new long[] { 0 });
				_fakeTasksApi.DictAnswers["/tasks/Search"]=new JsonObject { ["Items"]=new JsonArray(listHits.ToArray()),["HasMore"]=true,["ServerDateTime"]="2026-09-01T10:00:00-07:00" };
			}

			private void FillMailbox(bool isDatabase) {
				List<JsonNode?> listRows=new List<JsonNode?>();
				for(int i=0;i<MESSAGES;i++) {
					B.EmailMessage emailMessage=new B.EmailMessage { EmailMessageNum=i+1,FromAddress="sample@example.com",ToAddress=ADDRESS,RecipientAddress=ADDRESS,Subject="Subject "+i,BodyText="Hello",
						MsgDateTime=_day.AddMinutes(i),SentOrReceived=B.EmailSentOrReceived.Received,CcAddress="",BccAddress="",RawEmailIn="",Attachments=new List<B.EmailAttach>() };
					if(isDatabase) {
						emailMessage.EmailMessageNum=B.Crud.EmailMessageCrud.Insert(emailMessage);
					}
					_listEmailMessageNums.Add(emailMessage.EmailMessageNum);
					listRows.Add(new JsonObject { ["EmailMessageNum"]=emailMessage.EmailMessageNum,["PatNum"]=null,["PatNumSubj"]=null,["FromAddress"]="sample@example.com",["ToAddress"]=ADDRESS,
						["RecipientAddress"]=ADDRESS,["Subject"]=emailMessage.Subject,["BodyStart"]="Hello",["MsgDateTime"]="2026-09-01T09:00:00-07:00",["SentOrReceived"]="Received",["HideIn"]=new JsonArray(),
						["MsgType"]="Manual",["FailReason"]="",["ETag"]="\"m1\"",["Signature"]="None",["Attachments"]=new JsonArray(),["PatientName"]=null });
				}
				_fakeTasksApi.DictAnswers["/emailmessages/Search"]=new JsonObject { ["EmailAddressNum"]=3,["EmailAddressNums"]=new JsonArray(3),["Items"]=new JsonArray(listRows.ToArray()),["HasMore"]=false,
					["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-09-01T10:00:00-07:00" };
				_fakeTasksApi.DictAnswers["/emailmessages/"+_listEmailMessageNums[0].ToString(CultureInfo.InvariantCulture)]=new JsonObject { ["EmailMessageNum"]=_listEmailMessageNums[0],["PatNum"]=null,
					["FromAddress"]="sample@example.com",["ToAddress"]=ADDRESS,["Subject"]="Subject 0",["BodyText"]="Hello",["RawEmailIn"]="",["MsgDateTime"]="2026-09-01T09:00:00-07:00",
					["SentOrReceived"]="Received",["HideIn"]=new JsonArray(),["MsgType"]="Manual",["HtmlType"]="Regular" };
			}

			#region Through the API
			///<summary>func gets what to call with the answer, and starts the screen.</summary>
			private void RunUntilShown<TBody>(Func<Action<TBody>,IDisposable> func,Action<TBody> actionCheck) where TBody:class {
				TBody? body=null;
				using IDisposable disposable=func(x => body=x);
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(body==null) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"Nothing was shown.");
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
				actionCheck(body);
			}

			///<summary>A call that comes late is a call too.</summary>
			public void Settle() => Thread.Sleep(1000);

			public void ShowTab() {
				RunUntilShown<TaskViewAnswer>(x => {
					ApiScreenRefresh<TaskViewAnswer> apiScreenRefresh=TaskViewScreen.Create(new TaskViewQuestion { Tab=TaskViewTab.Main },_userNum,x,_blockingCollection.Add,_ => { },false,TimeProvider.System);
					apiScreenRefresh.Start();
					return apiScreenRefresh;
				},x => Assert.AreEqual(TASKS,x.Tasks.Count));
			}

			public void ShowTask() {
				RunUntilShown<TaskEditAnswer>(x => {
					TaskEditScreen taskEditScreen=new TaskEditScreen(_listTaskNums[1],_userNum,x,(isGone,exception) => { },_blockingCollection.Add,TimeProvider.System);
					taskEditScreen.Start();
					return taskEditScreen;
				},x => Assert.AreEqual(2,x.Notes.Count));
			}

			public void Search() {
				Assert.AreEqual(TaskSideReads.SearchLimit,TaskSideReads.SearchAsync(new TaskSearch { Including="Synthetic" },isLimited:true,CancellationToken.None).GetAwaiter().GetResult().Count);
			}

			public void ShowMailbox() {
				RunUntilShown<MailboxAnswer>(x => {
					ApiScreenRefresh<MailboxAnswer> apiScreenRefresh=MailboxReads.Create(new MailboxQuestion { EmailAddressNum=3 },_userNum,x,_blockingCollection.Add,_ => { },TimeProvider.System);
					apiScreenRefresh.Start();
					return apiScreenRefresh;
				},x => Assert.AreEqual(MESSAGES,x.Messages.Count));
			}

			public void ShowMessage() {
				B.EmailMessage emailMessageRow=new B.EmailMessage { EmailMessageNum=_listEmailMessageNums[0],SentOrReceived=B.EmailSentOrReceived.Received,Attachments=new List<B.EmailAttach>() };
				Assert.AreEqual("Hello",MessageReads.ReadAsync(emailMessageRow,CancellationToken.None).GetAwaiter().GetResult()!.BodyText);
			}
			#endregion Through the API

			#region What the windows read from the database
			///<summary>UserControlTasks.RefreshMainLists and FillGrid.</summary>
			public void ReadTabDirect() {
				Assert.AreEqual(LISTS,B.TaskLists.RefreshMainTrunk(_userNum,B.TaskType.Normal).Count);
				List<B.Task> listTasks=B.Tasks.RefreshMainTrunk(false,DateTime.MinValue,_userNum,B.TaskType.Normal);
				Assert.AreEqual(TASKS,listTasks.Count);
				List<long> listTaskNums=listTasks.Select(x => x.TaskNum).ToList();
				B.TaskAttachments.GetForTaskNums(listTaskNums);
				Assert.AreEqual(TASKS*2,B.TaskNotes.RefreshForTasks(listTaskNums).Count);
				Assert.AreEqual(TASKS/3,B.Tasks.GetApptObjDescripts(listTasks.Where(x => x.ObjectType==B.TaskObjectType.Appointment).Select(x => x.KeyNum).ToList()).Count);
			}

			///<summary>FormTaskEdit's Load.</summary>
			public void ReadTaskDirect() {
				B.Task task=B.Tasks.GetOne(_listTaskNums[1]);
				B.TaskLists.GetMailboxUserNum(task.TaskListNum);
				Assert.AreEqual(2,B.TaskNotes.GetForTask(task.TaskNum).Count);
				B.TaskAttachments.GetManyByTaskNum(task.TaskNum);
				Assert.IsNotNull(B.Patients.GetPat(task.KeyNum));
			}

			public void SearchDirect() {
				DataTable table=B.Tasks.GetDataSet(0,new List<long>(),new List<long>()," "," "," "," ","Synthetic","",0,0,true,true,false,true,false);
				Assert.AreEqual(TaskSideReads.SearchLimit,table.Rows.Count);
			}

			///<summary>FormEmailInbox.RefreshInboxEmailList.</summary>
			public void ReadMailboxDirect() {
				Assert.AreEqual(MESSAGES,B.EmailMessages.GetMailboxForAddress(new B.EmailAddress { EmailUsername=ADDRESS,SenderAddress="" },DateTime.MinValue,DateTime.MinValue,B.MailboxType.Inbox).Count);
			}

			public void ReadMessageDirect() {
				Assert.AreEqual("Hello",B.EmailMessages.GetOne(_listEmailMessageNums[0]).BodyText);
			}
			#endregion What the windows read from the database
		}
	}
}
