// Tasks and commlogs: the task lists, with the clicks in them and in the reminders of the Appointments module, and what other windows file as a task.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using UnitTestsCore;
using static ApiTrialTests.Actions.TasksCommlogRows;
using static ApiTrialTests.Actions.TasksCommlogWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class TasksCommlogListsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Lists
			new TrialAction("A task list is added below another",ArrangeLists,x => AddListIn(x,x.Keys["upper"])),
			new TrialAction("A task list is added at the top",ArrangeLists,x => AddListIn(x,0)),
			new TrialAction("A task list is renamed",ArrangeLists,x => {
				x.Windows[nameof(FormTaskListEdit)]=form => {
					Type(form,"textDescript","Calls of today");
					Get<OpenPmsDental.UI.ListBox>(form,"listObjectType").SetSelectedEnum(TaskObjectType.Patient);
					Save(form);
				};
				OnList(x,"upper","list","menuItemEdit");
			}),
			new TrialAction("A task list is opened, and closed without Save",ArrangeLists,x => OnList(x,"upper","list","menuItemEdit")),
			new TrialAction("A task list somebody else changed meanwhile is saved",ArrangeLists,x => InWindow(x,(FormTaskListEdit)x.Kept["window"],form => {
				Type(form,"textDescript","Calls of today");
				Save(form);
				if(!TaskCalls.IsOn()) {//as the task lists do when the window is closed
					Signalods.SetInvalid(InvalidType.TaskList,KeyType.Undefined,x.Keys["upper"]);
				}
			})) {
				Read=x => {
					FormTaskListEdit formTaskListEdit=new FormTaskListEdit(TaskLists.GetOne(x.Keys["list"]));
					formTaskListEdit.Show();
					x.Kept["window"]=formTaskListEdit;
				},
				Between=x => {
					TaskList taskList=TaskLists.GetOne(x.Keys["list"]);
					TaskList taskListOld=taskList.Copy();
					taskList.Descript="Calls of tomorrow";
					TaskLists.Update(taskList,taskListOld);
				},
			},
			new TrialAction("An empty task list is deleted",x => {
				ArrangeLists(x);
				Subscribe(Security.CurUser.UserNum,x.Keys["list"]);
			},x => OnList(x,"upper","list","menuItemDelete")),
			new TrialAction("A task list with a task cannot be deleted",ArrangeTask,x => OnList(x,"upper","list","menuItemDelete")) { ChangesNothing="the list has a task, so the program refuses" },
			new TrialAction("A task list is moved into another",x => {
				ArrangeTask(x);
				x.Keys["lower"]=AddList("Calls of Friday",x.Keys["list"]);
				x.Keys["lower task"]=AddTask(x.Keys["lower"],descript:"Call the school");
			},x => MoveList(x,x.Keys["upper"],x.Keys["list"],x.Keys["second"])),
			new TrialAction("A task list is moved to the top",ArrangeTask,x => MoveList(x,x.Keys["upper"],x.Keys["list"],0)),
			new TrialAction("A task list is moved into one below itself",x => {
				ArrangeTask(x);
				x.Keys["lower"]=AddList("Calls of Friday",x.Keys["list"]);
				x.Keys["lower task"]=AddTask(x.Keys["lower"],descript:"Call the school");
			},x => MoveList(x,x.Keys["upper"],x.Keys["list"],x.Keys["lower"])),
			new TrialAction("A task list is archived with the lists below it",x => {
				ArrangeArchive(x);
				TaskT.CreateTask(taskListNum:x.Keys["list"],descript:"Order gloves",dateTimeEntry:DateTime.Today.AddDays(-1).AddHours(9),userNum:Security.CurUser.UserNum,
					priorityDefNum:GetPriorities().Last().DefNum,reminderGroupId:"TRIALREMINDER2",reminderType:TaskReminderType.Daily,reminderFrequency:7);
			},x => OnList(x,"","upper","menuArchive")),
			new TrialAction("A task list is taken out of the archive",x => {
				ArrangeArchive(x);
				DataCore.NonQ("UPDATE tasklist SET TaskListStatus="+POut.Int((int)TaskListStatusEnum.Archived)+" WHERE TaskListNum="+POut.Long(x.Keys["upper"]));
			},x => {
				CountBackgroundSaves();
				TaskList taskList=TaskLists.GetOne(x.Keys["upper"]);
				TaskLists.Unarchive(taskList);//as Unarchive in the menu: which archived lists the grid shows is a choice of its own
				if(!TaskCalls.IsOn()) {
					Signalods.SetInvalid(InvalidType.TaskList,KeyType.Undefined,taskList.Parent);
				}
				x.Say("Status",taskList.TaskListStatus);
			}),
			new TrialAction("A task list is subscribed to",ArrangeTask,x => OnList(x,"","upper","menuItemSubscribe")),
			new TrialAction("A task list is subscribed to a second time",x => {
				ArrangeTask(x);
				Subscribe(Security.CurUser.UserNum,x.Keys["upper"]);
			},x => OnList(x,"","upper","menuItemSubscribe")) { ChangesNothing="the user has the subscription, so the program refuses" },
			new TrialAction("The inbox of somebody else is subscribed to",x => {
				ArrangeLists(x);
				SetInbox(x.Keys["other user"],x.Keys["second"]);
				x.Keys["task"]=AddTask(x.Keys["second"],descript:"Which day is free?");
			},x => OnList(x,"","second","menuItemSubscribe")),
			new TrialAction("A subscription is ended",x => {
				ArrangeTask(x);
				Subscribe(Security.CurUser.UserNum,x.Keys["upper"]);
			},x => InLists(x,UserControlTasksTab.ForUser,0,lists => {
				SelectList(lists,x.Keys["upper"]);
				Click(lists,"menuItemUnsubscribe");
			})),
			new TrialAction("The repeating tasks of today are made",x => ArrangeRepeating(x,TaskDateType.Day),x => InLists(x,UserControlTasksTab.RepeatingByDate,0,lists => SayRows(x,lists))),
			new TrialAction("The repeating tasks of this week are made",x => ArrangeRepeating(x,TaskDateType.Week),x => InLists(x,UserControlTasksTab.RepeatingByWeek,0,lists => SayRows(x,lists))),
			new TrialAction("The repeating tasks of this month are made",x => ArrangeRepeating(x,TaskDateType.Month),x => InLists(x,UserControlTasksTab.RepeatingByMonth,0,lists => SayRows(x,lists))),
			#endregion Lists

			#region Tasks in the lists
			new TrialAction("A task is done in its list",ArrangeTask,x => OnTask(x,"menuItemDone")),
			new TrialAction("A reminder is done in its list, and comes again",ArrangeReminder,x => OnTask(x,"menuItemDone")),
			new TrialAction("A task is moved to another list",ArrangeNote,x => Paste(x,"menuItemCut")),
			new TrialAction("A task is moved up in its lists",ArrangeTask,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				SelectTask(lists,x.Keys["task"]);
				Click(lists,"menuItemCut");
				GoTo(lists,UserControlTasksTab.Main,x.Keys["upper"]);
				Click(lists,"menuItemPaste");
			})),
			new TrialAction("A task is copied to another list",x => {
				ArrangeNote(x);
				TaskAttachments.Insert(new TaskAttachment { TaskNum=x.Keys["task"],Description="Report",TextValue="Pages 1 to 3" });
			},x => Paste(x,"menuItemCopy")),
			new TrialAction("A reminder is copied to another list",ArrangeReminder,x => Paste(x,"menuItemCopy")),
			new TrialAction("A task is copied, changed by somebody, and then pasted",ArrangeTask,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				SelectTask(lists,x.Keys["task"]);
				//Copy only remembers the task, so that what somebody changed since is all the same as a copy of the task as it was read then.
				Click(lists,"menuItemCopy");
				Set(lists,"_taskClip",x.Kept["task"]);
				GoTo(lists,UserControlTasksTab.Main,x.Keys["second"]);
				Click(lists,"menuItemPaste");
			})) {
				Read=x => x.Kept["task"]=GetTask(x),
				Between=ChangeAsOther,
			},
			new TrialAction("A task is cut, changed by somebody, and then pasted",ArrangeTask,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				SelectTask(lists,x.Keys["task"]);
				Click(lists,"menuItemCut");
				Set(lists,"_taskClip",x.Kept["task"]);
				GoTo(lists,UserControlTasksTab.Main,x.Keys["second"]);
				Click(lists,"menuItemPaste");
			})) {
				ChangesNothing="the program refuses: somebody else changed the task",
				Read=x => x.Kept["task"]=GetTask(x),
				Between=ChangeAsOther,
			},
			new TrialAction("A task gets another priority in its list",ArrangeTask,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				SelectTask(lists,x.Keys["task"]);
				Press(lists,"menuTaskPriority_Click",Get<GridOD>(lists,"gridMain").SelectedTag<Task>(),GetPriorities().Last());
			})),
			new TrialAction("A task is deleted in its list",ArrangeNote,x => OnTask(x,"menuItemDelete")),
			new TrialAction("A task is sent to me",x => {
				ArrangeTask(x);
				SetInbox(Security.CurUser.UserNum,x.Keys["second"]);
			},x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				SelectTask(lists,x.Keys["task"]);
				Click(lists,"menuItemSendToMe");
				InWindow<FormTaskEdit>(x,form => Save(form));
			})),
			new TrialAction("A task is marked as read in its list",ArrangeTask,x => OnTask(x,"menuItemMarkRead")),
			new TrialAction("A task is marked as read for one user",ArrangeUnread,x => {
				InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
					SelectTask(lists,x.Keys["task"]);
					Click(lists,"menuItemMarkRead");
				});
				x.Say("Marks left",DataCore.GetScalar("SELECT COUNT(*) FROM taskunread WHERE TaskNum="+POut.Long(x.Keys["task"])));
			}),
			new TrialAction("A task is taken off the tab of the new ones",x => {
				ArrangeUnread(x);
				PrefT.UpdateBool(PrefName.TasksNewTrackedByUser,false);
			},x => InLists(x,UserControlTasksTab.UserNew,0,lists => {
				SelectTask(lists,x.Keys["task"]);
				Press(lists,"gridMain_CellClick",lists,new ODGridClickEventArgs(1,Get<GridOD>(lists,"gridMain").GetSelectedIndex(),MouseButtons.Left));
				SayRows(x,lists);
			})),
			new TrialAction("My open tasks are read",x => {
				ArrangeUnread(x);
				ArrangeReminderOfUser(x);
			},x => x.Say("Tasks",string.Join("; ",Tasks.GetNewTasksThisUser(Security.CurUser.UserNum,Clinics.ClinicNum).Select(y => y.Descript+(y.IsUnread ? ", unread" : ""))
				.OrderBy(y => y,StringComparer.Ordinal)))) { ChangesNothing="it only reads" },
			new TrialAction("A reminder is done in the Appointments module",ArrangeReminder,x => {
				CountBackgroundSaves();
				using ControlAppt controlAppt=new ControlAppt();
				controlAppt.RefreshReminders(new List<Task> { GetTask(x) });
				Get<GridOD>(controlAppt,"gridReminders").SetSelected(0,true);
				Press(controlAppt,"menuItemReminderDone_Click");
				x.Say("Reminders left",Get<GridOD>(controlAppt,"gridReminders").ListGridRows.Count);
			}),
			new TrialAction("A reminder is shown",ArrangeReminder,x => {//as the main window when it pops up
				CountBackgroundSaves();
				Task task=GetTask(x);
				if(TaskCalls.IsOn()) {
					TaskSaves.LogAction(task.TaskNum,TaskLoggedAction.ReminderShown);
					return;
				}
				Tasks.TaskEditCreateLog(EnumPermType.TaskReminderPopup,"Reminder of "+RecordReferenceText.Of(RecordKind.Task,task.TaskNum)+" shown to the user",task);
			}),
			new TrialAction("A predetermination is to be withdrawn",ArrangePredetermination,x => {
				CountBackgroundSaves();
				string text=PredetPreAuths.GetWithdrawTaskText("D2740","3",DateOnly.FromDateTime(DateTime.Today.AddDays(-20)),12);
				x.SayKey("The task","task",PredetPreAuths.FileWithdrawTask(x.Keys["patient"],x.Keys["list"],Security.CurUser.UserNum,text));
			}),
			new TrialAction("The history of tasks is deleted up to a date",x => {
				ArrangeTask(x);
				Task task=GetTask(x);
				Task taskOld=task.Copy();
				task.Descript="Call about the bridge";
				Tasks.Update(task,taskOld);
				long taskHistNum=TaskHists.Insert(new TaskHist(taskOld) { UserNumHist=Security.CurUser.UserNum });
				DataCore.NonQ("UPDATE taskhist SET DateTStamp="+POut.DateT(DateTime.Today.AddYears(-3))+" WHERE TaskHistNum="+POut.Long(taskHistNum));
			},x => {
				DateTime date=DateTime.Today.AddYears(-2);
				long countDeleted=TaskHists.DeleteBeforeDate(date);
				x.Say("Deleted",countDeleted);
				if(!TaskCalls.IsOn()) {//as Remove Old Data of the Backup window; the API writes the line itself
					SecurityLogs.MakeLogEntry(EnumPermType.Backup,0,$"TaskHists on/before {date} deleted.");
				}
			}) { User=TrialUser.Administrator },
			#endregion Tasks in the lists

			#region Old rows
			new TrialAction("An old task list is moved",ArrangeOldList,x => MoveList(x,x.Keys["list"],x.Keys["tasklist"],x.Keys["second"])) {
				KindsOf="tasklist",RowsLeftOut={ { 7002105,"it is archived, so that no tab shows it" } },
			},
			new TrialAction("A task list with an old one below it is moved",ArrangeOldList,x => MoveList(x,x.Keys["upper"],x.Keys["list"],x.Keys["second"])) { KindsOf="tasklist" },
			new TrialAction("An old task list is renamed",Start,x => {
				CountBackgroundSaves();
				TaskList taskList=TaskLists.GetOne(x.Keys["tasklist"]);
				x.Windows[nameof(FormTaskListEdit)]=form => {
					Type(form,"textDescript","Changed: "+x.Kind);
					Save(form);
				};
				using FormTaskListEdit formTaskListEdit=new FormTaskListEdit(taskList);
				x.Say("Closed with",formTaskListEdit.ShowDialog());
				if(!TaskCalls.IsOn()) {
					Signalods.SetInvalid(InvalidType.TaskList,KeyType.Undefined,taskList.Parent);
				}
			}) { KindsOf="tasklist" },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two move two lists, each into the other",x => {
				ArrangeLists(x);
				x.Keys["third"]=AddList("Laboratory",0);
			},x => MoveAtOnce(x,"second","third"),x => MoveAtOnce(x,"third","second"),x => {
				List<TaskList> listTaskLists=new[] { "second","third" }.Select(y => TaskLists.GetOne(x.Keys[y])).ToList();
				x.Say("Lists at the top",listTaskLists.Count(y => y.Parent==0));
				x.Say("Lists in a circle",listTaskLists.All(y => listTaskLists.Any(z => z.TaskListNum==y.Parent)));
			}),
		};

		#region Rows
		private static void ArrangeOldList(TrialContext trialContext) {
			ArrangeLists(trialContext);
			DataCore.NonQ("UPDATE tasklist SET Parent="+POut.Long(trialContext.Keys["list"])+" WHERE TaskListNum="+POut.Long(trialContext.Keys["tasklist"]));
		}

		///<summary>Another list below the lower one, to which somebody is subscribed; both are somebody's inbox.</summary>
		private static void ArrangeArchive(TrialContext trialContext) {
			ArrangeTask(trialContext);
			trialContext.Keys["lower"]=AddList("Calls of Friday",trialContext.Keys["list"]);
			Subscribe(trialContext.Keys["other user"],trialContext.Keys["lower"]);
			SetInbox(trialContext.Keys["other user"],trialContext.Keys["lower"]);
		}

		///<summary>A list that is made again for each day, week or month, with its task.</summary>
		private static void ArrangeRepeating(TrialContext trialContext,TaskDateType taskDateType) {
			Start(trialContext);
			PrefT.UpdateBool(PrefName.TasksUseRepeating,true);
			trialContext.Keys["list"]=TaskListT.CreateTaskList("Before the first patient",isRepeating:true,dateType:taskDateType,globalTaskFilterType:EnumTaskFilterType.Default).TaskListNum;
			trialContext.Keys["task"]=TaskT.CreateTask(taskListNum:trialContext.Keys["list"],descript:"Fill the water bottles",isRepeating:true,userNum:Security.CurUser.UserNum,
				dateTimeEntry:DateTime.Today.AddDays(-40).AddHours(9),priorityDefNum:GetPriorities().First().DefNum).TaskNum;
			trialContext.Keys["alone"]=TaskT.CreateTask(descript:"Read the messages",isRepeating:true,dateType:taskDateType,userNum:Security.CurUser.UserNum,
				dateTimeEntry:DateTime.Today.AddDays(-40).AddHours(9),priorityDefNum:GetPriorities().First().DefNum).TaskNum;
		}

		///<summary>A task of the other user in a list this one reads, not read yet; each has their own marks.</summary>
		private static void ArrangeUnread(TrialContext trialContext) {
			ArrangeLists(trialContext);
			PrefT.UpdateBool(PrefName.TasksNewTrackedByUser,true);
			Subscribe(Security.CurUser.UserNum,trialContext.Keys["upper"]);
			trialContext.Keys["task"]=AddTask(trialContext.Keys["list"],userNum:trialContext.Keys["other user"]);
			TaskUnreads.AddUnreads(GetTask(trialContext),trialContext.Keys["other user"]);
		}

		private static void ArrangeReminderOfUser(TrialContext trialContext) {
			TaskT.CreateTask(taskListNum:trialContext.Keys["list"],descript:"Order gloves",dateTimeEntry:DateTime.Today.AddDays(-1).AddHours(9),userNum:Security.CurUser.UserNum,
				priorityDefNum:GetPriorities().Last().DefNum,reminderGroupId:"TRIALREMINDER3",reminderType:TaskReminderType.Daily,reminderFrequency:1);
		}

		private static void ArrangePredetermination(TrialContext trialContext) {
			ArrangeLists(trialContext);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ChangeAsOther(TrialContext trialContext) {
			Task task=GetTask(trialContext);
			Task taskOld=task.Copy();
			task.Descript="Called, call again on Monday";
			Tasks.Update(task,taskOld);
		}
		#endregion Rows

		#region Clicks
		private static void AddListIn(TrialContext trialContext,long taskListNum) {
			trialContext.Windows[nameof(FormTaskListEdit)]=form => {
				Type(form,"textDescript","Orders");
				Save(form);
			};
			InLists(trialContext,UserControlTasksTab.Main,taskListNum,lists => Press(lists,"AddList_Clicked"));
		}

		///<summary>A right-click on a list, in the list above it ("" for the top).</summary>
		private static void OnList(TrialContext trialContext,string nameUpper,string name,string menuItem) {
			InLists(trialContext,UserControlTasksTab.Main,nameUpper=="" ? 0 : trialContext.Keys[nameUpper],lists => {
				SelectList(lists,trialContext.Keys[name]);
				Click(lists,menuItem);
			});
		}

		///<summary>A right-click on the task, in its list.</summary>
		private static void OnTask(TrialContext trialContext,string menuItem) {
			InLists(trialContext,UserControlTasksTab.Main,trialContext.Keys["list"],lists => {
				SelectTask(lists,trialContext.Keys["task"]);
				Click(lists,menuItem);
			});
		}

		private static void MoveList(TrialContext trialContext,long taskListNumUpper,long taskListNum,long taskListNumTo) {
			InLists(trialContext,UserControlTasksTab.Main,taskListNumUpper,lists => {
				SelectList(lists,taskListNum);
				Click(lists,"menuItemCut");
				GoTo(lists,UserControlTasksTab.Main,taskListNumTo);
				Click(lists,"menuItemPaste");
			});
		}

		///<summary>What each of the two sees depends on who was first: said is only what SayAfter reads.</summary>
		private static void MoveAtOnce(TrialContext trialContext,string name,string nameTo) {
			TaskList taskList=TaskLists.GetOne(trialContext.Keys[name]);
			if(taskList.Parent==0 && TaskLists.GetOne(trialContext.Keys[nameTo]).Parent==0) {//else the other was first, and the list is not where this one saw it
				MoveList(trialContext,0,trialContext.Keys[name],trialContext.Keys[nameTo]);
			}
			trialContext.Said.Clear();
		}

		private static void Paste(TrialContext trialContext,string menuItem) {
			InLists(trialContext,UserControlTasksTab.Main,trialContext.Keys["list"],lists => {
				SelectTask(lists,trialContext.Keys["task"]);
				Click(lists,menuItem);
				GoTo(lists,UserControlTasksTab.Main,trialContext.Keys["second"]);
				Click(lists,"menuItemPaste");
			});
		}
		#endregion Clicks
	}
}
