// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 11): tasks through the OpenPMS API: a new one with what was added to it, a change and what the window says beside
// it, done, delete, paste, marks, notes, attachments; and that the writers of the database stop. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TasksEditTests {
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.ServeCreate<B.Task>(ApiOperations.CreateTask,Answered);
			_kit.ServeRow<B.Task>(ApiOperations.UpdateTask,Answered);
			_kit.ServeDelete<B.Task>(ApiOperations.DeleteTask);
			_kit.Api.Serve(ApiOperations.MarkTaskRead,call => Answer(_kit.Stored<B.Task>(long.Parse(call.Values[0]))));
			_kit.Api.Serve(ApiOperations.FinishTask,call => Answer(_kit.Stored<B.Task>(long.Parse(call.Values[0]))));
			_kit.Api.Serve(ApiOperations.CopyTask,call => Answer(new B.Task { TaskNum=_kit.Api.NextKey(),Descript="As it is now",TaskListNum=(long)call.Body["TaskListNum"]! }));
			_kit.Api.Serve(ApiOperations.CreateTaskNote,call => AnswerNote(call.Body,_kit.Api.NextKey()));
			_kit.Api.Serve(ApiOperations.UpdateTaskNote,call => AnswerNote(call.Body,long.Parse(call.Values[0])),call => "/tasknotes/"+call.Values[0]);
			_kit.ServeDelete<B.TaskNote>(ApiOperations.DeleteTaskNote);
			_kit.ServeCreate<B.TaskAttachment>(ApiOperations.CreateTaskAttachment);
			_kit.ServeRow<B.TaskAttachment>(ApiOperations.UpdateTaskAttachment);
			_kit.ServeDelete<B.TaskAttachment>(ApiOperations.DeleteTaskAttachment);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		///<summary>What the API adds to a task that a save answers.</summary>
		private static void Answered(FakeSetupListsApi.Call call,JsonObject row) {
			row["IsUnread"]=true;
			row["NextTaskNum"]=null;
			row["OwnInboxTaskNum"]=77;
			row["SignalNums"]=new JsonArray(5001,5002);
		}

		private static JsonObject Answer(B.Task task) {
			JsonObject jsonObject=TasksKit.ToJson(task);
			jsonObject["SignalNums"]=new JsonArray(6001);
			return jsonObject;
		}

		private JsonObject AnswerNote(JsonObject body,long taskNoteNum) {
			JsonObject jsonObject=TasksKit.ToJson(new B.TaskNote { TaskNoteNum=taskNoteNum,TaskNum=31,UserNum=TasksKit.UserNumMe,DateTimeNote=_dateTime,Note=(string?)body["Note"]??"" });
			jsonObject["Task"]=Answer(_kit.Stored<B.Task>(31));
			return jsonObject;
		}

		private static B.Task NewTask() {
			return new B.Task { TaskListNum=11,UserNum=TasksKit.UserNumMe,Descript="Call the lab",DateTimeEntry=_dateTime,DateTimeOriginal=_dateTime,
				PriorityDefNum=0,ReminderGroupId="made here",IsNew=true };
		}

		private B.Task StoredTask(Action<B.Task>? action=null,long taskNum=31) {
			B.Task task=NewTask();
			task.IsNew=false;
			task.TaskNum=taskNum;
			task.ReminderGroupId="";
			action?.Invoke(task);
			_kit.Store(task);
			return task;
		}

		#region A new task
		[TestMethod]
		public void ANewTask_IsOneCall_WithItsNotesAttachmentsAndCopies() {
			B.Task task=NewTask();
			DateTime dateTimeNote=_dateTime.AddMinutes(4);
			TaskAnswer taskAnswer=TaskSaves.Create(new object(),task,new List<B.TaskNote> { new B.TaskNote { Note="First",DateTimeNote=dateTimeNote } },
				new List<B.TaskAttachment> { new B.TaskAttachment { Description="Slip",DocNum=5 },new B.TaskAttachment { Description="Text",TextValue="words" } },
				new List<long> { 12,13,12 },isMarkUnread:true);
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("POST /tasks");
			Assert.AreEqual("Call the lab",(string?)body["Descript"]);
			Assert.AreEqual(0,(long)body["PriorityDefNum"]!,"none was chosen: left out it would get the practice's default");
			Assert.IsFalse(body.ContainsKey("ReminderGroupId"),"the API makes it");
			Assert.IsFalse(body.ContainsKey("DateTimeFinished"));
			AssertJson("[{'Note':'First','DateTimeNote':'"+new DateTimeOffset(dateTimeNote).ToString("yyyy-MM-dd'T'HH:mm:sszzz")+"'}]",body["Notes"]!);
			AssertJson("[{'Description':'Slip','DocNum':5,'TextValue':''},{'Description':'Text','DocNum':null,'TextValue':'words'}]",body["Attachments"]!);
			AssertJson("[12,13]",body["CopyToTaskListNums"]!);
			Assert.IsTrue((bool)body["MarkUnread"]!);
			Assert.AreEqual(901,task.TaskNum);
			Assert.IsFalse(task.IsNew);
			Assert.IsTrue(task.IsUnread);
			Assert.AreEqual(77,taskAnswer.OwnInboxTaskNum);
			Assert.IsTrue(TaskCalls.IsOwnSignal(5002),"this program's lists do not read the save again");
			Assert.IsFalse(TaskCalls.IsOwnSignal(5003));
		}

		private static void AssertJson(string expected,JsonNode jsonNode) {
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected.Replace('\'','"')),JsonNode.Parse(jsonNode.ToJsonString())),jsonNode.ToJsonString());
		}

		[TestMethod]
		public void ANewTaskThatIsDone_SendsAFinishedTimeOnlyWhenItHasOne() {
			B.Task task=NewTask();
			task.TaskStatus=B.TaskStatusEnum.Done;
			TaskSaves.Create(new object(),task,new List<B.TaskNote>(),new List<B.TaskAttachment>(),new List<long>(),isMarkUnread:false);
			Assert.IsFalse(_kit.GetBody().ContainsKey("DateTimeFinished"),"it gets now");
			task=NewTask();
			task.TaskStatus=B.TaskStatusEnum.Done;
			task.DateTimeFinished=_dateTime.AddDays(-1);
			TaskSaves.Create(new object(),task,new List<B.TaskNote>(),new List<B.TaskAttachment>(),new List<long>(),isMarkUnread:false);
			StringAssert.StartsWith((string?)_kit.GetBody()["DateTimeFinished"],"2026-03-03T09:30:00");
		}

		[TestMethod]
		public void ALostAnswerOfANewTask_MakesOneTask() {
			object window=new object();
			B.Task task=NewTask();
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => TaskSaves.Create(window,task,new List<B.TaskNote>(),new List<B.TaskAttachment>(),new List<long>(),false));
			TaskSaves.Create(window,task,new List<B.TaskNote>(),new List<B.TaskAttachment>(),new List<long>(),false);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
		}
		#endregion A new task

		#region A change
		[TestMethod]
		public void AChange_SendsWhatDiffers_AndWhatTheWindowSaysBesideIt() {
			B.Task taskOld=StoredTask();
			B.Task task=taskOld.Copy();
			task.Descript="Call the lab again";
			task.ReminderGroupId="made here";//a reminder's group is the API's
			TaskAnswer taskAnswer=TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { IsNotify=true,IsMarkRead=true,ListTaskListNumsCopyTo=new List<long> { 12 } })!;
			_kit.AssertBody("{'Descript':'Call the lab again','CopyToTaskListNums':[12],'Notify':true,'MarkRead':true}");
			_kit.AssertRequests("GET /tasks/31","PUT /tasks/31");
			CollectionAssert.AreEqual(new long[] { 5001,5002 },taskAnswer.ListSignalNums);
			Assert.IsNull(TaskSaves.Update(new object(),task,task.Copy()),"nothing differs: nothing is sent");
			_kit.AssertRequests();
		}

		///<summary>CLICKS: the window's answer says the task's version.</summary>
		[TestMethod]
		public void AChange_WithTheVersionShown_IsOneRequest_AndSomebodyElsesChangeIsStillFound() {
			B.Task taskOld=StoredTask();
			string eTagShown=FakeSetupListsApi.ETagOf(_kit.Api.Documents[TasksKit.PathOf(taskOld)]);
			B.Task task=taskOld.Copy();
			task.Descript="Mine";
			TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { ETagShown=eTagShown });
			_kit.AssertRequests("PUT /tasks/31");
			StoredTask(x => x.Descript="Theirs");
			task=taskOld.Copy();
			task.Descript="Mine";
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { ETagShown=eTagShown }));
			Assert.AreEqual(TaskSaves.CodeAltered,ex.Code);
			_kit.AssertRequests("PUT /tasks/31","GET /tasks/31");
			Assert.AreEqual("Theirs",_kit.Stored<B.Task>(31).Descript);
		}

		[TestMethod]
		public void ATaskSomeoneElseChangedOrDeleted_IsRefusedInTheProgramsWords() {
			B.Task taskOld=StoredTask();
			B.Task task=taskOld.Copy();
			task.Descript="Mine";
			StoredTask(x => x.Descript="Theirs");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => TaskSaves.Update(new object(),task,taskOld));
			Assert.AreEqual("Not allowed to save changes because the task has been altered by someone else.",ex.Message);
			Assert.AreEqual(TaskSaves.CodeAltered,ex.Code);
			_kit.AssertRequests("GET /tasks/31");
			StoredTask();
			_kit.Api.ActionBeforeWrite=() => StoredTask(x => x.Descript="Theirs");//between the read and the save
			ex=Assert.ThrowsExactly<ApiException>(() => TaskSaves.Update(new object(),task,taskOld,null,"Not allowed to move."));
			Assert.AreEqual("Not allowed to move.",ex.Message);
			Assert.AreEqual("Theirs",_kit.Stored<B.Task>(31).Descript);
			_kit.Api.Documents.Clear();
			ex=Assert.ThrowsExactly<ApiException>(() => TaskSaves.Update(new object(),task,taskOld));
			Assert.AreEqual(TaskSaves.CodeAltered,ex.Code);
		}

		[TestMethod]
		public void Done_GetsTheTypedTime_OrTheServers_AndOpenedAgainNone() {
			B.Task taskOld=StoredTask();
			B.Task task=taskOld.Copy();
			task.TaskStatus=B.TaskStatusEnum.Done;
			task.DateTimeFinished=_dateTime.AddHours(1);
			TaskSaves.Update(new object(),task,taskOld);
			_kit.AssertBody("{'TaskStatus':'Done'}");
			StoredTask();
			task=taskOld.Copy();
			task.TaskStatus=B.TaskStatusEnum.Done;
			task.DateTimeFinished=_dateTime.AddHours(1);
			TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { IsDateTimeFinishedTyped=true });
			StringAssert.StartsWith((string?)_kit.GetBody()["DateTimeFinished"],"2026-03-04T10:30:00");
			B.Task taskDone=StoredTask(x => { x.TaskStatus=B.TaskStatusEnum.Done; x.DateTimeFinished=_dateTime; });
			task=taskDone.Copy();
			task.TaskStatus=B.TaskStatusEnum.Viewed;
			task.DateTimeFinished=DateTime.MinValue;
			TaskSaves.Update(new object(),task,taskDone,new TaskChangeOptions { IsNotify=true });
			_kit.AssertBody("{'TaskStatus':'Viewed','Notify':true}");
		}

		[TestMethod]
		public void MarkDoneInAList_IsRefusedWhenSomeoneElseChangedIt_AndTheListsRowStays() {
			B.Task task=StoredTask();
			List<long> listSignalNums=B.Tasks.MarkDoneAndSignal(task);
			_kit.AssertBody("{'TaskStatus':'Done'}");
			_kit.AssertRequests("GET /tasks/31","PUT /tasks/31");
			Assert.AreEqual(2,listSignalNums.Count);
			Assert.AreEqual(B.TaskStatusEnum.Done,task.TaskStatus);
			B.Task taskShown=StoredTask();
			StoredTask(x => x.Descript="Theirs");
			Assert.ThrowsExactly<ApiException>(() => B.Tasks.MarkDoneAndSignal(taskShown));
			Assert.AreEqual(B.TaskStatusEnum.New,taskShown.TaskStatus);
			_kit.TakeRequests();
			TaskSaves.Finish(StoredTask(x => x.TaskStatus=B.TaskStatusEnum.Done));//done already: its marks go
			_kit.AssertRequests("POST /tasks/31/Done");
		}

		[TestMethod]
		public void CutAndSendToMe_SayWhy_AndACopyIsOfTheTaskAsItIs() {
			B.Task taskOld=StoredTask(x => x.FromNum=9);
			B.Task task=taskOld.Copy();
			task.TaskListNum=12;
			task.FromNum=0;
			TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { Reason=TaskChangeReason.Cut });
			_kit.AssertBody("{'TaskListNum':12,'Reason':'Cut'}");
			taskOld=StoredTask();
			task=taskOld.Copy();
			task.TaskListNum=13;
			TaskSaves.Update(new object(),task,taskOld,new TaskChangeOptions { Reason=TaskChangeReason.SentToMe });
			_kit.AssertBody("{'TaskListNum':13,'Reason':'SentToMe'}");
			_kit.TakeRequests();
			TaskAnswer taskAnswer=TaskSaves.Copy(new B.Task { TaskNum=31 },new B.Task { TaskListNum=14,DateTask=new DateTime(2026,3,5),DateType=B.TaskDateType.Day });
			_kit.AssertBody("{'TaskListNum':14,'DateTask':'2026-03-05','DateType':'Day','IsRepeating':false}");
			_kit.AssertRequests("POST /tasks/31/Copy");
			Assert.AreEqual("As it is now",taskAnswer.Task.Descript);
		}

		[TestMethod]
		public void Delete_IsDoneWhateverSomeoneElseChanged() {
			StoredTask(x => x.Descript="Theirs");
			TaskSaves.Delete(31);
			_kit.AssertRequests("GET /tasks/31","DELETE /tasks/31");
			Assert.AreEqual(0,_kit.Api.Documents.Count);
		}
		#endregion A change

		#region Marks
		[TestMethod]
		public void TheMarks_ByUserAndByStatus() {
			B.Task task=StoredTask();
			TaskSaves.MarkRead(task);
			_kit.AssertBody("{}");
			TaskSaves.MarkViewed(task.Copy(),task);
			_kit.AssertBody("{'Only':'Status'}");
			TaskSaves.TakeOwnMark(task);//a new task too: its status stays
			_kit.AssertBody("{'Only':'Mark'}");
			_kit.TakeRequests();
			TaskSaves.TakeOwnMark(NewTask());
			_kit.AssertRequests();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"future_reminder","Due later");
			Assert.IsNull(TaskSaves.MarkRead(task));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"others_inbox","Not yours");
			Assert.IsNull(TaskSaves.MarkRead(task));
		}

		[TestMethod]
		public void MarkViewed_OfATaskSomeoneElseChanged_IsRefused() {
			B.Task task=StoredTask();
			StoredTask(x => x.Descript="Theirs");
			Assert.AreEqual(TaskSaves.CodeAltered,Assert.ThrowsExactly<ApiException>(() => TaskSaves.MarkViewed(task.Copy(),task)).Code);
			_kit.AssertRequests("GET /tasks/31");
		}
		#endregion Marks

		#region Card numbers (api-ledger.md, section 9, number 80)
		private const string TYPED=OpenPmsDentalTests.TypedNoteCases.Typed;
		private const string STORED=OpenPmsDentalTests.TypedNoteCases.Stored;

		[TestMethod]
		public void ACardNumber_IsMaskedBeforeATaskItsNotesAndItsAttachmentsAreSent() {
			B.Task task=NewTask();
			task.ObjectType=B.TaskObjectType.Patient;
			task.KeyNum=5;
			task.Descript=TYPED;
			task.DescriptOverride=TYPED;
			TaskSaves.Create(new object(),task,new List<B.TaskNote> { new B.TaskNote { Note=TYPED,DateTimeNote=_dateTime } },
				new List<B.TaskAttachment> { new B.TaskAttachment { Description=TYPED,TextValue=TYPED } },new List<long>(),isMarkUnread:false);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEqual(Enumerable.Repeat(STORED,5).ToList(),new[] { body["Descript"],body["DescriptOverride"],body["Notes"]![0]!["Note"],body["Attachments"]![0]!["Description"],
				body["Attachments"]![0]!["TextValue"] }.Select(x => (string?)x).ToList());
			B.Task taskOld=StoredTask(x => { x.ObjectType=B.TaskObjectType.Patient; x.KeyNum=5; x.Descript=TYPED; });
			task=taskOld.Copy();
			task.TaskListNum=12;
			TaskSaves.Update(new object(),task,taskOld);
			_kit.AssertBody("{'TaskListNum':12}");//an old text that nobody changed
			taskOld=StoredTask(x => { x.ObjectType=B.TaskObjectType.Patient; x.KeyNum=5; });
			task=taskOld.Copy();
			task.Descript=TYPED;
			TaskSaves.Update(new object(),task,taskOld);
			_kit.AssertBody("{'Descript':'"+STORED+"'}");
			B.TaskNote taskNote=new B.TaskNote { TaskNum=31,UserNum=TasksKit.UserNumMe,Note=TYPED };
			TaskSaves.AddNote(taskNote);
			Assert.AreEqual(STORED,(string?)_kit.GetBody()["Note"]);
			_kit.Store(taskNote);
			B.TaskNote taskNoteOld=taskNote.Copy();
			taskNote.Note=TYPED+", again";
			TaskSaves.UpdateNote(taskNote,taskNoteOld);
			_kit.AssertBody("{'Note':'"+STORED+", again'}");
			B.TaskAttachment taskAttachment=new B.TaskAttachment { TaskNum=31,Description=TYPED,TextValue=TYPED };
			TaskSaves.AddAttachment(taskAttachment,taskAttachment);
			Assert.AreEqual(STORED+"|"+STORED,_kit.GetBody()["Description"]+"|"+_kit.GetBody()["TextValue"]);
			B.TaskAttachment taskAttachmentOld=taskAttachment.Copy();
			taskAttachment.Description=TYPED+", again";
			TaskSaves.UpdateAttachment(taskAttachment,taskAttachmentOld);
			_kit.AssertBody("{'Description':'"+STORED+", again'}");
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.Body.Contains("4111")),"No whole card number reaches the API.");
		}

		[TestMethod]
		public void ATaskTheApiFindsACardNumberIn_IsRefusedInItsWords() {
			B.Task taskOld=StoredTask();
			B.Task task=taskOld.Copy();
			task.Descript="Mine";
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"card_number","The task has a card number.");
			Assert.IsFalse(OpenPmsDental.SetupListsL.TrySave(() => TaskSaves.Update(new object(),task,taskOld)));
			Assert.AreEqual("The task has a card number.",_kit.ListShown.Single());
			Assert.AreEqual("Call the lab",_kit.Stored<B.Task>(31).Descript);
		}
		#endregion Card numbers

		#region Notes and attachments
		[TestMethod]
		public void ANoteOnADoneTask_KeepsItDone_UntilItsWindowCloses() {
			StoredTask();
			B.TaskNote taskNote=new B.TaskNote { TaskNum=31,UserNum=TasksKit.UserNumMe,Note="Called" };
			TaskAnswer taskAnswer=TaskSaves.AddNote(taskNote,isReturnedCall:true,isKeptDone:true);
			_kit.AssertBody("{'TaskNum':31,'Note':'Called','Reason':'ReturnedCall','KeepDone':true}");
			Assert.AreEqual(901,taskNote.TaskNoteNum);
			Assert.AreEqual(_dateTime,taskNote.DateTimeNote);
			Assert.AreEqual(31,taskAnswer.Task.TaskNum);
			_kit.Store(taskNote);
			B.TaskNote taskNoteOld=taskNote.Copy();
			taskNote.Note="Called twice";
			_kit.TakeRequests();
			TaskSaves.UpdateNote(taskNote,taskNoteOld,isKeptDone:true);
			_kit.AssertBody("{'Note':'Called twice','KeepDone':true}");
			_kit.AssertRequests("GET /tasknotes/901","PUT /tasknotes/901");
			Assert.IsNull(TaskSaves.UpdateNote(taskNote,taskNote.Copy()));
			TaskSaves.DeleteNote(taskNote,isKeptDone:true);
			_kit.AssertRequests("GET /tasknotes/901","DELETE /tasknotes/901?KeepDone=true","GET /tasks/31");
			TaskSaves.AddNote(new B.TaskNote { TaskNum=31,Note="Plain" });
			_kit.AssertBody("{'TaskNum':31,'Note':'Plain'}");
		}

		///<summary>One entry in the task's history for a window, whatever closes it.</summary>
		[TestMethod]
		public void AWindowWhoseNotesChanged_SaysSoOnce_WithSave_WithoutIt_AndWithDelete() {
			B.Task taskOld=StoredTask();
			TaskSaves.Update(new object(),taskOld.Copy(),taskOld,new TaskChangeOptions { IsNotesChanged=true,IsNotify=true,IsMarkRead=true });
			_kit.AssertBody("{'Notify':true,'NotesChanged':true,'MarkRead':true}");
			BackgroundSaves backgroundSavesWas=TaskSaves.Background;
			TaskSaves.Background=new BackgroundSaves(action => action());
			try {
				StoredTask(x => x.Descript="Theirs");//nobody's change is in its way
				_kit.TakeRequests();
				TaskSaves.CloseNotes(31);
				_kit.AssertBody("{'NotesChanged':true}");
				_kit.AssertRequests("GET /tasks/31","PUT /tasks/31");
				_kit.Api.ActionBeforeWrite=() => StoredTask(x => x.Descript="Theirs again");
				TaskSaves.CloseNotes(31);
				_kit.AssertBody("{'NotesChanged':true}");
				_kit.AssertRequests("GET /tasks/31","PUT /tasks/31","GET /tasks/31","PUT /tasks/31");
			}
			finally {
				TaskSaves.Background=backgroundSavesWas;
			}
			TaskSaves.Delete(31,isNotesChanged:true);
			_kit.AssertRequests("GET /tasks/31","DELETE /tasks/31?NotesChanged=true");
		}

		[TestMethod]
		public void TheHistoryOfNotes_WithoutAnAnswer_IsSentAgain() {
			IReadOnlyList<TimeSpan> arrayTimesWere=AlertSaves.ArrayTimesRaiseAgain;
			AlertSaves.ArrayTimesRaiseAgain=new[] { TimeSpan.FromMilliseconds(1),TimeSpan.FromMilliseconds(1) };
			try {
				StoredTask();
				int countWrites=0;
				_kit.ServeRow<B.Task>(ApiOperations.UpdateTask,(call,row) => { countWrites++; Answered(call,row); });
				_kit.Api.CountAnswersToLose=2;
				TaskSaves.CloseNotes(31);
				//The transport sends it twice, then the same request goes again.
				Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => _kit.Server.GetRequests().Count(x => x.Method=="PUT")==3,TimeSpan.FromSeconds(20)));
				_kit.AssertRequests("GET /tasks/31","PUT /tasks/31","PUT /tasks/31","PUT /tasks/31");
				Assert.AreEqual(1,countWrites,"carried out once");
			}
			finally {
				AlertSaves.ArrayTimesRaiseAgain=arrayTimesWere;
			}
		}

		[TestMethod]
		public void ANoteSomeoneElseChanged_IsRefused() {
			StoredTask();
			B.TaskNote taskNoteOld=new B.TaskNote { TaskNoteNum=41,TaskNum=31,UserNum=TasksKit.UserNumMe,Note="Called",DateTimeNote=_dateTime };
			B.TaskNote taskNote=taskNoteOld.Copy();
			taskNote.Note="Mine";
			B.TaskNote taskNoteTheirs=taskNoteOld.Copy();
			taskNoteTheirs.Note="Theirs";
			_kit.Store(taskNoteTheirs);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => TaskSaves.UpdateNote(taskNote,taskNoteOld));
			_kit.AssertRequests("GET /tasknotes/41");
		}

		[TestMethod]
		public void Attachments_AreAddedChangedAndDeleted() {
			B.TaskAttachment taskAttachment=new B.TaskAttachment { TaskNum=31,DocNum=5,Description="Slip",TextValue="" };
			TaskSaves.AddAttachment(taskAttachment,taskAttachment);
			_kit.AssertBody("{'TaskNum':31,'DocNum':5,'TextValue':'','Description':'Slip'}");
			Assert.AreEqual(901,taskAttachment.TaskAttachmentNum);
			B.TaskAttachment taskAttachmentOld=taskAttachment.Copy();
			TaskSaves.UpdateAttachment(taskAttachment,taskAttachmentOld);
			_kit.AssertBody("{'Description':'Slip'}");//always sent, so that the document gets it
			_kit.TakeRequests();
			TaskSaves.DeleteAttachment(901);
			_kit.AssertRequests("GET /taskattachments/901","DELETE /taskattachments/901");
		}
		#endregion Notes and attachments
	}
}
