// Tasks and commlogs (docs/specs/api-tasks-commlog.md; port note MA-ROUTE-TASKS). Here a task in its own window: its texts, its reminder, its notes and attachments. The task lists,
// the commlogs, and the alerts and messages are beside this file (TasksCommlog*Actions.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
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
	public static class TasksCommlogActions {
		public static readonly TrialAction[] Actions=new[] {
			#region A new task
			new TrialAction("A task is added to a list",ArrangeLists,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				Press(lists,"AddTask",false);
				InWindow<FormTaskEdit>(x,form => {
					Type(form,"textDescript","Ask for the new insurance card");
					Get<System.Windows.Forms.ComboBox>(form,"comboTaskPriorities").SelectedIndex=GetPriorities().Count-1;
					Save(form);
				});
			})),
			new TrialAction("A new task is given up",ArrangeLists,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				Press(lists,"AddTask",false);
				InWindow<FormTaskEdit>(x,form => Type(form,"textDescript","Ask for the new insurance card"));
			})),
			new TrialAction("A new task is saved without a text",ArrangeLists,x => InLists(x,UserControlTasksTab.Main,x.Keys["list"],lists => {
				Press(lists,"AddTask",false);
				InWindow<FormTaskEdit>(x,form => Save(form));
			})),
			new TrialAction("A task about a patient is written, with a note and an attachment",ArrangePatient,x => EditNewTask(x,task => StartForPatient(x,task),form => {
				Type(form,"textDescript","Send the report to the physician");
				AddNote(x,form,"The fax number is in the chart");
				AddAttachment(x,form);
				Save(form);
			})),
			new TrialAction("A task about an appointment is written",x => {
				ArrangePatient(x);
				ArrangeAppointment(x);
			},x => EditNewTask(x,task => {
				task.TaskListNum=x.Keys["list"];
				task.ObjectType=TaskObjectType.Appointment;
				task.KeyNum=x.Keys["appointment"];
			},form => {
				Type(form,"textDescript","Confirm the interpreter");
				Save(form);
			})),
			new TrialAction("A new task with a note is sent to two lists",ArrangePatient,x => EditNewTask(x,task => StartForPatient(x,task),form => {
				Type(form,"textDescript","The schedule changes next week");
				AddNote(x,form,"Tell the patients of Friday");
				SendTo(x,form,x.Keys["list"],x.Keys["second"]);
			})),
			new TrialAction("A weekly reminder is written",ArrangeLists,x => EditNewTask(x,task => task.TaskListNum=x.Keys["list"],form => {
				Type(form,"textDescript","Test the sterilizer");
				SetReminder(form,TaskReminderType.Weekly,"1");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkReminderRepeatMonday").Checked=true;
				Get<OpenPmsDental.UI.CheckBox>(form,"checkReminderRepeatThursday").Checked=true;
				Save(form);
			})),
			new TrialAction("A reminder for one day is written",ArrangeLists,x => EditNewTask(x,task => task.TaskListNum=x.Keys["list"],form => {
				Type(form,"textDescript","Call the laboratory");
				SetReminder(form,TaskReminderType.Once,"1");
				Get<DateTimePicker>(form,"datePickerReminder").Value=DateTime.Today.AddDays(12);
				Get<DateTimePicker>(form,"timePickerReminder").Value=DateTime.Today.AddHours(8);
				Save(form);
			})),
			#endregion A new task

			#region Changes
			new TrialAction("The text of a task is changed",x => {
				ArrangeTask(x);
				x.Kept["task"]=GetTask(x);
			},x => EditTask(x,GetTask(x),form => {
				Type(form,"textDescript","Call about the crown and the bridge");
				Type(form,"textDescriptOverride","Crown and bridge");
				Save(form);
			})) { ChangeBack=PutTaskBack },
			new TrialAction("A task is opened, and closed as it was",ArrangeTask,x => EditTask(x,GetTask(x),form => Save(form))) { ChangesNothing="nothing was changed in the window" },
			new TrialAction("A task gets another priority in its window",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				Get<System.Windows.Forms.ComboBox>(form,"comboTaskPriorities").SelectedIndex=GetPriorities().Count-1;
				Save(form);
			})),
			new TrialAction("A task is read, and no longer new",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				Check(form,"checkNew",false);
				Save(form);
			})),
			new TrialAction("A task is done",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				Check(form,"checkDone",true);
				Save(form);
			})),
			new TrialAction("The time a task was finished is typed",ArrangeDoneTask,x => EditTask(x,GetTask(x),form => {
				Type(form,"textDateTimeFinished",DateTime.Today.AddDays(-1).AddHours(17).ToString());
				Save(form);
			})),
			new TrialAction("A done task is opened again",ArrangeDoneTask,x => EditTask(x,GetTask(x),form => {
				Check(form,"checkDone",false);
				Save(form);
			})),
			new TrialAction("A task becomes a monthly reminder",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				SetReminder(form,TaskReminderType.Monthly,"2");
				Save(form);
			})),
			new TrialAction("A reminder is a task again",ArrangeReminder,x => EditTask(x,GetTask(x),form => {
				SetReminder(form,TaskReminderType.NoReminder,"1");
				Save(form);
			})),
			new TrialAction("A task gets another author",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				form.TaskCur.UserNum=x.Keys["other user"];//as after the sign-in that Change User asks for, whose passwords no action knows
				Save(form);
			})),
			new TrialAction("The patient is taken off a task",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				Get<OpenPmsDental.UI.ListBox>(form,"listObjectType").SetSelectedEnum(TaskObjectType.None);
				Press(form,"listObjectType_MouseDown",form,new MouseEventArgs(MouseButtons.Left,1,5,5,0));
				Save(form);
			})),
			new TrialAction("A task on an appointment that is gone is changed",x => {
				ArrangePatient(x);
				ArrangeAppointment(x);
				x.Keys["task"]=TaskT.CreateTask(taskListNum:x.Keys["list"],keyNum:x.Keys["appointment"],descript:"Confirm the interpreter",objectType:TaskObjectType.Appointment,
					dateTimeEntry:DateTime.Today.AddDays(-2).AddHours(9),userNum:Security.CurUser.UserNum,priorityDefNum:GetPriorities().First().DefNum).TaskNum;
				DataCore.NonQ("DELETE FROM appointment WHERE AptNum="+POut.Long(x.Keys["appointment"]));
				x.Kept["task"]=GetTask(x);
			},x => EditTask(x,GetTask(x),form => {
				Type(form,"textDescript","The interpreter is not needed any more");
				Save(form);
			})) { ChangeBack=PutTaskBack },
			new TrialAction("A task is sent to another list",ArrangeTask,x => EditTask(x,GetTask(x),form => SendTo(x,form,x.Keys["second"]))),
			new TrialAction("A done task is sent to another list",ArrangeDoneTask,x => EditTask(x,GetTask(x),form => SendTo(x,form,x.Keys["second"]))),
			new TrialAction("A task is answered",x => {
				ArrangeLists(x);
				x.Keys["inbox"]=AddList("Inbox of the other user",0);
				SetInbox(x.Keys["other user"],x.Keys["inbox"]);
				x.Keys["task"]=AddTask(x.Keys["list"],descript:"Which day is free?",userNum:x.Keys["other user"]);
			},x => EditTask(x,GetTask(x),form => {
				Press(form,"butReply_Click");
				TypeNote(x,"Thursday at ten");
			})),
			new TrialAction("A task is copied to the clipboard",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				Press(form,"butCopy_Click");
				Save(form);
			})),
			new TrialAction("A task is deleted in its window",ArrangeNote,x => EditTask(x,GetTask(x),form => Press(form,"butDelete_Click"))),
			new TrialAction("A task somebody else changed meanwhile is saved",ArrangeTask,x => {
				FormTaskEdit formTaskEdit=(FormTaskEdit)x.Kept["window"];
				InWindow(x,formTaskEdit,form => {
					Type(form,"textDescript","Call about the bridge");
					Save(form);
				});
			}) {
				ChangesNothing="the window refuses: somebody else changed the task",
				Read=x => {
					FormTaskEdit formTaskEdit=new FormTaskEdit(GetTask(x));
					formTaskEdit.Show();
					Settle();
					x.Kept["window"]=formTaskEdit;
				},
				Between=x => {
					Task task=GetTask(x);
					Task taskOld=task.Copy();
					task.Descript="Called, call again on Monday";
					Tasks.Update(task,taskOld);
				},
			},
			#endregion Changes

			#region Notes
			new TrialAction("A note is added to a task",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				AddNote(x,form,"Called, no answer");
				Save(form);
			})),
			new TrialAction("A note is added, and the task's window closed with its X",ArrangeTask,x => EditTask(x,GetTask(x),form => AddNote(x,form,"Called, no answer"))),
			new TrialAction("A note is added to a done task, and its window closed with its X",ArrangeDoneTask,x => EditTask(x,GetTask(x),form => AddNote(x,form,"The patient called back"))),
			new TrialAction("A note of a task is changed",ArrangeNote,x => EditTask(x,GetTask(x),form => {
				OpenNote(form,x.Keys["note"]);
				TypeNote(x,"No answer at noon, nor at four");
			})) { OpenToAnybody=new[] { "updateTask" } },//the task itself is as it was: its history gets a line
			new TrialAction("A note of a task is deleted",ArrangeNote,x => EditTask(x,GetTask(x),form => {
				OpenNote(form,x.Keys["note"]);
				InWindow<FormTaskNoteEdit>(x,formNote => Press(formNote,"butDelete_Click"));
			})) { User=TrialUser.Administrator,OpenToAnybody=new[] { "updateTask" } },
			new TrialAction("A note somebody else changed meanwhile is saved",ArrangeNote,x => InWindow(x,(FormTaskEdit)x.Kept["window"],form => TypeNote(x,"No answer at noon, nor at four"))) {
				Read=x => {
					FormTaskEdit formTaskEdit=new FormTaskEdit(GetTask(x));
					formTaskEdit.Show();
					Settle();
					OpenNote(formTaskEdit,x.Keys["note"]);
					x.Kept["window"]=formTaskEdit;
				},
				Between=x => {
					TaskNote taskNote=OpenPmsDentalBusiness.Crud.TaskNoteCrud.SelectOne(x.Keys["note"]);
					taskNote.Note="No answer at one";
					TaskNotes.Update(taskNote);
				},
			},
			new TrialAction("A returned call is noted",ArrangeTask,x => EditTask(x,GetTask(x),form => {
				//Send to Me and Go To asks the main window for the patient first, which no side of the trial has: this is what comes after that.
				form.AddNoteToTaskAndEdit("Returned call. ",isReturnedCall:true);
				if(!TaskCalls.IsOn()) {
					Tasks.TaskEditCreateLog(EnumPermType.TaskNoteEdit,"Automatically added task note: Returned Call",Tasks.GetOne(form.TaskCur.TaskNum));
				}
				TypeNote(x,"Returned call. The patient comes on Thursday.");
			})),
			#endregion Notes

			#region Attachments
			new TrialAction("A text is attached to a task",ArrangeTask,x => EditTask(x,GetTask(x),form => AddAttachment(x,form))),
			new TrialAction("The attachment of a task is changed",ArrangeAttachment,x => InAttachment(x,formAttachment => {
				Type(formAttachment,"textValue","Pages 1 to 4");
				Save(formAttachment);
			})),
			new TrialAction("The attachment of a task is deleted",ArrangeAttachment,x => InAttachment(x,formAttachment => Press(formAttachment,"butDelete_Click"))),
			new TrialAction("An attached document gets another description",ArrangeDocument,x => InAttachment(x,formAttachment => {
				Type(formAttachment,"textDescription","Letter of the physician");
				Save(formAttachment);
			})),
			new TrialAction("A task with an attached document is deleted",ArrangeDocument,x => EditTask(x,GetTask(x),form => Press(form,"butDelete_Click"))),
			#endregion Attachments

			#region Old rows
			new TrialAction("The text of an old task is changed",Start,x => EditTask(x,GetTask(x),form => {
				Type(form,"textDescript","Changed: "+x.Kind);
				Save(form);
			})) { KindsOf="task" },
			new TrialAction("An old task is done",Start,x => {
				Task task=GetTask(x);
				try {//as Done in a task list
					Tasks.MarkDoneAndSignal(task);
				}
				catch(Exception ex) {
					x.Say("Message [OK]",ex.Message);
				}
				x.Say("Status",Tasks.GetOne(task.TaskNum).TaskStatus);
			}) { KindsOf="task" },
			new TrialAction("An old note of a task is changed",Start,x => {
				TaskNote taskNote=OpenPmsDentalBusiness.Crud.TaskNoteCrud.SelectOne(x.Keys["tasknote"]);
				EditTask(x,Tasks.GetOne(taskNote.TaskNum),form => {
					OpenNote(form,taskNote.TaskNoteNum);
					TypeNote(x,"Changed: "+x.Kind);
				});
			}) { KindsOf="tasknote",RowsLeftOut={ { 7002101,"its task is gone, so that no window shows it" } } },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two are done with one reminder",ArrangeReminder,Finish,Finish,x => {
				x.Say("Status",GetTask(x).TaskStatus);
				x.Say("Reminders of the chain",DataCore.GetScalar("SELECT COUNT(*) FROM task WHERE ReminderGroupId='TRIALREMINDER1'"));
			}),
			new TrialRace("Two add a note to one task",ArrangeTask,x => AddNoteAtOnce(x,"Called at nine"),x => AddNoteAtOnce(x,"Called at ten"),
				x => x.Say("Notes",string.Join("; ",TaskNotes.GetForTask(x.Keys["task"]).Select(y => y.Note).OrderBy(y => y,StringComparer.Ordinal)))),
		};

		#region Rows
		///<summary>The same text once more changes nothing, so that nobody has to refuse it.</summary>
		private static void PutTaskBack(TrialContext trialContext) {
			OpenPmsDentalBusiness.Crud.TaskCrud.Update((Task)trialContext.Kept["task"]);
		}

		private static void ArrangePatient(TrialContext trialContext) {
			ArrangeLists(trialContext);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeAppointment(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(35).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,
				clinicNum:Rows.CLINIC).AptNum;
		}

		private static void ArrangeAttachment(TrialContext trialContext) {
			ArrangeTask(trialContext);
			trialContext.Keys["attachment"]=TaskAttachments.Insert(new TaskAttachment { TaskNum=trialContext.Keys["task"],Description="Report",TextValue="Pages 1 to 3" });
		}

		private static void ArrangeDocument(TrialContext trialContext) {
			ArrangeTask(trialContext);
			trialContext.Keys["document"]=DocumentT.CreateDocument(Patients.GetPat(trialContext.Keys["patient"]),"Letter",DateTime.Today.AddDays(-3),PrefC.GetLong(PrefName.TaskAttachmentCategory),
				"Letter.txt").DocNum;
			trialContext.Keys["attachment"]=TaskAttachments.Insert(new TaskAttachment { TaskNum=trialContext.Keys["task"],DocNum=trialContext.Keys["document"],Description="Letter",TextValue="" });
		}
		#endregion Rows

		#region Clicks
		private static void StartForPatient(TrialContext trialContext,Task task) {
			task.TaskListNum=trialContext.Keys["list"];
			task.ObjectType=TaskObjectType.Patient;
			task.KeyNum=trialContext.Keys["patient"];
		}

		private static void SetReminder(FormTaskEdit formTaskEdit,TaskReminderType taskReminderType,string frequency) {
			System.Windows.Forms.ComboBox comboBox=Get<System.Windows.Forms.ComboBox>(formTaskEdit,"comboReminderRepeat");
			comboBox.SelectedIndex=comboBox.Items.IndexOf(taskReminderType.ToString());
			Type(formTaskEdit,"textReminderRepeatFrequency",frequency);
		}

		private static void AddAttachment(TrialContext trialContext,FormTaskEdit formTaskEdit) {
			Press(formTaskEdit,"butAttachmnents_Click");
			InWindow<FormTaskAttachments>(trialContext,form => {
				Press(form,"butAdd_Click");
				InWindow<FormTaskAttachmentEdit>(trialContext,formAttachment => {
					Type(formAttachment,"textDescription","Report");
					Type(formAttachment,"textValue","Pages 1 to 3");
					Save(formAttachment);
				});
			});
		}

		///<summary>Edit Task, its attachments, and a double-click on the first.</summary>
		private static void InAttachment(TrialContext trialContext,Action<FormTaskAttachmentEdit> action) {
			EditTask(trialContext,GetTask(trialContext),form => {
				Press(form,"butAttachmnents_Click");
				InWindow<FormTaskAttachments>(trialContext,formAttachments => {
					Get<GridOD>(formAttachments,"gridMain").SetSelected(0,true);
					Press(formAttachments,"gridMain_CellDoubleClick",formAttachments,new ODGridClickEventArgs(0,0,MouseButtons.Left));
					InWindow(trialContext,action);
				});
			});
		}

		///<summary>What the second of two is told depends on who was first, so it is not said: only that nothing else than a refusal comes.</summary>
		private static void Finish(TrialContext trialContext) {
			Task task=GetTask(trialContext);
			if(task.TaskStatus==TaskStatusEnum.Done) {
				return;//it is gone from the list, or shown as done
			}
			try {
				Tasks.MarkDoneAndSignal(task);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException) {
				//somebody else was done with it at the same moment: the program shows the message, and the list again
			}
		}

		private static void AddNoteAtOnce(TrialContext trialContext,string note) {
			EditTask(trialContext,GetTask(trialContext),form => AddNote(trialContext,form,note));
		}
		#endregion Clicks
	}
}
