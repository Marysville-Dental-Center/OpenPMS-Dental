// READS-TASKS, the rest (docs/port-notes/READS-TASKS.md, 6.4): what a click in the Tasks area or in Edit Task asks the OpenPMS API for once: whom a task is about, a task that may be gone, what is in a list
// before it is deleted, and the list of a new task. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	///<summary>Closes each message box of this thread that opens, and keeps its text.</summary>
	internal sealed class MessageBoxesClosed:IDisposable {
		private readonly Timer _timer=new Timer { Interval=50 };
		public List<string> ListTexts { get; }=new List<string>();

		public MessageBoxesClosed() {
			_timer.Tick+=(sender,e) => {
				foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible && x.GetType().Name=="FormUiMessageBox").ToList()) {
					ListTexts.Add(string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text)));
					form.Close();
				}
			};
			_timer.Start();
		}

		public void Dispose() {
			_timer.Dispose();
		}
	}

	[TestClass]
	public class TaskClickReadTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTime _day=new DateTime(2026,9,1);
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			TasksKit.FillDefs(Enumerable.Range(0,21).Select(x => new B.Def { DefNum=100+x,Category=B.DefCat.ProgNoteColors,ItemOrder=x,ItemName="Color "+x }).Append(
				new B.Def { DefNum=1,Category=B.DefCat.TaskPriorities,ItemName="Urgent" }).ToArray());
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private void StorePatient(long patNum,string lName,string fName) {
			_kit.Api.Documents["/patients/"+patNum]=ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),new B.Patient { PatNum=patNum,LName=lName,FName=fName,MiddleI="",Preferred="" });
		}

		private static B.Task MakeTask(long taskNum,string reminderGroupId="") {
			return new B.Task { TaskNum=taskNum,TaskListNum=12,Descript="Synthetic "+taskNum,UserNum=TasksKit.UserNumMe,DateTimeEntry=_day,DescriptOverride="",ReminderGroupId=reminderGroupId };
		}

		private static JsonObject MakeRow(long taskListNum,string descript,long parent=0,long inboxUserNum=0) {
			return new JsonObject { ["TaskListNum"]=taskListNum,["Descript"]=descript,["Parent"]=parent==0 ? (long?)null : parent,["DateTL"]=null,["DateType"]="None",["IsRepeating"]=false,["ObjectType"]="None",
				["TaskListStatus"]="Active",["GlobalTaskFilterType"]="Default",["DateTimeEntry"]=null,["InboxUserNums"]=inboxUserNum==0 ? new JsonArray() : new JsonArray(inboxUserNum),["IsArchived"]=false,
				["IsSubscribed"]=false,["IsBlocked"]=false };
		}

		private void ServeTree() {
			_kit.Api.Documents["/tasklists/Tree"]=new JsonObject { ["ServerDateTime"]="2026-09-01T10:00:00-07:00",["Items"]=new JsonArray(MakeRow(3,"Office"),MakeRow(12,"Front desk",3,inboxUserNum:99),
				MakeRow(15,"Recalls",12),MakeRow(20,"One",21),MakeRow(21,"Other",20)) };
		}

		[TestMethod]
		public void WhomATaskIsAbout_IsOneRowEach_AndNullWhenItIsGone() {
			StorePatient(5,"Sampleton","Alex");
			_kit.Api.Delete("/patients/6");//else the stand-in looks for them in the database that a class before this one may have left
			_kit.Api.Delete("/appointments/8");
			Assert.AreEqual("Sampleton, Alex",TaskClickReads.GetPatient(5)!.GetNameLF());
			Assert.IsNull(TaskClickReads.GetPatient(6));
			Assert.IsNull(TaskClickReads.GetAppointment(8));
			Assert.IsNull(TaskClickReads.AskTask(31));
			Assert.IsNull(TaskClickReads.GetPatient(0));
			Assert.IsNull(TaskClickReads.GetAppointment(0));
			_kit.AssertRequests("GET /patients/5","GET /patients/6","GET /appointments/8","GET /tasks/31/Edit");
		}

		///<summary>The data layer's own readers, for every window that has only a number: the Chart, a note of a task, an attachment that is imported.</summary>
		[TestMethod]
		public void ATaskOrACommlogByItsNumber_IsOneQuestion_AndNullWhenItIsGone() {
			B.Task task=MakeTask(31);
			task.ObjectType=B.TaskObjectType.Patient;
			task.KeyNum=5;
			_kit.Server.FuncRaw=x => x.PathAndQuery!="/api/v1/tasks/31/Edit" ? null
				: new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes(FakeTasksApi.MakeEdit(task,null,5,new B.TaskNote { TaskNoteNum=51,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_day,Note="First" }).ToJsonString()),DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1.1" } };
			_kit.Store(new B.Commlog { CommlogNum=41,PatNum=5,CommDateTime=_day,Note="Synthetic",Signature="" });
			_kit.Api.Delete("/commlogs/42");
			Assert.AreEqual("Synthetic 31",B.Tasks.GetOne(31).Descript);
			Assert.IsTrue(B.Tasks.IsStoredForPatient(31,5));
			Assert.IsFalse(B.Tasks.IsTaskDeleted(31));
			Assert.IsTrue(B.Tasks.IsTaskDeleted(32));
			Assert.IsNull(B.Tasks.GetOne(0));
			Assert.AreEqual("Synthetic",B.Commlogs.GetOne(41).Note);
			Assert.IsNull(B.Commlogs.GetOne(42));
			Assert.IsNull(B.Commlogs.GetOne(0));
			_kit.AssertRequests("GET /tasks/31/Edit","GET /tasks/31/Edit","GET /tasks/31/Edit","GET /tasks/32/Edit","GET /commlogs/41","GET /commlogs/42");
			Assert.AreEqual("First",B.TaskNotes.GetForTask(31).Single().Note);
			Assert.AreEqual(0,B.TaskNotes.GetForTask(32).Count);
			Assert.AreEqual(0,B.TaskAttachments.GetManyByTaskNum(31).Count);
			Assert.AreEqual(0,B.TaskNotes.GetForTask(0).Count);
			Assert.IsTrue(B.TaskUnreads.IsUnread(TasksKit.UserNumMe,task));
			_kit.AssertRequests("GET /tasks/31/Edit","GET /tasks/32/Edit","GET /tasks/31/Edit","GET /tasks/31/Edit");
		}

		///<summary>A reminder that is due later comes on the tab of the reminders alone. Without it a list that holds nothing else would look empty.</summary>
		[TestMethod]
		public void WhatIsInAList_IsAskedOnBothTabs_WithoutAFilter() {
			_kit.Server.FuncRaw=x => {
				if(!x.PathAndQuery.StartsWith("/api/v1/tasks/View",StringComparison.Ordinal)) {
					return null;
				}
				bool isReminders=x.PathAndQuery.Contains("Tab=Reminders",StringComparison.Ordinal);
				JsonObject jsonObject=FakeTasksApi.MakeView(isReminders ? new[] { FakeTasksApi.MakeTask(MakeTask(32,"g1")),FakeTasksApi.MakeTask(MakeTask(33,"g2")) }
					: new[] { FakeTasksApi.MakeTask(MakeTask(31)),FakeTasksApi.MakeTask(MakeTask(32,"g1")) },new[] { FakeTasksApi.MakeList(new B.TaskList { TaskListNum=15,Descript="Recalls",Parent=12 }) });
				return new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1.1" } };
			};
			TaskListContents taskListContents=TaskClickReads.GetContents(12);
			Assert.AreEqual("31,32,33 15",string.Join(",",taskListContents.ListTasks.Select(x => x.TaskNum))+" "+string.Join(",",taskListContents.ListTaskLists.Select(x => x.TaskListNum)));
			_kit.AssertRequests("GET /tasks/View?Tab=Main&TaskListNum=12&FinishedSince=1900-01-01&IncludeArchived=true&Filter=None&Limit=1000",
				"GET /tasks/View?Tab=Reminders&TaskListNum=12&FinishedSince=1900-01-01&IncludeArchived=true&Filter=None&Limit=1000");
		}

		///<summary>What the setup windows let staff choose from: every list, by one question.</summary>
		[TestMethod]
		public void EveryList_ToChooseFrom_IsOneQuestion() {
			ServeTree();
			Assert.AreEqual("3 Office,12 Front desk,15 Recalls,20 One,21 Other",string.Join(",",TaskClickReads.GetAllLists().Select(x => x.TaskListNum+" "+x.Descript)));
			_kit.AssertRequests("GET /tasklists/Tree");
		}

		///<summary>Workflow, New job and Edit job: the field that names a task list. It asked the database, which a computer without one answered by ending the program.</summary>
		[TestMethod]
		public void TheTaskListsOfAWorkflowJob_AreAskedOfTheApi() {
			ServeTree();
			using DataConnectionBase.DatabaseGuard.Scope scope=DataConnectionBase.DatabaseGuard.On();
			List<KeyValuePair<long,string>> listChoices=(List<KeyValuePair<long,string>>)typeof(OpenPmsDental.FormOpenDental).GetMethod("GetWorkflowChoices",BindingFlags.Static|BindingFlags.NonPublic)!
				.Invoke(null,new object[] { B.Api.Workflow.WorkflowReferenceKind.TaskList })!;
			Assert.AreEqual("3 Office,12 Front desk,15 Recalls,20 One,21 Other",string.Join(",",listChoices.Select(x => x.Key+" "+x.Value)));
			_kit.AssertRequests("GET /tasklists/Tree");
			Assert.AreEqual(0,scope.Refusals.Length);
		}

		///<summary>As TaskLists.IsAncestor, which asks the database for one list after the other: not above itself, and lists that are each other's parent have an end.</summary>
		[TestMethod]
		public void AListIsAbove_OnlyThoseBelowIt() {
			ServeTree();
			TaskListTreeAnswer taskListTreeAnswer=TaskClickReads.AskTree();
			Assert.AreEqual("True True False False True False",string.Join(" ",taskListTreeAnswer.IsAncestor(3,15),taskListTreeAnswer.IsAncestor(12,15),taskListTreeAnswer.IsAncestor(15,12),
				taskListTreeAnswer.IsAncestor(12,12),taskListTreeAnswer.IsAncestor(20,21),taskListTreeAnswer.IsAncestor(3,20)));
			_kit.AssertRequests("GET /tasklists/Tree");
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		///<summary>The list that it was begun in and whose inbox that is are one question, and a patient who is picked is one more.</summary>
		[TestMethod]
		public void ANewTask_ShowsItsList_AndThePatientWhoIsPicked() {
			ServeTree();
			StorePatient(6,"Sampleton","Kim");
			ApiSendAsyncTests.RunInWindow(form => {
				B.Task task=MakeTask(0);
				task.IsNew=true;
				using FormTaskEdit formTaskEdit=new FormTaskEdit(task) { IsNew=true,ShowInTaskbar=false,Opacity=0 };
				formTaskEdit.Show(form);
				Assert.AreEqual("Front desk",Get<Control>(formTaskEdit,"textTaskList").Text);
				_kit.AssertRequests("GET /tasklists/Tree");
				formTaskEdit.TaskCur.ObjectType=B.TaskObjectType.Patient;
				formTaskEdit.TaskCur.KeyNum=6;
				formTaskEdit.GetType().GetMethod("FillObject",FLAGS)!.Invoke(formTaskEdit,null);
				Assert.AreEqual("Sampleton, Kim - 6",Get<Control>(formTaskEdit,"textObjectDesc").Text);
				_kit.Api.Delete("/patients/7");//whatever a class before left in the database
				formTaskEdit.TaskCur.KeyNum=7;
				formTaskEdit.GetType().GetMethod("FillObject",FLAGS)!.Invoke(formTaskEdit,null);
				Assert.AreEqual("(patient deleted) - 7",Get<Control>(formTaskEdit,"textObjectDesc").Text);
				_kit.AssertRequests("GET /patients/6","GET /patients/7");
				formTaskEdit.GetType().GetField("_isAbort",FLAGS)!.SetValue(formTaskEdit,true);
				return Task.CompletedTask;
			});
		}

		///<summary>The task's window goes to its patient as it closes. With the server away the exception kept it open, at every try, and the main window with it.</summary>
		[TestMethod]
		public void GoTo_WithTheServerAway_ClosesTheTask() {
			FieldInfo fieldInfo=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic)!;
			object? formOpenDentalBefore=fieldInfo.GetValue(null);
			object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			GC.SuppressFinalize(formOpenDental);
			fieldInfo.SetValue(null,formOpenDental);//it asks for the patient first, and nothing else
			try {
				ApiSendAsyncTests.RunInWindow(form => {
					using UserControlTasks userControlTasks=new UserControlTasks();
					using FormTaskEdit formTaskEdit=new FormTaskEdit(MakeTask(31)) { TaskObjectTypeGoTo=B.TaskObjectType.Patient,KeyNumGoTo=6 };
					_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
						Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog || x==ApiArea.Patients;
					Assert.Throws<ApiException>(() => FormOpenDental.S_TaskGoTo(B.TaskObjectType.Patient,6));
					System.ComponentModel.CancelEventArgs cancelEventArgs=new System.ComponentModel.CancelEventArgs();
					userControlTasks.TaskGoToEvent(formTaskEdit,cancelEventArgs);
					Assert.IsFalse(cancelEventArgs.Cancel);
					return Task.CompletedTask;
				});
			}
			finally {
				fieldInfo.SetValue(null,formOpenDentalBefore);
			}
		}

		///<summary>Go To of a task whose patient is gone ended in an error.</summary>
		[TestMethod]
		public void GoTo_APatientWhoIsGone_SaysSo() {
			ApiSendAsyncTests.RunInWindow(form => {
				using FormTasks formTasks=new FormTasks();
				B.Task task=MakeTask(31);
				UserControlTasks userControlTasks=Get<UserControlTasks>(formTasks,"userControlTasks1");
				userControlTasks.TaskObjectTypeGoTo=B.TaskObjectType.Patient;
				_kit.Api.Delete("/patients/7");//else the stand-in looks for them in the database that a class before this one may have left
				userControlTasks.KeyNumGoTo=7;
				using MessageBoxesClosed messageBoxesClosed=new MessageBoxesClosed();
				formTasks.GetType().GetMethod("userControlTasks1_GoToChanged",FLAGS)!.Invoke(formTasks,new object?[] { null,EventArgs.Empty });
				StringAssert.Contains(messageBoxesClosed.ListTexts.Single(),"The patient no longer exists.");
				return Task.CompletedTask;
			});
		}
	}
}
