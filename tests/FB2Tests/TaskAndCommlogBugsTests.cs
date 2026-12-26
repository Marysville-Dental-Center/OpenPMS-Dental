// BUGS-TASKS (docs/specs/api-tasks-commlog.md, section 9): the bugs of Edit Task and the Commlog that sit in the windows, with the windows
// themselves on the scratch database (Fb2Db), off the screen: a refused Reply, Delete in a new task's window, Cancel after a note on a done task,
// a changed description, a read-only task, and which commlogs are saved when the program closes. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using UnitTestsCore;
using Task=OpenPmsDentalBusiness.Task;

namespace FB2Tests {
	[TestClass]
	public class TaskAndCommlogBugsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		#region Helpers
		///<summary>Runs a test on an STA thread, connected, with a user of these permissions and a priority to give new tasks. Message boxes are answered
		///with their first button, and those that contain textAnsweredNo with their second; their texts are returned.</summary>
		private static List<string> Run(EnumPermType[] arrayPermTypes,Action<Userod> action,string textAnsweredNo="") {
			List<string> listMessages=new List<string>();
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Userod userod=Fb2Db.LogInWith(arrayPermTypes);
				if(Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Count==0) {
					DefT.CreateDefinition(DefCat.TaskPriorities,"Normal",itemValue:"D");
				}
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=false;//the real message boxes
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					FormUiMessageBox? formUiMessageBox=Application.OpenForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox!=null) {
						string text=formUiMessageBox.AccessibleDescription??"";
						listMessages.Add(text);
						formUiMessageBox.Controls.OfType<System.Windows.Forms.Button>().Skip(textAnsweredNo!="" && text.Contains(textAnsweredNo) ? 1 : 0).First().PerformClick();
					}
				};
				timer.Start();
				try {
					action(userod);
				}
				finally {
					foreach(Form form in Application.OpenForms.Cast<Form>().ToList()) {
						form.Close();//not only disposed: a Commlog stops listening for the program's closing as it closes
						form.Dispose();
					}
					timer.Stop();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
			return listMessages;
		}

		private static Userod NewUser(long taskListInBox=0) {
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup("FB2 "+Guid.NewGuid().ToString("N").Substring(0,8)) });
			if(taskListInBox!=0) {
				userod.TaskListInBox=taskListInBox;
				Userods.Update(userod);
				Cache.Refresh(InvalidType.Security);
			}
			return userod;
		}

		private static long NewList(string descript) {
			return TaskLists.Insert(new TaskList { Descript=descript,DateTimeEntry=DateTime.Now });
		}

		private static Task NewTask(long taskListNum,long userNum,Action<Task>? action=null) {
			Task task=new Task { TaskListNum=taskListNum,Descript="Synthetic: call the lab",UserNum=userNum,DateTimeEntry=DateTime.Today,
				PriorityDefNum=Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Last().DefNum };
			action?.Invoke(task);
			Tasks.Insert(task);
			return Tasks.GetOne(task.TaskNum);
		}

		private static FormTaskEdit Open(Task task,bool isNew=false,Task? taskOld=null) {
			FormTaskEdit formTaskEdit=new FormTaskEdit(task,taskOld);
			formTaskEdit.IsNew=isNew;
			Show(formTaskEdit);
			return formTaskEdit;
		}

		private static void Show(Form form) {
			form.Show();
			form.Location=new Point(-10000,-10000);
			Settle();
		}

		private static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				FrmODBase.DoEvents();
			}
		}

		private static Control Find(Form form,string name) {
			return form.Controls.Find(name,searchAllChildren:true).Single();
		}

		private static void Press(Form form,string name) {
			Control control=Find(form,name);
			control.GetType().GetMethod("OnClick",FLAGS,null,new[] { typeof(EventArgs) },null)!.Invoke(control,new object[] { EventArgs.Empty });
			Settle();
		}

		private static bool IsChecked(Form form,string name) {
			return ((OpenPmsDental.UI.CheckBox)Find(form,name)).Checked;
		}

		private static void AddNoteInOpenWindow(string note,string button) {
			FormTaskNoteEdit formTaskNoteEdit=Application.OpenForms.OfType<FormTaskNoteEdit>().Single();
			Find(formTaskNoteEdit,"textNote").Text=note;
			Press(formTaskNoteEdit,button);
		}

		private static string TaskRow(long taskNum) {
			return Fb2Db.Scalar("SELECT CONCAT(TaskListNum,' ',TaskStatus,' ',UserNum,' ',YEAR(DateTimeFinished)) FROM task WHERE TaskNum="+taskNum)??"";
		}

		private static long CountMarks(long taskNum,long userNum) {
			return long.Parse(Fb2Db.Scalar("SELECT COUNT(*) FROM taskunread WHERE TaskNum="+taskNum+" AND UserNum="+userNum)!);
		}
		#endregion Helpers

		#region Edit Task
		[TestMethod]
		[Timeout(180000)]
		public void Bug1_AChangedDescription_IsMarkedForItsReaders_AndPopsUp() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=NewList("Lab");
				Userod userodReader=NewUser();
				Userod userodAuthor=NewUser();
				TaskSubscriptions.TrySubscList(taskListNum,userodReader.UserNum);
				Task task=NewTask(taskListNum,userodAuthor.UserNum);
				FormTaskEdit formTaskEdit=Open(task.Copy());
				Find(formTaskEdit,"textDescriptOverride").Text="Lab";
				Press(formTaskEdit,"butSave");
				Assert.AreEqual(0L,CountMarks(task.TaskNum,userodReader.UserNum),"the short description");
				formTaskEdit=Open(Tasks.GetOne(task.TaskNum));
				Find(formTaskEdit,"textDescript").Text="Synthetic: call the lab today";
				Press(formTaskEdit,"butSave");
				Assert.IsTrue(formTaskEdit.IsDisposed,"saved and closed");
				Assert.AreEqual(1L,CountMarks(task.TaskNum,userodReader.UserNum));
				Assert.AreEqual(1L,CountMarks(task.TaskNum,userodAuthor.UserNum));
				Assert.AreEqual(0L,CountMarks(task.TaskNum,userod.UserNum),"not for the user who changed it");
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM signalod WHERE IType="+(int)InvalidType.TaskPopup+" AND FKey="+task.TaskNum));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug17_DeleteInANewTasksWindow_CopiesItNowhere() {
			Run(new[] { EnumPermType.TaskDelete },userod => {
				long taskListNum=NewList("Front desk");
				long taskListNumOther=NewList("Hygiene");
				Task task=new Task { TaskListNum=-1 };
				Tasks.Insert(task);
				Task taskOld=task.Copy();
				task.TaskListNum=taskListNum;
				task.UserNum=userod.UserNum;
				task.Descript="Synthetic: not wanted";
				FormTaskEdit formTaskEdit=Open(task,isNew:true,taskOld);
				Press(formTaskEdit,"butDelete");
				Assert.AreEqual(DialogResult.OK,formTaskEdit.DialogResult);
				Assert.IsTrue(formTaskEdit.IsDeletedHere);
				formTaskEdit.SaveCopy(new List<long> { taskListNumOther });//as Edit Appointment and the dictated lists go on after OK
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM task WHERE TaskNum="+task.TaskNum+" OR TaskListNum="+taskListNumOther));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug19_ARefusedReply_LeavesTheTaskInItsList() {
			List<string> listMessages=Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=NewList("Lab");
				Userod userodAuthor=NewUser(NewList("Inbox of the author"));
				Task task=NewTask(taskListNum,userodAuthor.UserNum);
				FormTaskEdit formTaskEdit=Open(task);
				Press(formTaskEdit,"butReply");//nothing changed yet, so it asks for the note
				//Someone else changes the task meanwhile, so the save is refused.
				Fb2Db.Execute("UPDATE task SET Descript='Synthetic: changed elsewhere' WHERE TaskNum="+task.TaskNum);
				AddNoteInOpenWindow("Done, see the lab slip.","butSave");
				Assert.IsFalse(formTaskEdit.IsDisposed,"refused: the window stays open");
				Assert.AreEqual(taskListNum,formTaskEdit.TaskCur.TaskListNum,"a later Save keeps the list the window shows");
				Assert.AreEqual(1,((OpenPmsDental.UI.GridOD)Find(formTaskEdit,"gridMain")).ListGridRows.Count,"the note is saved, and shown (bug 34)");
				Assert.AreEqual(1L,CountMarks(task.TaskNum,userodAuthor.UserNum),"and its readers are told");
				formTaskEdit.Close();
				Settle();
				StringAssert.StartsWith(TaskRow(task.TaskNum),taskListNum+" ");
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM taskhist WHERE IsNoteChange=1 AND TaskNum="+task.TaskNum));
			});
			CollectionAssert.AreEqual(new[] { "Not allowed to save changes because the task has been altered by someone else." },listMessages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug19_AReply_GoesToTheInbox_WithItsNoteInTheHistory() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNumInbox=NewList("Inbox of the author");
				Userod userodAuthor=NewUser(taskListNumInbox);
				Task task=NewTask(NewList("Lab"),userodAuthor.UserNum,x => {
					x.TaskStatus=TaskStatusEnum.Done;
					x.DateTimeFinished=new DateTime(2026,1,2);
				});
				FormTaskEdit formTaskEdit=Open(task);
				Press(formTaskEdit,"butReply");
				AddNoteInOpenWindow("Done, see the lab slip.","butSave");
				Assert.IsTrue(formTaskEdit.IsDisposed,"sent and closed");
				Assert.AreEqual(taskListNumInbox+" "+(int)TaskStatusEnum.Viewed+" "+userodAuthor.UserNum+" 1",TaskRow(task.TaskNum),"open again, without its finished time (bug 18)");
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM taskhist WHERE IsNoteChange=1 AND TaskNum="+task.TaskNum));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug33_CancelAfterANoteOnADoneTask_OpensItAgain_AndSavesNothingElse() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=NewList("Lab");
				Userod userodAuthor=NewUser();
				Task task=NewTask(taskListNum,userodAuthor.UserNum,x => {
					x.TaskStatus=TaskStatusEnum.Done;
					x.DateTimeFinished=new DateTime(2026,1,2);
				});
				FormTaskEdit formTaskEdit=Open(task);
				Assert.IsTrue(IsChecked(formTaskEdit,"checkDone"));
				formTaskEdit.TaskCur.UserNum=userod.UserNum;//as Change User does
				Press(formTaskEdit,"butAddNote");
				AddNoteInOpenWindow("One more thing.","butSave");
				formTaskEdit.Close();
				Settle();
				Assert.AreEqual(taskListNum+" "+(int)TaskStatusEnum.Viewed+" "+userodAuthor.UserNum+" 1",TaskRow(task.TaskNum));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ReadOnlyTask_DoneIsOfferedByTheOneRule() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=NewList("Lab");
				Userod userodOther=NewUser();
				Task task=NewTask(taskListNum,userod.UserNum,x => x.IsReadOnly=true);
				TaskNotes.Insert(new TaskNote { TaskNum=task.TaskNum,UserNum=userodOther.UserNum,Note="Synthetic" });
				FormTaskEdit formTaskEdit=Open(task.Copy());
				Assert.IsTrue(Find(formTaskEdit,"checkDone").Enabled,"the author, also in a list that is not theirs and with another's note");
				Assert.IsTrue(((TextBoxBase)Find(formTaskEdit,"textDescript")).ReadOnly,"the rest stays off");
				formTaskEdit.Close();
				Task taskOther=NewTask(taskListNum,userodOther.UserNum,x => x.IsReadOnly=true);
				formTaskEdit=Open(taskOther);
				Assert.IsFalse(Find(formTaskEdit,"checkDone").Enabled,"somebody else's");
				formTaskEdit.Close();
				Settle();
			});
		}
		#endregion Edit Task

		#region Edit Task through the OpenPMS API
		///<summary>With tasks saved through the OpenPMS API, which does not answer. The window is closed before the area is direct again.</summary>
		private static void WithTasksRouted(Action action) {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TasksCommlog;
			ApiRows.FuncGetSessionOverride=() => throw new ApiException("updateTask",0,"no_answer","","The OpenPMS API does not answer.");
			try {
				action();
				foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => !(x is FormTaskEdit)).ToList()) {
					form.Close();
				}
				Application.OpenForms.OfType<FormTaskEdit>().ToList().ForEach(x => x.Close());
				Settle();
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
		}

		///<summary>Presses a button or list; any window it opens is closed at once, and returned by its title.</summary>
		private static List<string> CloseWhatOpens(Action action) {
			List<string> listTitles=new List<string>();
			using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
			timer.Tick+=(sender,e) => {
				Form? form=Application.OpenForms.Cast<Form>().LastOrDefault(x => x.Modal && !(x is FormUiMessageBox));
				if(form!=null) {
					listTitles.Add(form.Text);
					form.Close();
				}
			};
			timer.Start();
			action();
			return listTitles;
		}

		///<summary>An attachment is added to the task as it is stored, about its stored patient. While another patient was picked and not saved, the window says so and opens nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Routed_AttachmentsOfATaskAboutAnotherPatientNow_WaitForItsSave() {
			List<string> listMessages=Run(new[] { EnumPermType.TaskEdit },userod => {
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"First").PatNum;
				long patNumOther=PatientT.CreatePatient(lName:"Sampleton",fName:"Second").PatNum;
				Task task=NewTask(NewList("Lab"),userod.UserNum,x => {
					x.ObjectType=TaskObjectType.Patient;
					x.KeyNum=patNum;
				});
				WithTasksRouted(() => {
					FormTaskEdit formTaskEdit=Open(task);
					formTaskEdit.TaskCur.KeyNum=patNumOther;//as Change does
					Press(formTaskEdit,"butAttachments");
					Assert.IsFalse(Application.OpenForms.OfType<FormTaskAttachments>().Any());
					formTaskEdit.TaskCur.KeyNum=patNum;
					Press(formTaskEdit,"butAttachments");
					Assert.AreEqual(1,Application.OpenForms.OfType<FormTaskAttachments>().Count(),"as it is stored");
				});
			});
			CollectionAssert.AreEqual(new[] { "You changed whom this task is about. Save the task first, then open it again to add attachments." },listMessages);
		}

		///<summary>A new task keeps its attachments until Save, and a document is one patient's: while one is there, neither Change nor the list changes whom the task is about.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Routed_ANewTaskWithADocumentOfItsPatient_StaysAboutThatPatient() {
			const string MESSAGE="This task has a document of its patient attached. Delete that attachment first, then change whom the task is about.";
			const string QUESTION="The linked object will no longer be attached.  Continue?";
			List<string> listMessages=Run(new[] { EnumPermType.TaskEdit },userod => {
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"First").PatNum;
				long taskListNum=NewList("Lab");
				WithTasksRouted(() => {
					Task task=new Task { TaskListNum=taskListNum,UserNum=userod.UserNum,Descript="Synthetic: call the lab",ObjectType=TaskObjectType.Patient,KeyNum=patNum };
					FormTaskEdit formTaskEdit=Open(task,isNew:true);
					TaskPending taskPending=(TaskPending)typeof(FormTaskEdit).GetField("_taskPending",FLAGS)!.GetValue(formTaskEdit)!;
					taskPending.ListTaskAttachments.Add(new TaskAttachment { DocNum=81,Description="Synthetic" });
					Assert.AreEqual("",string.Join("|",CloseWhatOpens(() => Press(formTaskEdit,"butChange"))),"Select Patient does not open");
					PressObjectType(formTaskEdit,TaskObjectType.None);
					Assert.AreEqual(TaskObjectType.Patient+" "+patNum,formTaskEdit.TaskCur.ObjectType+" "+formTaskEdit.TaskCur.KeyNum);
					Assert.AreEqual(TaskObjectType.Patient,GetObjectType(formTaskEdit).GetSelected<TaskObjectType>(),"the list shows it again");
					taskPending.ListTaskAttachments.Clear();
					Assert.AreEqual(1,CloseWhatOpens(() => Press(formTaskEdit,"butChange")).Count,"without the document Select Patient opens");
					PressObjectType(formTaskEdit,TaskObjectType.None);
					Assert.AreEqual(TaskObjectType.None+" 0",formTaskEdit.TaskCur.ObjectType+" "+formTaskEdit.TaskCur.KeyNum);
				});
			});
			CollectionAssert.AreEqual(new[] { MESSAGE,MESSAGE,QUESTION },listMessages);
		}

		private static OpenPmsDental.UI.ListBox GetObjectType(FormTaskEdit formTaskEdit) {
			return (OpenPmsDental.UI.ListBox)Find(formTaskEdit,"listObjectType");
		}

		///<summary>A click in the list: it selects first, then the window's handler runs.</summary>
		private static void PressObjectType(FormTaskEdit formTaskEdit,TaskObjectType taskObjectType) {
			GetObjectType(formTaskEdit).SetSelectedEnum(taskObjectType);
			typeof(FormTaskEdit).GetMethod("listObjectType_MouseDown",FLAGS)!.Invoke(formTaskEdit,new object?[] { null,new MouseEventArgs(MouseButtons.Left,1,1,1,0) });
			Settle();
		}
		#endregion Edit Task through the OpenPMS API

		#region The reminders in the Appointments module, and the task list
		private static void Set(UserControlTasks userControlTasks,string field,object? value) {
			typeof(UserControlTasks).GetField(field,FLAGS)!.SetValue(userControlTasks,value);
		}

		private static void Invoke(UserControlTasks userControlTasks,string method,params object[] arrayArgs) {
			typeof(UserControlTasks).GetMethod(method,FLAGS)!.Invoke(userControlTasks,arrayArgs);
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug8_ADatedTab_CopiesTheRepeatingList_AlsoAfterCut() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=TaskLists.Insert(new TaskList { Descript="Repeating",IsRepeating=true,DateType=TaskDateType.Day,DateTimeEntry=DateTime.Now });
				long taskListNumBelow=TaskLists.Insert(new TaskList { Descript="Repeating below",Parent=taskListNum,IsRepeating=true,DateTimeEntry=DateTime.Now });
				NewTask(taskListNumBelow,userod.UserNum,x => x.IsRepeating=true);
				using UserControlTasks userControlTasks=new UserControlTasks();
				Set(userControlTasks,"_wasCut",true);//something else is cut
				TaskList taskListDated=TaskLists.GetOne(taskListNum);//as FillGrid makes it for the date
				taskListDated.DateTL=DateTime.Today;
				taskListDated.FromNum=taskListNum;
				taskListDated.IsRepeating=false;
				Invoke(userControlTasks,"DuplicateExistingList",taskListDated,true);
				TaskList taskListDb=TaskLists.GetOne(taskListNum);
				Assert.IsTrue(taskListDb.IsRepeating,"it still repeats");
				Assert.AreEqual(DateTime.MinValue,taskListDb.DateTL);
				List<TaskList> listTaskLists=TaskLists.GetAll();
				TaskList taskListCopy=listTaskLists.Single(x => x.FromNum==taskListNum);
				TaskList taskListBelowCopy=listTaskLists.Single(x => x.Parent==taskListCopy.TaskListNum);
				Assert.AreEqual(taskListNum,TaskLists.GetOne(taskListNumBelow).Parent,"the list below the original stays there");
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM task WHERE IsRepeating=1 AND TaskListNum="+taskListNumBelow));
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM task WHERE IsRepeating=0 AND TaskListNum="+taskListBelowCopy.TaskListNum));
			});
		}

		///<summary>The copy of the day that is done, with Show Finished off, or archived: each refresh of the tab made another one.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug42_ADatedTab_MakesNoSecondCopy_OfWhatItDoesNotShow() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				bool isRepeatingBefore=PrefC.GetBool(PrefName.TasksUseRepeating);
				Prefs.UpdateBool(PrefName.TasksUseRepeating,true);
				try {
					Task task=NewTask(0,userod.UserNum,x => { x.IsRepeating=true; x.DateType=TaskDateType.Day; });
					long taskListNum=TaskLists.Insert(new TaskList { Descript="Repeating "+task.TaskNum,IsRepeating=true,DateType=TaskDateType.Day,DateTimeEntry=DateTime.Now });
					long CountTasks() {
						return long.Parse(Fb2Db.Scalar("SELECT COUNT(*) FROM task WHERE FromNum="+task.TaskNum)!);
					}
					long CountLists() {
						return long.Parse(Fb2Db.Scalar("SELECT COUNT(*) FROM tasklist WHERE FromNum="+taskListNum)!);
					}
					using Form form=new Form { Size=new Size(900,600) };
					UserControlTasks userControlTasks=new UserControlTasks { Dock=DockStyle.Fill };
					form.Controls.Add(userControlTasks);
					Show(form);
					userControlTasks.InitializeOnStartup();
					object tabControl=typeof(UserControlTasks).GetField("tabControl",FLAGS)!.GetValue(userControlTasks)!;
					tabControl.GetType().GetProperty("SelectedTab")!.SetValue(tabControl,typeof(UserControlTasks).GetField("tabDate",FLAGS)!.GetValue(userControlTasks));
					void Refresh() {
						typeof(UserControlTasks).GetMethod("FillGrid",FLAGS)!.Invoke(userControlTasks,new object?[] { null,false,false });
					}
					Refresh();
					Assert.AreEqual("1 1",CountTasks()+" "+CountLists());
					//The list's copy is worked on, so that a refresh does not take it away, and archived; the task's is done.
					long taskListNumCopy=long.Parse(Fb2Db.Scalar("SELECT TaskListNum FROM tasklist WHERE FromNum="+taskListNum)!);
					NewTask(taskListNumCopy,userod.UserNum,x => x.TaskStatus=TaskStatusEnum.Done);
					Fb2Db.Scalar("UPDATE tasklist SET TaskListStatus="+(int)TaskListStatusEnum.Archived+" WHERE TaskListNum="+taskListNumCopy);
					Fb2Db.Scalar("UPDATE task SET TaskStatus="+(int)TaskStatusEnum.Done+",DateTimeFinished=NOW() WHERE FromNum="+task.TaskNum);
					Refresh();
					Refresh();
					Assert.AreEqual("1 1",CountTasks()+" "+CountLists());
				}
				finally {
					Prefs.UpdateBool(PrefName.TasksUseRepeating,isRepeatingBefore);
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug14_APastedTasksHistory_KeepsItsAuthor() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				Userod userodAuthor=NewUser();
				Task task=NewTask(NewList("From here"),userodAuthor.UserNum);
				TaskList taskListTo=TaskLists.GetOne(NewList("To here"));
				using UserControlTasks userControlTasks=new UserControlTasks();
				Set(userControlTasks,"_listTaskListTreeHistory",new List<TaskList> { taskListTo });
				Set(userControlTasks,"_dictTaskLists",new Dictionary<long,TaskList>());
				Set(userControlTasks,"_wasCut",true);
				Set(userControlTasks,"_taskClip",task);
				Invoke(userControlTasks,"Paste_Clicked");
				Assert.AreEqual(taskListTo.TaskListNum,Tasks.GetOne(task.TaskNum).TaskListNum);
				TaskHist taskHist=TaskHists.GetArchivesForTask(task.TaskNum).Single();
				StringAssert.StartsWith(taskHist.Descript,"This task was cut from task list ");
				Assert.AreEqual(userodAuthor.UserNum,taskHist.UserNum,"the author");
				Assert.AreEqual(userod.UserNum,taskHist.UserNumHist,"who pasted it");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug29_AReminderDeletedElsewhere_SaysSo_AndLeavesTheList() {
			List<string> listMessages=Run(new[] { EnumPermType.TaskEdit },userod => {
				Task task=NewTask(NewList("Reminders"),userod.UserNum);
				using ControlAppt controlAppt=new ControlAppt();
				OpenPmsDental.UI.GridOD gridReminders=(OpenPmsDental.UI.GridOD)typeof(ControlAppt).GetField("gridReminders",FLAGS)!.GetValue(controlAppt)!;
				controlAppt.RefreshReminders(new List<Task> { task });
				Assert.AreEqual(1,gridReminders.ListGridRows.Count);
				Tasks.Delete(task.TaskNum);
				typeof(ControlAppt).GetMethod("gridReminders_CellDoubleClick",FLAGS)!.Invoke(controlAppt,
					new object[] { gridReminders,new OpenPmsDental.UI.ODGridClickEventArgs(1,0,MouseButtons.Left) });
				Assert.AreEqual(0,gridReminders.ListGridRows.Count);
				Assert.AreEqual(0,Application.OpenForms.OfType<FormTaskEdit>().Count());
			});
			CollectionAssert.AreEqual(new[] { "Task already deleted." },listMessages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ReadOnlyTask_DoneFromTheReminders_IsRefused_AndTheReminderStays() {
			List<string> listMessages=Run(new[] { EnumPermType.TaskEdit },userod => {
				Task task=NewTask(NewList("Reminders"),NewUser().UserNum,x => x.IsReadOnly=true);
				using ControlAppt controlAppt=new ControlAppt();
				OpenPmsDental.UI.GridOD gridReminders=(OpenPmsDental.UI.GridOD)typeof(ControlAppt).GetField("gridReminders",FLAGS)!.GetValue(controlAppt)!;
				controlAppt.RefreshReminders(new List<Task> { task });
				gridReminders.SetSelected(0,true);
				typeof(ControlAppt).GetMethod("menuItemReminderDone_Click",FLAGS)!.Invoke(controlAppt,new object[] { gridReminders,EventArgs.Empty });
				Assert.AreEqual(1,gridReminders.ListGridRows.Count);
				Assert.AreEqual(TaskStatusEnum.New,Tasks.GetOne(task.TaskNum).TaskStatus);
			});
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.EndsWith(listMessages[0],"Edit Read Only Tasks");
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug35_AReadOnlyTasksAttachment_OpensReadOnlyFromTheList() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				long taskListNum=NewList("Lab");
				foreach(bool isReadOnly in new[] { true,false }) {
					Task task=NewTask(taskListNum,userod.UserNum,x => x.IsReadOnly=isReadOnly);
					TaskAttachment taskAttachment=new TaskAttachment { TaskNum=task.TaskNum,Description="Slip",TextValue="Synthetic" };
					TaskAttachments.Insert(taskAttachment);
					using Form form=new Form();
					UserControlTasks userControlTasks=new UserControlTasks();
					form.Controls.Add(userControlTasks);
					Invoke(userControlTasks,"NavAtt_Clicked",taskAttachment);
					FormTaskAttachmentEdit formTaskAttachmentEdit=Application.OpenForms.OfType<FormTaskAttachmentEdit>().Single();
					formTaskAttachmentEdit.Location=new Point(-10000,-10000);
					Assert.AreEqual(isReadOnly,formTaskAttachmentEdit.IsReadOnly);
					formTaskAttachmentEdit.Close();
					Settle();
				}
			});
		}

		///<summary>The Tasks window on the Main tab in this list, off the screen.</summary>
		private static void InList(long taskListNum,bool isShowingFinished,Action<UserControlTasks,OpenPmsDental.UI.GridOD> action) {
			using Form form=new Form { Size=new Size(900,600) };
			UserControlTasks userControlTasks=new UserControlTasks { Dock=DockStyle.Fill };
			form.Controls.Add(userControlTasks);
			Show(form);
			userControlTasks.InitializeOnStartup();
			userControlTasks.TaskTab=UserControlTasksTab.Main;
			Set(userControlTasks,"_isShowFinishedTasks",isShowingFinished);
			Set(userControlTasks,"_dateTimeStartShowFinished",DateTime.MinValue);
			Set(userControlTasks,"_listTaskListTreeHistory",new List<TaskList> { TaskLists.GetOne(taskListNum) });
			Refresh(userControlTasks,null);
			action(userControlTasks,(OpenPmsDental.UI.GridOD)typeof(UserControlTasks).GetField("gridMain",FLAGS)!.GetValue(userControlTasks)!);
		}

		///<summary>As the program does when signals of other computers come in; null reads everything again.</summary>
		private static void Refresh(UserControlTasks userControlTasks,List<Signalod>? listSignalods) {
			typeof(UserControlTasks).GetMethod("FillGrid",FLAGS)!.Invoke(userControlTasks,new object?[] { listSignalods,false,false });
		}

		private static void SelectTask(OpenPmsDental.UI.GridOD gridMain,long taskNum) {
			gridMain.SetSelected(gridMain.ListGridRows.FindIndex(x => x.Tag is Task task && task.TaskNum==taskNum),true);
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug5_ATaskDeletedInItsList_IsLoggedWithTheListsName() {
			Run(new[] { EnumPermType.TaskEdit,EnumPermType.TaskDelete },userod => {
				Task task=NewTask(NewList("Lab calls"),userod.UserNum);
				InList(task.TaskListNum,isShowingFinished:false,(userControlTasks,gridMain) => {
					SelectTask(gridMain,task.TaskNum);
					Invoke(userControlTasks,"Delete_Clicked");
				});
				Assert.IsNull(Tasks.GetOne(task.TaskNum));
				Assert.AreEqual("Deleted task from tasklist Lab calls.",
					Fb2Db.Scalar("SELECT GROUP_CONCAT(LogText) FROM securitylog WHERE PermType="+(int)EnumPermType.TaskEdit+" AND FKey="+task.TaskNum));
			});
		}

		///<summary>Another computer shows the list above, with the count of new tasks behind the name of the list the task is in. Done in a list sends a signal of the task
		///alone, which that computer has no row for. The OpenPMS API signals the task's list too, as the task's window does.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug57_ATaskDoneInItsList_IsStillCountedInTheListAbove_UntilTheListIsSignalled() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				bool isByUserBefore=PrefC.GetBool(PrefName.TasksNewTrackedByUser);
				Prefs.UpdateBool(PrefName.TasksNewTrackedByUser,false);
				try {
					long taskListNumAbove=NewList("Office");
					long taskListNum=TaskLists.Insert(new TaskList { Descript="Lab calls",Parent=taskListNumAbove,DateTimeEntry=DateTime.Now });
					Task task=NewTask(taskListNum,userod.UserNum);
					InList(taskListNumAbove,isShowingFinished:false,(userControlTasks,gridMain) => {
						int GetCount() {
							return gridMain.ListGridRows.Select(x => x.Tag).OfType<TaskList>().Single(x => x.TaskListNum==taskListNum).NewTaskCount;
						}
						Assert.AreEqual(1,GetCount());
						List<long> listSignalNums=Tasks.MarkDoneAndSignal(task);//on the other computer: this one is told of its signals only
						List<Signalod> listSignalods=listSignalNums.Select(x => OpenPmsDentalBusiness.Crud.SignalodCrud.SelectOne(x)).ToList();
						Assert.AreEqual(InvalidType.Task,listSignalods.Single().IType);
						Refresh(userControlTasks,listSignalods);
						Assert.AreEqual(1,GetCount(),"done, and still counted");
						Refresh(userControlTasks,new List<Signalod> { new Signalod { IType=InvalidType.TaskList,FKeyType=KeyType.Undefined,FKey=taskListNum } });
						Assert.AreEqual(0,GetCount(),"with the signal the API sends");
					});
				}
				finally {
					Prefs.UpdateBool(PrefName.TasksNewTrackedByUser,isByUserBefore);
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug58_ADoneTaskMarkedDoneAgain_LosesItsMarksAndNothingElse() {
			Run(new[] { EnumPermType.TaskEdit },userod => {
				Userod userodReader=NewUser();
				long taskListNum=NewList("Lab calls");
				Task task=NewTask(taskListNum,userod.UserNum,x => x.TaskStatus=TaskStatusEnum.Done);//a row of an earlier version: done, without a time
				Task taskTimed=NewTask(taskListNum,userod.UserNum,x => { x.TaskStatus=TaskStatusEnum.Done; x.DateTimeFinished=new DateTime(2026,5,6,9,30,0); });
				InList(taskListNum,isShowingFinished:true,(userControlTasks,gridMain) => {
					foreach(Task taskDone in new[] { task,taskTimed }) {
						Fb2Db.Scalar("INSERT INTO taskunread (TaskNum,UserNum) VALUES ("+taskDone.TaskNum+","+userodReader.UserNum+")");
						string row=TaskRow(taskDone.TaskNum);
						gridMain.SetAll(false);
						SelectTask(gridMain,taskDone.TaskNum);
						Invoke(userControlTasks,"Done_Clicked");
						Assert.AreEqual(row,TaskRow(taskDone.TaskNum),"its finished time stays, or stays none");
						Assert.AreEqual(0,TaskHists.GetArchivesForTask(taskDone.TaskNum).Count);
						Assert.AreEqual(0,CountMarks(taskDone.TaskNum,userodReader.UserNum));
					}
				});
			});
		}
		#endregion The reminders in the Appointments module, and the task list

		#region Commlog
		private static FrmCommItem OpenCommlog(Commlog commlog,bool isPersistent=false) {
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.IsPersistent=isPersistent;
			frmCommItem.Show();
			Form formFrame=(Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmCommItem)!;
			formFrame.Location=new Point(-10000,-10000);
			Assert.AreEqual("FormCommItem",formFrame.Name,"the name the main window looks for as it closes");
			Settle();
			return frmCommItem;
		}

		private static void SetNote(FrmCommItem frmCommItem,string text) {
			object textNote=typeof(FrmCommItem).GetField("textNote",FLAGS)!.GetValue(frmCommItem)!;
			textNote.GetType().GetProperty("Text")!.SetValue(textNote,text);
		}

		private static Commlog NewCommlog(long patNum,string note="",long commType=0) {
			return new Commlog { PatNum=patNum,CommDateTime=DateTime.Now,CommType=commType==0 ? Commlogs.GetTypeAuto(CommItemTypeAuto.MISC) : commType,Note=note,
				Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,UserNum=Security.CurUser.UserNum,IsNew=true };
		}

		private static Commlog SavedCommlog(long patNum,string note,long commType=0) {
			Commlog commlog=NewCommlog(patNum,note,commType);
			commlog.IsNew=false;
			Commlogs.Insert(commlog);
			return Commlogs.GetOne(commlog.CommlogNum);
		}

		private static string Notes(long patNum) {
			return string.Join("|",Commlogs.Refresh(patNum).OrderBy(x => x.CommlogNum).Select(x => x.Note));
		}

		private static void FireClose(bool isForced) {
			ODEvent.Fire(ODEventType.CommItemSave,isForced ? "ShutdownAllWorkstations" : null);//as FormOpenDental.SaveWork does
			Settle();
		}

		///<summary>SIGNED-TEXTS: the signature was over the text as typed, and shown as invalid as soon as the entry was opened again, because an emoji is not kept.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASignedCommlogWithAnEmoji_IsValidWhenItIsRead() {
			Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
				Prefs.UpdateBool(PrefName.CommLogAutoSave,false);
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Signed").PatNum;
				FrmCommItem frmCommItem=OpenCommlog(NewCommlog(patNum));
				SetNote(frmCommItem,"Called \u2714 \uD83D\uDE00");
				object wrapperWpf=typeof(FrmCommItem).GetField("signatureBoxWrapper",FLAGS)!.GetValue(frmCommItem)!;
				OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapper=(OpenPmsDental.UI.SignatureBoxWrapper)wrapperWpf.GetType().GetField("signatureBoxWrapper",FLAGS)!.GetValue(wrapperWpf)!;
				((OpenPmsDental.UI.SignatureBox)typeof(OpenPmsDental.UI.SignatureBoxWrapper).GetField("signatureBox",FLAGS)!.GetValue(signatureBoxWrapper)!)
					.SetPointList(new List<PointF> { new PointF(5,5),new PointF(6,7),new PointF(20,22) });
				typeof(FrmCommItem).GetMethod("signatureBoxWrapper_SignatureChanged",FLAGS)!.Invoke(frmCommItem,new object?[] { null,EventArgs.Empty });
				typeof(FrmCommItem).GetMethod("butSave_Click",FLAGS)!.Invoke(frmCommItem,new object?[] { null,EventArgs.Empty });
				Settle();
				Commlog commlog=Commlogs.Refresh(patNum).Single();
				Assert.AreEqual("Called \u2714 \uFFFD",commlog.Note);
				Assert.AreNotEqual("",commlog.Signature);
				using OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapperRead=new OpenPmsDental.UI.SignatureBoxWrapper();
				signatureBoxWrapperRead.FillSignature(commlog.SigIsTopaz,commlog.UserNum.ToString()+commlog.CommDateTime+commlog.Mode_+commlog.SentOrReceived+commlog.Note,commlog.Signature);
				Assert.IsTrue(signatureBoxWrapperRead.IsValid);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug25_AForcedClose_SavesOnlyWhatChanged_AndMayBeSaved() {
			long patNum=0;
			Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
				Prefs.UpdateBool(PrefName.CommLogAutoSave,false);
				patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Close").PatNum;
				OpenCommlog(SavedCommlog(patNum,"Not touched"));
				SetNote(OpenCommlog(SavedCommlog(patNum,"Before")),"After");
				OpenCommlog(NewCommlog(patNum));//new and blank
				SetNote(OpenCommlog(NewCommlog(patNum)),"Typed");
				OpenCommlog(NewCommlog(patNum,"Appt BROKEN for exam"));//new, with the note the program wrote
				FireClose(isForced:true);
				Assert.AreEqual("Not touched|After|Typed|Appt BROKEN for exam",Notes(patNum));
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+patNum+" AND PermType="+(int)EnumPermType.CommlogEdit));
			});
			//A user who may create and not edit: the edit of an existing entry is not saved.
			Run(new[] { EnumPermType.CommlogCreate },userod => {
				long patNumOther=PatientT.CreatePatient(lName:"Sampleton",fName:"CloseNoEdit").PatNum;
				Commlog commlog=SavedCommlog(patNumOther,"Before");
				SetNote(OpenCommlog(commlog),"After");//"Not authorized" is answered; Save is off
				FireClose(isForced:true);
				Assert.AreEqual("Before",Notes(patNumOther));
			});
		}

		///<summary>With its date half typed, a new entry was lost, and an existing one stayed as it was.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug40_AForcedClose_KeepsAnEntryThatDoesNotSave_ForTheNextSignIn() {
			string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"opms-fb2-commlogs-"+Guid.NewGuid().ToString("N"));
			CommlogsKept.FolderOverride=folder;
			try {
				Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
					Prefs.UpdateBool(PrefName.CommLogAutoSave,false);
					long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"HalfTyped").PatNum;
					FrmCommItem frmCommItem=OpenCommlog(NewCommlog(patNum));
					SetNote(frmCommItem,"Typed for ten minutes");
					object textDateTime=typeof(FrmCommItem).GetField("textDateTime",FLAGS)!.GetValue(frmCommItem)!;
					textDateTime.GetType().GetProperty("Text")!.SetValue(textDateTime,"3/4/20");
					textDateTime.GetType().GetProperty("Text")!.SetValue(textDateTime,"not a date");
					FireClose(isForced:true);
					Assert.AreEqual("",Notes(patNum));
					CommlogKept commlogKept=CommlogsKept.ForCurrentUser().GetAll().Single();
					Assert.AreEqual("Typed for ten minutes "+patNum,commlogKept.Note+" "+commlogKept.PatNum);
					Assert.IsFalse(System.Text.Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(System.IO.Directory.GetFiles(folder).Single())).Contains("Typed"),"readable on the disk");
				});
			}
			finally {
				CommlogsKept.FolderOverride=null;
				if(System.IO.Directory.Exists(folder)) {
					System.IO.Directory.Delete(folder,recursive:true);
				}
			}
		}

		///<summary>No to "Add anyway?" closes the window without the referral source: its entries stayed behind, of nobody.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug41_ASecondReferralOfAName_NotAddedAfterAll_LeavesNoEntries() {
			string lName="Sampleton"+Guid.NewGuid().ToString("N").Substring(0,8);
			long commlogNum=0;
			List<string> listMessages=Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit,EnumPermType.ReferralAdd,EnumPermType.ReferralEdit },userod => {
				Referrals.Insert(new Referral { LName=lName,FName="Lee" });
				Cache.Refresh(InvalidType.Referral);
				Commlog commlog=NewCommlog(0,"Asked for a brochure");
				commlogNum=Commlogs.Insert(commlog);
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(new Referral());
				frmReferralEdit.IsNew=true;
				((List<Commlog>)typeof(FrmReferralEdit).GetField("_listCommlogIsNews",FLAGS)!.GetValue(frmReferralEdit)!).Add(commlog);
				frmReferralEdit.Show();
				((Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmReferralEdit)!).Location=new Point(-10000,-10000);
				Settle();
				foreach((string field,string text) in new[] { ("textLName",lName),("textFName","Lee") }) {
					object textBox=typeof(FrmReferralEdit).GetField(field,FLAGS)!.GetValue(frmReferralEdit)!;
					textBox.GetType().GetProperty("Text")!.SetValue(textBox,text);
				}
				typeof(FrmReferralEdit).GetMethod("butSave_Click",FLAGS)!.Invoke(frmReferralEdit,new object?[] { null,EventArgs.Empty });
				Settle();
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM commlog WHERE CommlogNum="+commlogNum));
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM referral WHERE LName='"+lName+"'"));
			},textAnsweredNo:"same name exists");
			Assert.IsTrue(listMessages.Exists(x => x.Contains("same name exists")),string.Join("|",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug25_ACloseThatAsks_SavesOnlyTheWindowThatAlwaysStaysOpen() {
			Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
				Prefs.UpdateBool(PrefName.CommLogAutoSave,false);
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Asks").PatNum;
				FrmCommItem frmCommItem=OpenCommlog(NewCommlog(patNum));
				SetNote(frmCommItem,"The program asks about this one");
				FireClose(isForced:false);
				Assert.AreEqual("",Notes(patNum));
				Assert.IsTrue(frmCommItem.HasUnsavedChanges(),"so its question still counts");
				SetNote(OpenCommlog(NewCommlog(patNum),isPersistent:true),"Nobody asks about this one");
				FireClose(isForced:false);
				Assert.AreEqual("Nobody asks about this one",Notes(patNum));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug36_ASavedCommlogOfAHiddenType_KeepsIt() {
			Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Hidden").PatNum;
				Def def=DefT.CreateDefinition(DefCat.CommLogTypes,"Retired type",isHidden:true);
				FrmCommItem frmCommItem=OpenCommlog(SavedCommlog(patNum,"Before",def.DefNum));
				Assert.IsFalse(frmCommItem.HasUnsavedChanges());
				SetNote(frmCommItem,"After");
				Assert.IsTrue(frmCommItem.SaveAndClose());
				Commlog commlog=Commlogs.Refresh(patNum).Single();
				Assert.AreEqual("After",commlog.Note);
				Assert.AreEqual(def.DefNum,commlog.CommType);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug26_ADeletedCommlogSaysSo_AndACopyForAnotherPatientIsNotSigned() {
			Run(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },userod => {
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"First").PatNum;
				Commlog commlog=SavedCommlog(patNum,"Called");
				commlog.Signature="synthetic";
				commlog.SigIsTopaz=true;
				Commlog commlogCopy=Commlogs.GetCopyForPatient(commlog,patNum+1);
				Assert.AreEqual("Called "+(patNum+1)+" 0  False",commlogCopy.Note+" "+commlogCopy.PatNum+" "+commlogCopy.CommlogNum+" "+commlogCopy.Signature+" "+commlogCopy.SigIsTopaz);
				Assert.AreEqual("synthetic "+patNum,commlog.Signature+" "+commlog.PatNum,"the first patient's is as it was");
				FrmCommItem frmCommItem=OpenCommlog(Commlogs.GetOne(commlog.CommlogNum));
				typeof(FrmCommItem).GetMethod("butDelete_Click",FLAGS)!.Invoke(frmCommItem,new object?[] { null,EventArgs.Empty });//"Delete?" is answered OK
				Settle();
				Assert.IsTrue(frmCommItem.IsDialogOK && frmCommItem.IsDeletedHere);
				Assert.AreEqual("",Notes(patNum));
			});
		}
		#endregion Commlog
	}
}
