// BUGS-TASKS (docs/specs/api-tasks-commlog.md, section 9): the bugs of the tasks area whose cure is in the business layer, against the scratch
// database of TaskFilterDb: the unread marks and the save, read-only tasks, repeating reminders, subscriptions, filters in a tree of lists, and
// the task history. Each test names the bug it holds. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTASKTests {
	[TestClass]
	public class TaskBugDbTests {
		private const string ALTERED="Not allowed to save changes because the task has been altered by someone else.";
		private Userod _userBefore=null!;
		///<summary>The signed-in user of each test, with no permission at all.</summary>
		private Userod _user=null!;
		private Userod _userAuthor=null!;
		private Userod _userReader=null!;
		///<summary>A list of this test's own: the shared set of TaskFilterDb stays as it is.</summary>
		private long _taskListNum;
		///<summary>A list with tasks about the patients of the shared set, which other tests count: its tasks are deleted after the test.</summary>
		private long _taskListNumShared;

		[TestInitialize]
		public void TestInitialize() {
			TaskFilterDb.Begin();
			_userBefore=Security.CurUser;
			_user=NewUser();
			_userAuthor=NewUser();
			_userReader=NewUser();
			_taskListNum=TaskListT.CreateTaskList("BTASK bugs").TaskListNum;
			Security.CurUser=_user;
			Prefs.UpdateBool(PrefName.TasksNewTrackedByUser,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(TaskFilterDb.SkipReason!=null) {
				return;
			}
			if(_taskListNumShared!=0) {
				DataCore.NonQ("DELETE FROM taskunread WHERE TaskNum IN (SELECT TaskNum FROM task WHERE TaskListNum="+_taskListNumShared+")");
				DataCore.NonQ("DELETE FROM task WHERE TaskListNum="+_taskListNumShared);
			}
			Prefs.UpdateBool(PrefName.TasksNewTrackedByUser,false);
			Security.CurUser=_userBefore;
		}

		#region Helpers
		private static Userod NewUser(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("BTASK "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue,NewerDays=0 });
			}
			GroupPermissions.RefreshCache();
			return UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		///<summary>A task by the author, read back from the database as a window opens it.</summary>
		private Task NewTask(long taskListNum,Action<Task>? action=null) {
			Task task=new Task { TaskListNum=taskListNum,Descript="Synthetic: call the lab",UserNum=_userAuthor.UserNum,DateTimeEntry=DateTime.Now.AddDays(-1) };
			action?.Invoke(task);
			Tasks.Insert(task);
			return Tasks.GetOne(task.TaskNum);
		}

		private static List<long> GetMarkedUserNums(long taskNum) {
			return DataCore.GetTable("SELECT UserNum FROM taskunread WHERE TaskNum="+taskNum).Rows.Cast<System.Data.DataRow>().Select(x => PIn.Long(x[0].ToString())).ToList();
		}

		private static string GetRefusal(Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				return ex.Message;
			}
			return "";
		}
		#endregion Helpers

		///<summary>MA-ROUTE-IMAGES: an attachment's file goes with the task's number only when the task is stored with that patient.</summary>
		[TestMethod]
		public void IsStoredForPatient_TheStoredTaskDecides() {
			long patNum=PatientT.CreatePatient(suffix:"TaskFile",lName:"Sample",fName:"Jane").PatNum;
			Task task=NewTask(_taskListNum,x => { x.ObjectType=TaskObjectType.Patient; x.KeyNum=patNum; });
			Assert.IsTrue(Tasks.IsStoredForPatient(task.TaskNum,patNum));
			Assert.IsFalse(Tasks.IsStoredForPatient(task.TaskNum,patNum+1),"changed in the window");
			Assert.IsFalse(Tasks.IsStoredForPatient(0,patNum),"new");
			Assert.IsFalse(Tasks.IsStoredForPatient(task.TaskNum+1000000,patNum),"deleted");
			Task taskAppointment=NewTask(_taskListNum,x => { x.ObjectType=TaskObjectType.Appointment; x.KeyNum=patNum; });
			Assert.IsFalse(Tasks.IsStoredForPatient(taskAppointment.TaskNum,patNum),"an appointment with the same number");
		}

		///<summary>Bug 56: every walk to the top of the lists ends, also where two lists are each other's parent or a list is its own. It overflowed the stack, or never ended.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void Bug56_ListsInACircle_EndEveryWalkToTheTop() {
			TaskList NewList(string descript,long parent) {
				TaskList taskList=new TaskList { Descript=descript,Parent=parent,DateTimeEntry=DateTime.Now };
				taskList.TaskListNum=TaskLists.Insert(taskList);
				return taskList;
			}
			TaskList taskListA=NewList("Circle A",0);
			TaskList taskListB=NewList("Circle B",taskListA.TaskListNum);
			TaskList taskListBelow=NewList("Below",taskListB.TaskListNum);
			DataCore.NonQ("UPDATE tasklist SET Parent="+taskListB.TaskListNum+" WHERE TaskListNum="+taskListA.TaskListNum);
			try {
				List<TaskList> listTaskLists=TaskLists.GetAll();
				taskListA=listTaskLists.Find(x => x.TaskListNum==taskListA.TaskListNum);
				Dictionary<long,TaskList> dictTaskLists=new Dictionary<long,TaskList>();
				Assert.IsFalse(TaskLists.IsAncestorTaskListArchived(ref dictTaskLists,taskListBelow));
				Assert.IsFalse(TaskLists.IsAnchorTaskListArchived2(listTaskLists,taskListBelow));
				Assert.AreEqual("Circle A/Circle B/Below",TaskLists.GetFullPath(taskListBelow.TaskListNum));
				Assert.AreEqual("Circle A/Circle B/Below",TaskLists.GetFullPath(taskListBelow.TaskListNum,listTaskLists));
				Assert.IsTrue(TaskLists.IsAncestor(taskListA.TaskListNum,taskListBelow.TaskListNum));
				Assert.IsFalse(TaskLists.IsAncestor(_taskListNum,taskListBelow.TaskListNum));
				Task task=NewTask(taskListBelow.TaskListNum);
				string count="SELECT COUNT(*) FROM taskancestor WHERE TaskNum="+task.TaskNum;
				TaskAncestors.Synch(task);
				Assert.AreEqual("3",DataCore.GetScalar(count),"each list once");
				TaskAncestors.SynchManyForSameTasklist(new List<Task> { task },taskListBelow.TaskListNum,taskListB.TaskListNum);
				Assert.AreEqual("3",DataCore.GetScalar(count),"each list once");
				taskListA.TaskListStatus=TaskListStatusEnum.Archived;
				Assert.IsTrue(TaskLists.IsAnchorTaskListArchived2(listTaskLists,taskListBelow),"above it, and archived");
				dictTaskLists=listTaskLists.ToDictionary(x => x.TaskListNum);
				Assert.IsTrue(TaskLists.IsAncestorTaskListArchived(ref dictTaskLists,taskListBelow),"above it, and archived");
			}
			finally {
				DataCore.NonQ("UPDATE tasklist SET Parent=0 WHERE TaskListNum="+taskListA.TaskListNum);
			}
		}

		#region The save and its marks (bugs 1, 2, 4, 13, 18, 20)
		[TestMethod]
		public void Bug1_AChangedDescription_PopsUp_TheShortOneDoesNot() {
			Task taskOld=NewTask(_taskListNum);
			Task task=taskOld.Copy();
			Assert.IsFalse(Tasks.IsPopupNeeded(task,taskOld,isNew:false,didNotesChange:false),"saved unchanged");
			task.DescriptOverride="Lab";
			Assert.IsFalse(Tasks.IsPopupNeeded(task,taskOld,isNew:false,didNotesChange:false),"the short description");
			task.Descript="Synthetic: call the lab today";
			Assert.IsTrue(Tasks.IsPopupNeeded(task,taskOld,isNew:false,didNotesChange:false),"the description");
			task.TaskStatus=TaskStatusEnum.Done;
			Assert.IsFalse(Tasks.IsPopupNeeded(task,taskOld,isNew:false,didNotesChange:false),"finished with the same save");
			Assert.IsTrue(Tasks.IsPopupNeeded(taskOld,taskOld,isNew:true,didNotesChange:false),"a new task");
		}

		[TestMethod]
		public void Bug2_ARefusedSave_LeavesEverybodysMarks() {
			Task taskOld=NewTask(_taskListNum);
			TaskUnreads.SetUnread(_user.UserNum,taskOld.Copy());
			TaskUnreads.SetUnread(_userReader.UserNum,taskOld.Copy());
			DataCore.NonQ("UPDATE task SET Descript='Synthetic: changed elsewhere' WHERE TaskNum="+taskOld.TaskNum);
			Task task=taskOld.Copy();
			task.TaskStatus=TaskStatusEnum.Done;
			Assert.AreEqual(ALTERED,GetRefusal(() => Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:false)));
			CollectionAssert.AreEquivalent(new[] { _user.UserNum,_userReader.UserNum },GetMarkedUserNums(taskOld.TaskNum),"Done");
			task=taskOld.Copy();
			task.PriorityDefNum=1;
			Assert.AreEqual(ALTERED,GetRefusal(() => Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:false)));
			CollectionAssert.AreEquivalent(new[] { _user.UserNum,_userReader.UserNum },GetMarkedUserNums(taskOld.TaskNum),"read");
		}

		[TestMethod]
		public void Bug2_ASave_WritesTheMarksAfterTheTask() {
			Task taskOld=NewTask(_taskListNum);
			TaskUnreads.SetUnread(_user.UserNum,taskOld.Copy());
			TaskUnreads.SetUnread(_userReader.UserNum,taskOld.Copy());
			Task task=taskOld.Copy();
			Assert.IsFalse(Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:false));
			CollectionAssert.AreEquivalent(new[] { _userReader.UserNum },GetMarkedUserNums(task.TaskNum),"saved unchanged is read, for this user");
			Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:true,isInOthersInbox:false);
			CollectionAssert.AreEquivalent(new[] { _user.UserNum,_userReader.UserNum },GetMarkedUserNums(task.TaskNum),"New ticked");
			Assert.IsTrue(Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:true),"read in someone else's inbox: the lists refresh");
			CollectionAssert.AreEquivalent(new[] { _userReader.UserNum },GetMarkedUserNums(task.TaskNum));
			task.TaskStatus=TaskStatusEnum.Done;
			Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:false);
			Assert.AreEqual(0,GetMarkedUserNums(task.TaskNum).Count,"Done");
			Assert.AreEqual(TaskStatusEnum.Done,Tasks.GetOne(task.TaskNum).TaskStatus);
		}

		[TestMethod]
		public void Bug2_AFutureReminder_StaysUnreadForTheUserWhoSavesIt_AlsoInAnotherInbox() {
			Task taskOld=NewTask(_taskListNum,x => {
				x.ReminderGroupId="Synthetic2Future";
				x.ReminderType=TaskReminderType.Once;
				x.DateTimeEntry=DateTime.Today.AddDays(3);
			});
			Task task=taskOld.Copy();
			task.IsUnread=true;//the inbox owner's mark, which the window reads there
			Assert.IsFalse(Tasks.SaveFromTaskEdit(task,taskOld,isNewChecked:false,isInOthersInbox:true));
			CollectionAssert.AreEquivalent(new[] { _user.UserNum },GetMarkedUserNums(task.TaskNum));
		}

		[TestMethod]
		public void Bug4_AddUnreads_TheAuthorsMarkIsNotTheActingUsers() {
			Task task=NewTask(_taskListNum);
			Assert.IsFalse(TaskUnreads.AddUnreads(task,_user.UserNum));
			Assert.IsFalse(task.IsUnread,"the lists show the flag as the signed-in user's own");
			CollectionAssert.AreEquivalent(new[] { _userAuthor.UserNum },GetMarkedUserNums(task.TaskNum));
		}

		[TestMethod]
		public void Bug18_AReopenedTask_HasNoFinishedTime_AndItsNextFinishIsNow() {
			DateTime dateTimeNow=new DateTime(2026,5,6,7,8,9).AddMilliseconds(123);
			DateTime dateTimeFirst=new DateTime(2026,1,2,3,4,5);
			Task taskDone=new Task { TaskStatus=TaskStatusEnum.Done,DateTimeFinished=dateTimeFirst };
			Assert.AreEqual(DateTime.MinValue,Tasks.GetDateTimeFinished(TaskStatusEnum.Viewed,taskDone,dateTimeFirst,dateTimeNow),"opened again");
			Assert.AreEqual(dateTimeFirst,Tasks.GetDateTimeFinished(TaskStatusEnum.Done,taskDone,dateTimeFirst,dateTimeNow),"still done");
			Task taskOpen=new Task { TaskStatus=TaskStatusEnum.Viewed,DateTimeFinished=dateTimeFirst };//reopened by an earlier release
			Assert.AreEqual(new DateTime(2026,5,6,7,8,9),Tasks.GetDateTimeFinished(TaskStatusEnum.Done,taskOpen,dateTimeFirst,dateTimeNow),"finished now");
			DateTime dateTimeTyped=new DateTime(2026,5,1,12,0,0);
			Assert.AreEqual(dateTimeTyped,Tasks.GetDateTimeFinished(TaskStatusEnum.Done,taskOpen,dateTimeTyped,dateTimeNow),"a time that was typed");
		}

		[TestMethod]
		public void Bug20_AChangeElsewhereToAnyField_RefusesTheSave_InsteadOfBeingOverwritten() {
			Task taskOld=NewTask(_taskListNum);
			string[] arrayChanges={ "PriorityDefNum=77","Category=78","DescriptOverride='Lab'","IsReadOnly=1","ReminderGroupId='Synthetic20'","ReminderType=1",
				"ReminderFrequency=2" };
			foreach(string change in arrayChanges) {
				Assert.IsFalse(Tasks.WasTaskAltered(taskOld),"before "+change);
				DataCore.NonQ("UPDATE task SET "+change+" WHERE TaskNum="+taskOld.TaskNum);
				Task task=taskOld.Copy();
				task.Descript="Synthetic: my change";
				Assert.AreEqual(ALTERED,GetRefusal(() => Tasks.Update(task,taskOld)),change);
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM task WHERE TaskNum="+taskOld.TaskNum+" AND "+change),change+" is kept");
				Tasks.Update(taskOld);
			}
			Task taskNew=new Task { TaskListNum=-1 };//as the windows make a new task, whose short description is null until it is read back
			Tasks.Insert(taskNew);
			Assert.IsFalse(Tasks.WasTaskAltered(taskNew));
		}

		[TestMethod]
		public void AChangedPatientOrAppointment_IsLoggedByNumber_WithoutTheName() {
			long patNumA=PatientT.CreatePatient(suffix:"LogA",lName:"Samplelog",fName:"Jane").PatNum;
			long patNumB=PatientT.CreatePatient(suffix:"LogB",lName:"Samplelog",fName:"John").PatNum;
			DateTime dateTimeApt=new DateTime(2026,5,6,9,30,0);
			long aptNum=AppointmentT.CreateAppointment(patNumB,dateTimeApt,0,0,procDescript:"Exam, PA").AptNum;
			string about="appointment for patient #"+patNumB+"  "+dateTimeApt.ToString()+"  Exam, PA";
			AssertObjectLog(TaskObjectType.None,0,TaskObjectType.Patient,patNumA,"none","patient #"+patNumA,patNumA);
			AssertObjectLog(TaskObjectType.Patient,patNumA,TaskObjectType.Patient,patNumB,"patient #"+patNumA,"patient #"+patNumB,patNumB);
			AssertObjectLog(TaskObjectType.Patient,patNumA,TaskObjectType.None,0,"patient #"+patNumA,"none.",0);
			AssertObjectLog(TaskObjectType.Patient,patNumA,TaskObjectType.Appointment,aptNum,"patient #"+patNumA,about,patNumB);
			AssertObjectLog(TaskObjectType.Appointment,aptNum,TaskObjectType.Patient,patNumA,about,"patient #"+patNumA,patNumA);
		}

		[TestMethod]
		public void Bug13_AnAppointmentDeletedMeanwhile_IsSaved_AndLoggedAsDeleted() {
			long patNum=PatientT.CreatePatient(suffix:"LogC",lName:"Samplelog",fName:"Jane").PatNum;
			long aptNum=AppointmentT.CreateAppointment(patNum,new DateTime(2026,5,6,9,30,0),0,0,procDescript:"Exam").AptNum;
			DataCore.NonQ("DELETE FROM appointment WHERE AptNum="+aptNum);
			AssertObjectLog(TaskObjectType.None,0,TaskObjectType.Appointment,aptNum,"none","appointment for (appointment deleted)",0);
			AssertObjectLog(TaskObjectType.Appointment,aptNum,TaskObjectType.Patient,patNum,"appointment for (appointment deleted)","patient #"+patNum,patNum);
		}

		///<summary>READS-TASKS, TB2: what a task about an appointment says of it. An appointment without its patient was left out, as one that is gone.</summary>
		[TestMethod]
		public void AnAppointmentsText_AlsoWithoutItsPatient_AndUnscheduled() {
			long patNum=PatientT.CreatePatient(suffix:"LogD",lName:"Samplelog",fName:"Jane").PatNum;
			DateTime dateTimeAppt=new DateTime(2026,5,6,9,30,0);
			long aptNum=AppointmentT.CreateAppointment(patNum,dateTimeAppt,0,0,procDescript:"Exam").AptNum;
			long aptNumUnscheduled=AppointmentT.CreateAppointment(patNum,dateTimeAppt,0,0,aptStatus:ApptStatus.UnschedList,procDescript:"Crown").AptNum;
			long aptNumOrphan=AppointmentT.CreateAppointment(patNum,dateTimeAppt,0,0,procDescript:"Exam").AptNum;
			DataCore.NonQ("UPDATE appointment SET Note='' WHERE PatNum="+patNum);
			DataCore.NonQ("UPDATE appointment SET PatNum=0 WHERE AptNum="+aptNumOrphan);
			SerializableDictionary<long,string> dictTexts=Tasks.GetApptObjDescripts(new List<long> { aptNum,aptNumUnscheduled,aptNumOrphan,aptNumOrphan+1000 });
			Assert.AreEqual(3,dictTexts.Count);
			string name=Patients.GetNameLF(patNum);
			Assert.AreEqual(name+" "+dateTimeAppt+" Exam ",dictTexts[aptNum]);
			Assert.AreEqual(name+" Unscheduled Crown ",dictTexts[aptNumUnscheduled]);
			Assert.AreEqual("(patient deleted) "+dateTimeAppt+" Exam ",dictTexts[aptNumOrphan]);
		}

		///<summary>Saves a task whose patient or appointment changed, as Edit Task does, and checks the row and the one line of the Audit Trail.</summary>
		private void AssertObjectLog(TaskObjectType objectTypeOld,long keyNumOld,TaskObjectType objectType,long keyNum,string from,string to,long patNumLog) {
			Task taskOld=NewTask(_taskListNum,x => { x.ObjectType=objectTypeOld; x.KeyNum=keyNumOld; });
			Task task=taskOld.Copy();
			task.ObjectType=objectType;
			task.KeyNum=keyNum;
			Assert.AreEqual("",GetRefusal(() => Tasks.Update(task,taskOld)));
			Task taskDb=Tasks.GetOne(task.TaskNum);
			Assert.AreEqual(objectType,taskDb.ObjectType);
			Assert.AreEqual(keyNum,taskDb.KeyNum);
			System.Data.DataRow row=DataCore.GetTable("SELECT PatNum,LogText FROM securitylog WHERE PermType="+(int)EnumPermType.TaskEdit
				+" AND FKey="+task.TaskNum).Rows.Cast<System.Data.DataRow>().Single();
			Assert.AreEqual("Task object type changed from "+from+" to object type "+to,row["LogText"].ToString());
			Assert.AreEqual(patNumLog,PIn.Long(row["PatNum"].ToString()));
		}
		#endregion The save and its marks (bugs 1, 2, 4, 13, 18, 20)

		#region Read-only tasks
		[TestMethod]
		public void ReadOnly_FinishedOnlyByItsAuthor_TheInboxItIsIn_OrThePermission() {
			TaskList taskListInbox=TaskListT.CreateTaskList("BTASK inbox");
			Task task=NewTask(taskListInbox.TaskListNum,x => x.IsReadOnly=true);
			//Another user added a note: that decides who may edit the task, not who may finish it.
			TaskNotes.Insert(new TaskNote { TaskNum=task.TaskNum,UserNum=_userReader.UserNum,Note="Synthetic" });
			Assert.IsFalse(Tasks.IsFinishAllowed(task),"anyone else");
			Task taskNoList=task.Copy();
			taskNoList.TaskListNum=0;
			Assert.IsFalse(Tasks.IsFinishAllowed(taskNoList),"a task in no list is not in the inbox of a user who has none");
			Security.CurUser=_userAuthor;
			Assert.IsTrue(Tasks.IsFinishAllowed(task),"the author");
			Security.CurUser=_user;
			_user.TaskListInBox=taskListInbox.TaskListNum;
			Assert.IsTrue(Tasks.IsFinishAllowed(task),"in the user's inbox");
			Security.CurUser=NewUser(EnumPermType.EditReadOnlyTasks);
			Assert.IsTrue(Tasks.IsFinishAllowed(task),"Edit Read Only Tasks");
			Security.CurUser=NewUser();
			task.IsReadOnly=false;
			Assert.IsTrue(Tasks.IsFinishAllowed(task),"not read only");
		}

		[TestMethod]
		public void ReadOnly_MarkDone_RefusedWithTheProgramsWords_NothingWritten() {
			Task task=NewTask(_taskListNum,x => x.IsReadOnly=true);
			TaskUnreads.SetUnread(_userReader.UserNum,task.Copy());
			string refusal=GetRefusal(() => Tasks.MarkDone(task));
			StringAssert.StartsWith(refusal,"Not authorized.");
			StringAssert.EndsWith(refusal,"Edit Read Only Tasks");
			Assert.AreEqual(TaskStatusEnum.New,task.TaskStatus,"the task on screen is as it was");
			Assert.AreEqual(TaskStatusEnum.New,Tasks.GetOne(task.TaskNum).TaskStatus);
			CollectionAssert.AreEquivalent(new[] { _userReader.UserNum },GetMarkedUserNums(task.TaskNum));
			Assert.AreEqual(0,TaskHists.GetArchivesForTask(task.TaskNum).Count);
			//The task window saves through the same check.
			Task taskDone=task.Copy();
			taskDone.TaskStatus=TaskStatusEnum.Done;
			Assert.AreEqual(refusal,GetRefusal(() => Tasks.SaveFromTaskEdit(taskDone,task,isNewChecked:false,isInOthersInbox:false)));
			//Reading it is anyone's.
			Task taskViewed=task.Copy();
			taskViewed.TaskStatus=TaskStatusEnum.Viewed;
			Assert.AreEqual("",GetRefusal(() => Tasks.Update(taskViewed,task)));
		}

		[TestMethod]
		public void MarkDone_WritesTheTaskTheMarksAndTheHistory() {
			Task task=NewTask(_taskListNum,x => x.DateTimeFinished=new DateTime(2026,1,2,3,4,5));
			TaskUnreads.SetUnread(_userReader.UserNum,task.Copy());
			Tasks.MarkDone(task);
			Assert.IsFalse(Tasks.WasTaskAltered(task),"the task on screen is the one in the database");
			Task taskDb=Tasks.GetOne(task.TaskNum);
			Assert.AreEqual(TaskStatusEnum.Done,taskDb.TaskStatus);
			Assert.AreEqual(DateTime.Today,taskDb.DateTimeFinished.Date,"not the time left from an earlier finish (bug 18)");
			Assert.AreEqual(0,GetMarkedUserNums(task.TaskNum).Count);
			TaskHist taskHist=TaskHists.GetArchivesForTask(task.TaskNum).Single();
			Assert.AreEqual(_user.UserNum,taskHist.UserNumHist);
			Assert.AreEqual(_userAuthor.UserNum,taskHist.UserNum);
		}
		#endregion Read-only tasks

		#region Subscriptions and lists (bugs 3, 7)
		[TestMethod]
		public void Bug3_AUserSubscribedToAListAndTheListAboveIt_GetsATaskOnce() {
			TaskList taskListTop=TaskListT.CreateTaskList("BTASK top");
			TaskList taskListBelow=TaskListT.CreateTaskList("BTASK below",parent:taskListTop.TaskListNum);
			TaskSubscriptionT.CreateTaskSubscription(_user.UserNum,taskListTop.TaskListNum);
			TaskSubscriptionT.CreateTaskSubscription(_user.UserNum,taskListBelow.TaskListNum);
			Task task=NewTask(taskListBelow.TaskListNum);
			TaskUnreads.SetUnread(_user.UserNum,task.Copy());
			List<Task> listTasks=Tasks.GetNewTasksThisUser(_user.UserNum,0);
			Assert.AreEqual(1,listTasks.Count(x => x.TaskNum==task.TaskNum));
			Assert.IsTrue(listTasks.Single(x => x.TaskNum==task.TaskNum).IsUnread);
		}

		///<summary>What a user who is limited to clinics follows: only tasks that they can see in their lists pop up, remind, and count beside Tasks (owner, 2026-12-28). A task about a patient or
		///an appointment without a clinic, and one about nothing, is everybody's.</summary>
		[DataTestMethod]
		[DataRow("a new task")]
		[DataRow("a changed description")]
		[DataRow("a note")]
		[DataRow("a reminder that is due")]
		public void APopup_ComesToAUserLimitedToClinics_OnlyForATaskOfTheirLists(string kind) {
			TaskList taskList=TaskListT.CreateTaskList("BTASK pop-ups",globalTaskFilterType:EnumTaskFilterType.None);
			_taskListNumShared=taskList.TaskListNum;
			TaskSubscriptionT.CreateTaskSubscription(TaskFilterDb.UserAll.UserNum,taskList.TaskListNum);
			TaskSubscriptionT.CreateTaskSubscription(TaskFilterDb.UserClinicA.UserNum,taskList.TaskListNum);
			long aptNumB=AppointmentT.CreateAppointment(TaskFilterDb.Pat0.PatNum,DateTime.Today.AddHours(11),0,0,clinicNum:TaskFilterDb.ClinicB.ClinicNum).AptNum;
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			foreach((string name,TaskObjectType taskObjectType,long keyNum) in new[] { ("own",TaskObjectType.Patient,TaskFilterDb.PatA.PatNum),("other",TaskObjectType.Patient,TaskFilterDb.PatB.PatNum),
				("other's appointment",TaskObjectType.Appointment,aptNumB),("no clinic",TaskObjectType.Patient,TaskFilterDb.Pat0.PatNum),("nothing",TaskObjectType.None,0L) })
			{
				Task task=NewTask(taskList.TaskListNum,x => {
					x.ObjectType=taskObjectType;
					x.KeyNum=keyNum;
					if(kind=="a reminder that is due") {
						x.ReminderGroupId=Guid.NewGuid().ToString("N").Substring(0,20);
						x.ReminderType=TaskReminderType.Once;
						x.DateTimeEntry=DateTime.Now.AddMinutes(-1);
					}
				});
				dictNames[task.TaskNum]=name;
				if(kind=="a changed description") {
					Task taskOld=task.Copy();
					task.Descript+=" today";
					Tasks.Update(task,taskOld);
				}
				if(kind=="a note") {
					TaskNotes.Insert(new TaskNote { TaskNum=task.TaskNum,UserNum=_userAuthor.UserNum,Note="Called" });
				}
			}
			string GetPopups(Userod userod) {
				Security.CurUser=userod;
				List<Task> listTasks=Tasks.GetNewTasksThisUser(userod.UserNum,0,dictNames.Keys.ToList());
				if(kind=="a reminder that is due") {//as the program's timer finds it, also after the computer slept
					TaskReminderCatchUp taskReminderCatchUp=new TaskReminderCatchUp();
					taskReminderCatchUp.Start(DateTime.Now.AddHours(-1),new List<Task>());
					listTasks=taskReminderCatchUp.GetDue(Tasks.GetNewTasksThisUser(userod.UserNum,0),DateTime.Now,6,false,x => Tasks.GetNewTasksThisUser(userod.UserNum,0,x));
				}
				return string.Join(", ",listTasks.Where(x => dictNames.ContainsKey(x.TaskNum)).OrderBy(x => x.TaskNum).Select(x => dictNames[x.TaskNum]));
			}
			Assert.AreEqual("own, no clinic, nothing",GetPopups(TaskFilterDb.UserClinicA));
			Assert.AreEqual("own, other, other's appointment, no clinic, nothing",GetPopups(TaskFilterDb.UserAll));
			//The rows alone, for the tasks that the OpenPMS API gave.
			Assert.AreEqual("no clinic, nothing, own",string.Join(", ",Tasks.GetMany(dictNames.Keys.ToList(),TaskFilterDb.UserClinicA.UserNum).Select(x => dictNames[x.TaskNum]).OrderBy(x => x)));
			Assert.AreEqual(5,Tasks.GetMany(dictNames.Keys.ToList()).Count);
			Prefs.UpdateInt(PrefName.TasksGlobalFilterType,(int)EnumTaskFilterType.Disabled);
			try {
				Assert.AreEqual("own, no clinic, nothing",GetPopups(TaskFilterDb.UserClinicA),"with the task filters disabled");
				Assert.AreEqual("own, other, other's appointment, no clinic, nothing",GetPopups(TaskFilterDb.UserAll),"with the task filters disabled");
			}
			finally {
				Prefs.UpdateInt(PrefName.TasksGlobalFilterType,(int)EnumTaskFilterType.Clinic);
			}
		}

		///<summary>Whoever ends a subscription has no unread mark left on its future reminders, also of clinics that they may not see.</summary>
		[TestMethod]
		public void EndingASubscription_TakesTheMarksOfEveryClinicsReminders() {
			TaskList taskList=TaskListT.CreateTaskList("BTASK reminders",globalTaskFilterType:EnumTaskFilterType.None);
			_taskListNumShared=taskList.TaskListNum;
			TaskSubscriptionT.CreateTaskSubscription(TaskFilterDb.UserClinicA.UserNum,taskList.TaskListNum);
			Task task=NewTask(taskList.TaskListNum,x => {
				x.ObjectType=TaskObjectType.Patient;
				x.KeyNum=TaskFilterDb.PatB.PatNum;
				x.ReminderGroupId=Guid.NewGuid().ToString("N").Substring(0,20);
				x.ReminderType=TaskReminderType.Once;
				x.DateTimeEntry=DateTime.Now.AddDays(3);
			});
			TaskUnreads.SetUnread(TaskFilterDb.UserClinicA.UserNum,task.Copy());
			Assert.AreEqual(1,GetMarkedUserNums(task.TaskNum).Count);
			TaskSubscriptions.UnsubscList(taskList.TaskListNum,TaskFilterDb.UserClinicA.UserNum);
			Assert.AreEqual(0,GetMarkedUserNums(task.TaskNum).Count);
		}

		[TestMethod]
		public void Bug7_AFilterInTheTree_IsLookedForInTheListsBelow_AndOnlyThere() {
			TaskList taskListTop=TaskListT.CreateTaskList("BTASK filter top");
			TaskList taskListMiddle=TaskListT.CreateTaskList("BTASK filter middle",parent:taskListTop.TaskListNum);
			TaskList taskListLeaf=TaskListT.CreateTaskList("BTASK filter leaf",parent:taskListMiddle.TaskListNum);
			TaskListT.CreateTaskList("BTASK filter elsewhere",globalTaskFilterType:EnumTaskFilterType.Clinic);
			Assert.IsFalse(TaskLists.HasGlobalFilterTypeInTree(taskListTop),"none below; one elsewhere does not count");
			Assert.IsFalse(TaskLists.HasGlobalFilterTypeInTree(taskListTop,TaskLists.GetAll()));
			taskListLeaf.GlobalTaskFilterType=EnumTaskFilterType.Clinic;
			TaskLists.Update(taskListLeaf);
			Assert.IsTrue(TaskLists.HasGlobalFilterTypeInTree(taskListTop),"two lists down");
			//Lists that are each other's parent (Database Maintenance repairs them) end the walk too.
			List<TaskList> listTaskListsRing=new List<TaskList> { new TaskList { TaskListNum=1,Parent=2 },new TaskList { TaskListNum=2,Parent=1 } };
			listTaskListsRing.ForEach(x => x.GlobalTaskFilterType=EnumTaskFilterType.None);
			Assert.IsFalse(TaskLists.HasGlobalFilterTypeInTree(listTaskListsRing[0],listTaskListsRing));
		}
		#endregion Subscriptions and lists (bugs 3, 7)

		#region Repeating reminders (bugs 10, 11)
		[TestMethod]
		[Timeout(60000)]
		public void Bug10_AFrequencyOfZero_CountsAsOne_AndNoWeekday_AsTheTasksOwn() {
			foreach(TaskReminderType taskReminderType in new[] { TaskReminderType.Daily,TaskReminderType.Monthly,TaskReminderType.Yearly,
				TaskReminderType.Weekly|TaskReminderType.Wednesday,TaskReminderType.Weekly })
			{
				DateTime dateTimeStart=DateTime.Today.AddDays(-20).AddHours(9);
				DateTime dateTimeZero=Tasks.CalcTaskForwardDate(new Task { ReminderType=taskReminderType,ReminderFrequency=0,DateTimeEntry=dateTimeStart });
				DateTime dateTimeOne=Tasks.CalcTaskForwardDate(new Task { ReminderType=taskReminderType,ReminderFrequency=1,DateTimeEntry=dateTimeStart });
				Assert.AreEqual(dateTimeOne,dateTimeZero,taskReminderType.ToString());
				Assert.IsTrue(dateTimeZero.Date>DateTime.Today,taskReminderType.ToString());
				if(taskReminderType==TaskReminderType.Weekly) {
					Assert.AreEqual(dateTimeStart.DayOfWeek,dateTimeZero.DayOfWeek,"its own weekday");
				}
			}
		}

		[TestMethod]
		public void Bug11_AMonthlyReminderOnTheLastDays_GoesBackToItsDay() {
			int year=DateTime.Today.Year+1;//in the future, so each step is one month
			while(DateTime.IsLeapYear(year)) {
				year++;
			}
			foreach(int day in new[] { 31,30,29,28 }) {
				string reminderGroupId="Synthetic11Day"+day;
				DateTime dateTimeDue=new DateTime(year,1,day,8,30,0);
				List<int> listDays=new List<int>();
				for(int month=1;month<=5;month++) {
					Task task=NewTask(_taskListNum,x => {
						x.ReminderGroupId=reminderGroupId;
						x.ReminderType=TaskReminderType.Monthly;
						x.ReminderFrequency=1;
						x.DateTimeEntry=dateTimeDue;
					});
					dateTimeDue=Tasks.CalcTaskForwardDate(task);
					Assert.AreEqual(month+1,dateTimeDue.Month);
					Assert.AreEqual(new TimeSpan(8,30,0),dateTimeDue.TimeOfDay);
					listDays.Add(dateTimeDue.Day);
				}
				CollectionAssert.AreEqual(new[] { 28,Math.Min(day,31),Math.Min(day,30),Math.Min(day,31),Math.Min(day,30) },listDays,"day "+day);
			}
		}

		[TestMethod]
		public void Bug11_AYearlyReminderOf29February_GoesBackToIt() {
			int year=DateTime.Today.Year+1;
			while(!DateTime.IsLeapYear(year)) {
				year++;
			}
			DateTime dateTimeDue=new DateTime(year,2,29);
			for(int i=1;i<=4;i++) {
				Task task=NewTask(_taskListNum,x => {
					x.ReminderGroupId="Synthetic11Leap";
					x.ReminderType=TaskReminderType.Yearly;
					x.ReminderFrequency=1;
					x.DateTimeEntry=dateTimeDue;
				});
				dateTimeDue=Tasks.CalcTaskForwardDate(task);
				Assert.AreEqual(new DateTime(year+i,2,DateTime.DaysInMonth(year+i,2)),dateTimeDue);
			}
		}

		[TestMethod]
		public void Bug11_ALateFinish_CatchesUpWithoutLosingTheDay() {
			//Last due on the 31st of a month at least a year back: the months stepped over do not cut the day of the one it lands on.
			DateTime dateTimeEntry=new DateTime(DateTime.Today.Year-1,1,31,10,0,0);
			DateTime dateTimeDue=Tasks.CalcTaskForwardDate(new Task { ReminderType=TaskReminderType.Monthly,ReminderFrequency=1,DateTimeEntry=dateTimeEntry });
			Assert.AreEqual(DateTime.DaysInMonth(dateTimeDue.Year,dateTimeDue.Month),dateTimeDue.Day);
			Assert.IsTrue(dateTimeDue.Date>DateTime.Today);
		}
		[TestMethod]
		public void Bug39_AReminderTurnedOffWithItsArchivedList_IsFinishedWithoutACopy() {
			Task task=NewTask(990039,x => {//a list of its own: the whole list is archived
				x.ReminderGroupId="Synthetic39Off";
				x.ReminderType=TaskReminderType.Daily;
				x.ReminderFrequency=1;
				x.DateTimeEntry=DateTime.Today.AddDays(-1);
			});
			Tasks.DisableRemindersFromTasklist(task.TaskListNum);
			Tasks.MarkDone(Tasks.GetOne(task.TaskNum));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM task WHERE ReminderGroupId='Synthetic39Off'"));
			Assert.AreEqual(TaskStatusEnum.Done,Tasks.GetOne(task.TaskNum).TaskStatus);
		}

		#endregion Repeating reminders (bugs 10, 11)

		#region History, sorting and attachments (bugs 12, 16, 37)
		[TestMethod]
		public void Bug12_APriorityFromOrToNone_IsNamed_InsteadOfAnError() {
			Def defHigh=DefT.CreateDefinition(DefCat.TaskPriorities,"Synthetic High");
			TaskHist taskHist=new TaskHist(new Task { DateTimeEntry=DateTime.Today });
			TaskHist taskHistNext=new TaskHist(new Task { DateTimeEntry=DateTime.Today,PriorityDefNum=defHigh.DefNum });
			Assert.AreEqual("Task priority changed from none to Synthetic High.\r\n",TaskHists.GetChangesDescription(taskHist,taskHistNext));
			taskHist.PriorityDefNum=999999;
			Assert.AreEqual("Task priority changed from (DELETED) to Synthetic High.\r\n",TaskHists.GetChangesDescription(taskHist,taskHistNext));
		}

		[TestMethod]
		public void Bug37_AListWithATaskOfNoPriority_IsStillSorted_WhenNoneIsTheDefault() {
			TaskList taskList=TaskListT.CreateTaskList("BTASK priorities");
			Def defHigh=DefT.CreateDefinition(DefCat.TaskPriorities,"Synthetic Sorted");
			DataCore.NonQ("UPDATE definition SET ItemValue='' WHERE Category="+(int)DefCat.TaskPriorities);
			Cache.Refresh(InvalidType.Defs);
			long taskNumNone=NewTask(taskList.TaskListNum).TaskNum;
			long taskNumDeleted=NewTask(taskList.TaskListNum,x => x.PriorityDefNum=999999).TaskNum;
			long taskNumHigh=NewTask(taskList.TaskListNum,x => x.PriorityDefNum=defHigh.DefNum).TaskNum;
			List<long> listTaskNums=Tasks.RefreshChildren(taskList.TaskListNum,true,DateTime.MinValue,_user.UserNum,0,TaskType.All).Select(x => x.TaskNum).ToList();
			Assert.AreEqual(3,listTaskNums.Count);
			Assert.AreEqual(taskNumHigh,listTaskNums[0],"the one with a priority first");
			CollectionAssert.AreEquivalent(new[] { taskNumNone,taskNumDeleted },listTaskNums.Skip(1).ToList());
		}

		[TestMethod]
		public void Bug16_AnAttachmentsDescription_GoesToItsDocument_AndNothingElse() {
			TaskAttachments.UpdateDocumentDescription(null,"Synthetic");//the document was deleted: no error
			Document document=new Document { PatNum=TaskFilterDb.PatA.PatNum,FileName="synthetic.txt",Description="Before",DateCreated=DateTime.Today };
			Documents.Insert(document,TaskFilterDb.PatA);
			document=Documents.GetByNum(document.DocNum);
			DataCore.NonQ("UPDATE document SET Note='Written meanwhile' WHERE DocNum="+document.DocNum);
			TaskAttachments.UpdateDocumentDescription(document,"After");
			Document documentDb=Documents.GetByNum(document.DocNum);
			Assert.AreEqual("After",documentDb.Description);
			Assert.AreEqual("Written meanwhile",documentDb.Note);
		}
		#endregion History, sorting and attachments (bugs 12, 16, 37)

		///<summary>Found with READS-TASKS B5: with a list searched for, only that list was read, so the path ended there.</summary>
		[TestMethod]
		public void Search_InOneList_ShowsItsWholePath() {
			TaskList taskList=new TaskList { Descript="BTASK below",Parent=_taskListNum };
			TaskLists.Insert(taskList);
			long taskNum=NewTask(taskList.TaskListNum).TaskNum;
			foreach(List<long> listTaskListNums in new[] { new List<long>(),new List<long> { taskList.TaskListNum } }) {
				System.Data.DataTable table=Tasks.GetDataSet(0,listTaskListNums,new List<long> { taskNum },"","","","","","",0,0,false,true,false,false,false);
				Assert.AreEqual("In List: BTASK bugs/BTASK below",table.Rows[0]["description"].ToString());
			}
		}

		///<summary>Found by ReadTrial (docs/port-notes/READS-G10.md): the database gave them in any order, and the API's was another.</summary>
		[TestMethod]
		public void Search_TasksMadeInTheSameSecond_AlwaysInOneOrder_TheHighestNumberFirst() {
			List<long> listTaskNums=Enumerable.Range(0,3).Select(x => NewTask(_taskListNum).TaskNum).OrderBy(x => x).ToList();
			DataCore.NonQ("UPDATE task SET DateTimeOriginal='2026-05-04 09:00:00' WHERE TaskNum IN ("+string.Join(",",listTaskNums)+")");
			DataCore.NonQ("UPDATE task SET DateTimeOriginal='2026-05-04 09:00:01' WHERE TaskNum="+listTaskNums[0]);
			System.Data.DataTable table=Tasks.GetDataSet(0,new List<long>(),listTaskNums,"","","","","","",0,0,false,true,false,false,false);
			Assert.AreEqual(string.Join(",",new[] { listTaskNums[0],listTaskNums[2],listTaskNums[1] }),string.Join(",",table.Rows.Cast<System.Data.DataRow>().Select(x => x["TaskNum"].ToString())));
		}
	}
}
