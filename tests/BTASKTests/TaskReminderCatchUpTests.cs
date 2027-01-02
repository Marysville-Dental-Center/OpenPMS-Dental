// CATCHUP-PROG (docs/specs/catch-up-program.md, section 3; owner, 2026-12-13: "Pop up once on return (Recommended)"): a task reminder that came
// due while the computer was idle pops up once when it is active again, while it is still New or unread; none pops up twice for the same due
// time. TaskReminderCatchUp is given the times, so no test waits on the clock; the main window's wiring is checked in its source. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BTASKTests {
	[TestClass]
	public class TaskReminderCatchUpTests {
		private const int INTERVAL_SECONDS=5;
		private static readonly DateTime _signIn=new DateTime(2026,12,14,8,0,0);

		private static Task MakeReminder(long taskNum,DateTime dateTimeDue,TaskStatusEnum taskStatus=TaskStatusEnum.New,bool isUnread=true) {
			return new Task { TaskNum=taskNum,DateTimeEntry=dateTimeDue,TaskStatus=taskStatus,IsUnread=isUnread,ReminderGroupId="g"+taskNum,
				ReminderType=TaskReminderType.Daily };
		}

		private static List<long> Nums(List<Task> listTasks) {
			return listTasks.Select(x => x.TaskNum).ToList();
		}

		[TestMethod]
		public void DueWithinTheInterval_PopsUpAsBefore_Once() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(10)) };
			CollectionAssert.AreEqual(new long[0],Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(9),INTERVAL_SECONDS,false)),"Not due yet.");
			CollectionAssert.AreEqual(new long[] { 1 },Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(10).AddSeconds(3),INTERVAL_SECONDS,false)));
			CollectionAssert.AreEqual(new long[0],Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(10).AddSeconds(5),INTERVAL_SECONDS,false)),
				"A second tick inside the same interval does not pop it up again.");
		}

		[TestMethod]
		public void DueWhileIdle_PopsUpOnceOnReturn() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(20)),MakeReminder(2,_signIn.AddMinutes(40)) };
			Assert.AreEqual(0,catchUp.GetDue(listReminders,_signIn.AddMinutes(5),INTERVAL_SECONDS,false).Count);
			//Idle from 8:05 to 9:00: no pass runs. Old rule: only the last 5 seconds counted, so neither ever popped up.
			DateTime dateTimeReturn=_signIn.AddHours(1);
			CollectionAssert.AreEqual(new long[] { 1,2 },Nums(catchUp.GetDue(listReminders,dateTimeReturn,INTERVAL_SECONDS,false)));
			Assert.AreEqual(dateTimeReturn,catchUp.CheckedThrough);
			Assert.AreEqual(0,catchUp.GetDue(listReminders,dateTimeReturn.AddSeconds(5),INTERVAL_SECONDS,false).Count,"Never twice.");
			Assert.AreEqual(0,catchUp.GetDue(listReminders,dateTimeReturn.AddHours(2),INTERVAL_SECONDS,false).Count,"Not after another idle spell.");
		}

		[TestMethod]
		public void DueWhileIdle_ReadOrDoneMeanwhile_DoesNotPopUp() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(20)),MakeReminder(2,_signIn.AddMinutes(30)),
				MakeReminder(3,_signIn.AddMinutes(40)) };
			//The database now: 1 was marked done on another computer, 2 is still new, 3 was deleted.
			Func<List<long>,List<Task>> funcRefresh=listTaskNums => new List<Task> {
				MakeReminder(1,_signIn.AddMinutes(20),TaskStatusEnum.Done,isUnread:false),MakeReminder(2,_signIn.AddMinutes(30)) }
				.FindAll(x => listTaskNums.Contains(x.TaskNum));
			CollectionAssert.AreEqual(new long[] { 2 },Nums(catchUp.GetDue(listReminders,_signIn.AddHours(1),INTERVAL_SECONDS,false,funcRefresh)));
		}

		[TestMethod]
		public void DueWhileIdle_TrackedByUser_UsesUnread() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(20),TaskStatusEnum.Viewed,isUnread:true),
				MakeReminder(2,_signIn.AddMinutes(30),TaskStatusEnum.New,isUnread:false) };
			CollectionAssert.AreEqual(new long[] { 1 },Nums(catchUp.GetDue(listReminders,_signIn.AddHours(1),INTERVAL_SECONDS,isTrackedByUser:true)));
		}

		[TestMethod]
		public void MovedToALaterTime_PopsUpAgainAtTheNewTime() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(10)) };
			CollectionAssert.AreEqual(new long[] { 1 },Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(10),INTERVAL_SECONDS,false)));
			listReminders[0]=MakeReminder(1,_signIn.AddMinutes(25));//Snoozed.
			Assert.AreEqual(0,catchUp.GetDue(listReminders,_signIn.AddMinutes(20),INTERVAL_SECONDS,false).Count);
			CollectionAssert.AreEqual(new long[] { 1 },Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(25).AddSeconds(2),INTERVAL_SECONDS,false)));
		}

		[TestMethod]
		public void FirstPassAfterSignIn_SetsTheMark_ItsRemindersAreNotRepeated() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			Assert.IsNull(catchUp.CheckedThrough);
			Task taskShown=MakeReminder(1,_signIn.AddMinutes(-30));
			catchUp.Start(_signIn,new List<Task> { taskShown });
			Assert.AreEqual(_signIn,catchUp.CheckedThrough);
			List<Task> listReminders=new List<Task> { taskShown,MakeReminder(2,_signIn.AddMinutes(-10)) };
			Assert.AreEqual(0,catchUp.GetDue(listReminders,_signIn.AddMinutes(30),INTERVAL_SECONDS,false).Count,
				"Due before sign-in: the first pass decided them.");
		}

		[TestMethod]
		public void ClockWentBack_ChecksTheIntervalOnly() {
			TaskReminderCatchUp catchUp=new TaskReminderCatchUp();
			catchUp.Start(_signIn,new List<Task>());
			List<Task> listReminders=new List<Task> { MakeReminder(1,_signIn.AddMinutes(-20)),MakeReminder(2,_signIn.AddMinutes(-30).AddSeconds(-2)) };
			CollectionAssert.AreEqual(new long[] { 2 },Nums(catchUp.GetDue(listReminders,_signIn.AddMinutes(-30),INTERVAL_SECONDS,false)));
		}

		///<summary>The main window takes the due reminders from TaskReminderCatchUp, and starts it on the first pass.</summary>
		[TestMethod]
		public void MainWindow_UsesTheCatchUp() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","FormOpenDental.cs"))).Replace("\r\n","\n");
			StringAssert.Contains(source,"private readonly TaskReminderCatchUp _taskReminderCatchUp=new TaskReminderCatchUp();");
			string sourceMine=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","FormOpenDentalTasks.Mine.cs"))).Replace("\r\n","\n");
			StringAssert.Contains(sourceMine,"_taskReminderCatchUp.Start(dateTimeNow,listDue);");
			StringAssert.Contains(sourceMine,"listDue=_taskReminderCatchUp.GetDue(_listTasksReminders,DateTime.Now,");
			StringAssert.Contains(source,"CheckMyTasks();//READS-TASKS B2");
			Assert.IsFalse(source.Contains("x.DateTimeEntry >= DateTime.Now.AddSeconds(-PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs))"),
				"The old window-only check is gone.");
		}
	}
}
