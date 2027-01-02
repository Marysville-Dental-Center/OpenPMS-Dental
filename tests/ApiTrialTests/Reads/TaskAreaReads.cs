// READS-G10: the Tasks area and what stands beside it (docs/port-notes/READS-TASKS.md): a tab or an open list, Search, the tasks of an appointment, every task list, the tasks that can pop up, the alerts,
// the unfinalized payments, and the e-mail inbox.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace ApiTrialTests.Reads {
	public static class TaskAreaReads {
		///<summary>As many as an answer has of a task.</summary>
		private const int COUNT_NOTES=20;
		private const string PREFIX=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Tasks, a tab or a list") { Operations=new[] { ApiOperations.GetTaskView },Cases=x => GetViews(x).Select(y => new ReadCase(y.name,() => ReadView(y.question),() => AskView(y.question)) {
				Rules=new ReadRules { Keys={ [PREFIX+"Lists"]="TaskListNum",[PREFIX+"Tasks"]="TaskNum",[PREFIX+"Notes"]="TaskNoteNum",[PREFIX+"Attachments"]="TaskAttachmentNum" },
					TablesWithoutOrder=new[] { PREFIX+"Attachments" } } }) };
			//Not for a user who is limited to clinics: the API doesn't tell of others' tasks, and refuses to delete the list then (READS-TASKS.md, 6.4)
			yield return new ReadTrial("Tasks, what is in a list before it is deleted") { Operations=new[] { ApiOperations.GetTaskView },Cases=x => x.User.ClinicIsRestricted ? Array.Empty<ReadCase>()
				: x.GetNums("SELECT TaskListNum FROM tasklist ORDER BY (SELECT COUNT(*) FROM task WHERE task.TaskListNum=tasklist.TaskListNum) DESC,TaskListNum LIMIT 5").Select(taskListNum =>
					new ReadCase("TaskListNum "+taskListNum,() => ShowContents(TaskClickReads.GetContents(taskListNum))) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="Kind,Num" },TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			//Not for a user who is limited to clinics: the API doesn't tell of others' patients
			yield return new ReadTrial("Tasks.GetOne") { Operations=new[] { ApiOperations.GetTaskEdit },Cases=x => MakeByNumber(x,"task","TaskNum",Tasks.GetOne) };
			yield return new ReadTrial("A task's notes and attachments, and whether it is new or gone") { Operations=new[] { ApiOperations.GetTaskEdit },
				Covers=new[] { "TaskNotes.GetForTask","TaskAttachments.GetManyByTaskNum","TaskUnreads.IsUnread","Tasks.IsTaskDeleted" },Cases=x => GetTaskNums(x).SelectMany(taskNum => new[] {
					new ReadCase("notes, TaskNum "+taskNum,() => TaskNotes.GetForTask(taskNum)) { Rules=new ReadRules { OrderColumns={ [ReadResult.NAME]="DateTimeNote" } } },
					new ReadCase("attachments, TaskNum "+taskNum,() => TaskAttachments.GetManyByTaskNum(taskNum)) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } },
					new ReadCase("new, TaskNum "+taskNum,() => TaskUnreads.IsUnread(x.User.UserNum,new Task { TaskNum=taskNum }).ToString()),
					new ReadCase("gone, TaskNum "+taskNum,() => Tasks.IsTaskDeleted(taskNum).ToString()) }) };
			yield return new ReadTrial("Commlogs.GetOne") { Operations=new[] { OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<Commlog>().Get! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.AppointmentsModule,EnumPermType.TPModule,EnumPermType.ReferralEdit,EnumPermType.ImagingModule,EnumPermType.ManageModule },
				Cases=x => MakeByNumber(x,"commlog","CommlogNum",Commlogs.GetOne) };
			//The main window's alerts, and the windows of payments
			yield return new ReadTrial("Payments.GetPayment") { Operations=new[] { OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<OpenPmsDentalBusiness.Payment>().Get! },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => MakeByNumber(x,"payment","PayNum",Payments.GetPayment) };
			yield return new ReadTrial("Deposits.GetOne") { Operations=new[] { OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<OpenPmsDentalBusiness.Deposit>().Get! },Rights=new[] { EnumPermType.DepositSlips },
				Cases=x => MakeByNumber(x,"deposit","DepositNum",Deposits.GetOne) };
			yield return new ReadTrial("Tasks, the messages of the lights") { Operations=new[] { OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<SigMessage>().List! },Cases=x => new[] { new ReadCase("not acknowledged",() => SigMessages.RefreshCurrentButState()),
				new ReadCase("since yesterday",() => SigMessages.GetSigMessagesSinceDateTime(DateTime.Today.AddDays(-1))),
				new ReadCase("some",() => SigMessages.GetSigMessages(x.GetNums("SELECT SigMessageNum FROM sigmessage ORDER BY SigMessageNum LIMIT 3"))) } };
			yield return new ReadTrial("Tasks, Search") { Operations=new[] { ApiOperations.SearchTasks },Cases=x => GetSearches(x).Select(y => new ReadCase(y.name,() => ReadSearch(y.make()),() => AskSearch(y.make())) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="TaskNum" } } }) };
			yield return new ReadTrial("Tasks of an appointment") { Operations=new[] { ApiOperations.GetTaskView },Cases=x => x.GetNums("SELECT KeyNum FROM task WHERE ObjectType=2 AND KeyNum>0 GROUP BY KeyNum "
					+"ORDER BY COUNT(*) DESC,KeyNum LIMIT 3").Select(aptNum => new ReadCase("AptNum "+aptNum,() => ReadAppointment(aptNum),() => AskAppointment(aptNum)) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="TaskNum" } } }) };
			yield return new ReadTrial("Tasks, every list") { Operations=new[] { ApiOperations.GetTaskListTree },Cases=x => new[] { new ReadCase("all",() => ShowLists(TaskLists.GetForDateType(TaskDateType.None,false)),
				() => ShowLists(Wait(TaskSideReads.ReadTreeAsync(CancellationToken.None)).GetActive(y => y.DateType==TaskDateType.None))) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="TaskListNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } } } };//the window puts them in the order of its tree
			yield return new ReadTrial("Tasks that the user follows") { Operations=new[] { ApiOperations.GetMyTasks },Cases=x => x.GetClinicNums().Take(3).Select(clinicNum => new ReadCase("ClinicNum "+clinicNum,
				() => ShowFollowed(Tasks.GetNewTasksThisUser(x.User.UserNum,clinicNum),x.User)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="TaskNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			yield return new ReadTrial("Alerts of the user") { Operations=new[] { ApiOperations.GetMyAlertItems },Cases=x => x.GetClinicNums().Take(4).Select(clinicNum => new ReadCase("ClinicNum "+clinicNum,
				() => ShowAlerts(ReadAlerts(x.User.UserNum,clinicNum)),() => ShowAlerts(MyAlertReads.Read(AppointmentCalls.Send<JsonObject>(MyAlertReads.ToCall(clinicNum)).Value!,x.User.UserNum))) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="AlertItemNum" } } }) };
			yield return new ReadTrial("Unfinalized insurance payments, how many") { Operations=new[] { ApiOperations.CountUnfinalizedInsPayments },Rights=new[] { EnumPermType.Reports },
				//The menu asks only for a user who may open that report
				Cases=x => GroupPermissions.HasReportPermission(DisplayReports.ReportNames.UnfinalizedInsPay,x.User) ? new[] { new ReadCase("all",() => CountUnfinalized(x.User),
					() => Wait(MyAlertReads.CountUnfinalizedAsync(CancellationToken.None))) } : Array.Empty<ReadCase>() };
			yield return new ReadTrial("Email Inbox, a box") { Operations=new[] { ApiOperations.SearchEmailMessages },Cases=x => GetBoxes(x).Select(y => new ReadCase(y.name,
				() => ReadBox(y.emailAddress,y.isSent,y.withHidden),() => AskBox(y.emailAddress,y.isSent,y.withHidden)) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="EmailMessageNum" },OrderColumns={ [ReadResult.NAME]="MsgDateTime" } } }) };
			yield return new ReadTrial("E-mail, one message") { Covers=new[] { "EmailMessages.GetOne" },Operations=new[] { ApiOperations.GetEmailMessage,ApiOperations.ListEmailAttaches },Rights=new[] { EnumPermType.EmailSend,EnumPermType.ChartModule },
				Cases=x => GetMessageNums(x).SelectMany(y => new[] {
					new ReadCase("EmailMessageNum "+y,() => ShowMessage(EmailMessages.GetOne(y))),
					new ReadCase("EmailMessageNum "+y+", attachments",() => EmailMessages.GetOne(y).Attachments) { Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } } }) };
			yield return new ReadTrial("E-mail, a template's attachments") { Covers=new[] { "EmailAttaches.GetForTemplate" },Operations=new[] { ApiOperations.ListEmailAttaches },Rights=new[] { EnumPermType.EmailSend,EnumPermType.ChartModule },
				Cases=x => EmailTemplates.GetDeepCopy().Take(HasRightToRead() ? 12 : 0).Select(y => new ReadCase("EmailTemplateNum "+y.EmailTemplateNum,() => EmailAttaches.GetForTemplate(y.EmailTemplateNum)) {
					Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
		}

		private static bool HasRightToRead() => Security.IsAuthorized(EnumPermType.EmailSend,true) || Security.IsAuthorized(EnumPermType.ChartModule,true);

		///<summary>The last ones. Whoever has no right reads the messages of the mailboxes that the inbox offers him all the same: here only the others are asked for, which are refused.</summary>
		private static List<long> GetMessageNums(ReadData readData) {
			List<long> listMessageNums=readData.GetNums("SELECT EmailMessageNum FROM emailmessage ORDER BY EmailMessageNum DESC LIMIT 12");
			if(HasRightToRead()) {
				return listMessageNums;
			}
			List<string> listAddresses=GetAddresses(readData).SelectMany(x => new[] { x.EmailUsername,x.SenderAddress }).Where(x => !string.IsNullOrEmpty(x)).ToList();
			return listMessageNums.Where(x => {
				EmailMessage emailMessage=EmailMessages.GetOne(x);
				string text=emailMessage.RecipientAddress+" "+emailMessage.FromAddress+" "+emailMessage.ToAddress;
				return !listAddresses.Any(y => text.Contains(y,StringComparison.OrdinalIgnoreCase));
			}).ToList();
		}

		///<summary>Those with the most notes, some with attachments, some that are new to the user, the last ones, and one that is not there. None for a user who is limited to clinics, as for Tasks.GetOne.</summary>
		private static List<long> GetTaskNums(ReadData readData) {
			if(readData.User.ClinicIsRestricted) {
				return new List<long>();
			}
			return new[] { "SELECT TaskNum FROM tasknote GROUP BY TaskNum ORDER BY COUNT(*) DESC,TaskNum LIMIT 3","SELECT DISTINCT TaskNum FROM taskattachment ORDER BY TaskNum DESC LIMIT 3",
				"SELECT DISTINCT TaskNum FROM taskunread WHERE UserNum="+readData.User.UserNum+" ORDER BY TaskNum DESC LIMIT 3","SELECT TaskNum FROM task ORDER BY TaskNum DESC LIMIT 2" }
				.SelectMany(x => readData.GetNums(x)).Intersect(readData.GetNums("SELECT TaskNum FROM task")).Append(999999999).ToList();
		}

		///<summary>The first and the last ones, and one that is not there: every column.</summary>
		private static IEnumerable<ReadCase> MakeByNumber<T>(ReadData readData,string tableName,string columnName,Func<long,T?> funcRead) where T:TableBase {
			if(readData.User.ClinicIsRestricted) {
				return Array.Empty<ReadCase>();
			}
			//A task has no plain operation of its own (getTaskEdit), so there is no description of its row: all of its columns
			string[] arrayColumns=ApiRowTables.All.Any(x => x.TypeRow==typeof(T)) ? Array.Empty<string>() : ApiRowTable.GetDbFields(typeof(T)).Select(x => x.Name).Where(x => x!=nameof(Task.TriagePosition)).ToArray();//a vendor's own office alone has places in a queue
			return new[] { "","DESC" }.SelectMany(x => readData.GetNums("SELECT "+columnName+" FROM "+tableName+" ORDER BY "+columnName+" "+x+" LIMIT 5")).Append(999999999).Distinct()
				.Select(x => new ReadCase(columnName+" "+x,() => FamilyReads.MakeRows(tableName,new[] { funcRead(x) },arrayColumns)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]=columnName } } });
		}

		///<summary>These methods have no other way, and no window waits here.</summary>
		private static T Wait<T>(System.Threading.Tasks.Task<T> task) {
			return System.Threading.Tasks.Task.Run(() => task).GetAwaiter().GetResult();
		}

		///<summary>What the message counts.</summary>
		private static DataTable ShowContents(TaskListContents taskListContents) {
			DataTable table=MakeTable("Contents","Kind","Num","ReminderGroupId");
			taskListContents.ListTasks.ForEach(x => table.Rows.Add("Task",x.TaskNum,x.ReminderGroupId));
			taskListContents.ListTaskLists.ForEach(x => table.Rows.Add("List",x.TaskListNum,""));
			return table;
		}

		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(string)));
			return table;
		}

		private static string ToText(DateTime dateTime) {
			return dateTime.Year<1880 ? "" : dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
		}

		#region A tab or a list
		private static IEnumerable<(string name,TaskViewQuestion question)> GetViews(ReadData readData) {
			long clinicNum=PrefC.HasClinicsEnabled ? Clinics.ClinicNum : 0;
			TaskViewQuestion Make(TaskViewTab taskViewTab) => new TaskViewQuestion { Tab=taskViewTab,ClinicNum=clinicNum,SortByAppointment=PrefC.GetBool(PrefName.TaskSortApptDateTime),Limit=TaskViewQuestion.LimitMax };
			foreach(TaskViewTab taskViewTab in new[] { TaskViewTab.User,TaskViewTab.New,TaskViewTab.Open,TaskViewTab.Main,TaskViewTab.Reminders }) {
				yield return ("the tab "+taskViewTab,Make(taskViewTab));
			}
			TaskViewQuestion taskViewQuestion=Make(TaskViewTab.Main);
			taskViewQuestion.FinishedSince=new DateTime(1900,1,1);
			yield return ("the tab Main with finished tasks",taskViewQuestion);
			foreach(long patNum in readData.GetNums("SELECT KeyNum FROM task WHERE ObjectType=1 AND KeyNum>0 GROUP BY KeyNum ORDER BY COUNT(*) DESC,KeyNum LIMIT 2")) {
				taskViewQuestion=Make(TaskViewTab.Patient);
				taskViewQuestion.PatNum=patNum;
				yield return ("the tab Patient, PatNum "+patNum,taskViewQuestion);
			}
			//The fullest lists that are not dated, and those with lists below them
			foreach(long taskListNum in readData.GetNums("SELECT task.TaskListNum FROM task INNER JOIN tasklist ON tasklist.TaskListNum=task.TaskListNum WHERE tasklist.DateType=0 AND tasklist.IsRepeating=0 "
					+"GROUP BY task.TaskListNum ORDER BY COUNT(*) DESC,task.TaskListNum LIMIT 3")
				.Concat(readData.GetNums("SELECT Parent FROM tasklist WHERE Parent>0 AND DateType=0 GROUP BY Parent ORDER BY COUNT(*) DESC,Parent LIMIT 2")).Distinct())
			{
				foreach(bool isWithFinished in new[] { false,true }) {
					taskViewQuestion=Make(TaskViewTab.Main);
					taskViewQuestion.TaskListNum=taskListNum;
					taskViewQuestion.TopTaskListNum=taskListNum;
					taskViewQuestion.FinishedSince=isWithFinished ? new DateTime(1900,1,1) : DateTime.MinValue;
					yield return ("TaskListNum "+taskListNum+(isWithFinished ? " with finished tasks" : ""),taskViewQuestion);
				}
			}
		}

		///<summary>As UserControlTasks.RefreshMainLists without the API, with the default filter of a list and nothing chosen in the area.</summary>
		private static DataSet ReadView(TaskViewQuestion taskViewQuestion) {
			long userNum=Security.CurUser.UserNum;
			long clinicNum=Clinics.ClinicNum;
			long region=Clinics.GetClinic(clinicNum)?.Region??0;
			long taskListNum=taskViewQuestion.TaskListNum;
			bool isWithFinished=taskViewQuestion.FinishedSince.Year>1880;
			(List<long> listClinicNums,List<long> listRegions)=GetDefaultFilter(taskListNum==0 ? null : TaskLists.GetOne(taskListNum),clinicNum,region);
			TaskType taskType=taskViewQuestion.Tab==TaskViewTab.Reminders ? TaskType.Reminder : TaskType.Normal;
			List<TaskList> listTaskLists=new List<TaskList>();
			List<Task> listTasks=new List<Task>();
			if(taskListNum!=0) {
				long userNumInbox=TaskLists.GetMailboxUserNum(taskViewQuestion.TopTaskListNum);
				listTaskLists=TaskLists.RefreshChildren(taskListNum,userNum,userNumInbox,taskType,clinicNum,region);
				listTasks=Tasks.RefreshChildren(taskListNum,isWithFinished,taskViewQuestion.FinishedSince,userNum,userNumInbox,taskType,taskViewQuestion.SortByAppointment==true,listClinicNums,listRegions);
			}
			else if(taskViewQuestion.Tab==TaskViewTab.User) {
				listTaskLists=TaskLists.RefreshUserTrunk(userNum,clinicNum,region);
			}
			else if(taskViewQuestion.Tab==TaskViewTab.New) {
				listTasks=Tasks.RefreshUserNew(userNum,listClinicNums,listRegions);
			}
			else if(taskViewQuestion.Tab==TaskViewTab.Open) {
				listTasks=Tasks.RefreshOpenTickets(userNum,listClinicNums,listRegions);
			}
			else if(taskViewQuestion.Tab==TaskViewTab.Patient) {
				listTasks=Tasks.RefreshPatientTickets(taskViewQuestion.PatNum,userNum,listClinicNums,listRegions);
			}
			else {
				listTaskLists=TaskLists.RefreshMainTrunk(userNum,taskType,clinicNum,region);
				listTasks=Tasks.RefreshMainTrunk(isWithFinished,taskViewQuestion.FinishedSince,userNum,taskType,listClinicNums,listRegions);
			}
			Dictionary<long,TaskList> dictTaskLists=new Dictionary<long,TaskList>();
			listTaskLists.RemoveAll(x => x.TaskListStatus==TaskListStatusEnum.Archived || TaskLists.IsAncestorTaskListArchived(ref dictTaskLists,x));
			HashSet<long> hashSetSeen=GetSeen(listTasks);
			listTasks.RemoveAll(x => !hashSetSeen.Contains(x.TaskNum));
			List<long> listTaskNums=listTasks.Select(x => x.TaskNum).ToList();
			List<TaskNote> listTaskNotes=TaskNotes.RefreshForTasks(listTaskNums);
			Dictionary<long,string> dictAppointments=Tasks.GetApptObjDescripts(listTasks.Where(x => x.ObjectType==TaskObjectType.Appointment).Select(x => x.KeyNum).Distinct().ToList());
			return ShowView(listTaskLists,listTasks.Select(x => (x,TaskAboutText.GetBefore(x,x.PatientName,dictAppointments.GetValueOrDefault(x.KeyNum),Userods.GetName(x.UserNum)),
				listTaskNotes.Count(y => y.TaskNum==x.TaskNum))).ToList(),listTasks.SelectMany(x => listTaskNotes.Where(y => y.TaskNum==x.TaskNum).TakeLast(COUNT_NOTES)).ToList(),
				TaskAttachments.GetForTaskNums(listTaskNums),Tasks.GetCountOpenTickets(userNum),taskViewQuestion.PatNum==0 ? (int?)null : Tasks.GetCountPatientTickets(taskViewQuestion.PatNum),
				HasListColumn(taskViewQuestion));
		}

		///<summary>UserControlTasks.SetFiltersToDefault.</summary>
		private static (List<long> clinicNums,List<long> regions) GetDefaultFilter(TaskList? taskList,long clinicNum,long region) {
			List<long> listNone=new List<long> { 0 };
			if(!PrefC.HasClinicsEnabled || clinicNum==0) {
				return (listNone,listNone);
			}
			EnumTaskFilterType enumTaskFilterTypePractice=(EnumTaskFilterType)PrefC.GetInt(PrefName.TasksGlobalFilterType);
			EnumTaskFilterType enumTaskFilterType=taskList?.GlobalTaskFilterType??EnumTaskFilterType.Default;
			if(enumTaskFilterType==EnumTaskFilterType.Default) {
				enumTaskFilterType=enumTaskFilterTypePractice;
			}
			if(enumTaskFilterTypePractice==EnumTaskFilterType.Disabled) {
				enumTaskFilterType=EnumTaskFilterType.None;
			}
			return enumTaskFilterType switch {
				EnumTaskFilterType.Clinic => (new List<long> { clinicNum },listNone),
				EnumTaskFilterType.Region => (listNone,new List<long> { region }),
				_ => (listNone,listNone),
			};
		}

		///<summary>What the owner decided since (T1): a user limited to clinics sees the tasks of these and of no clinic, also in a list without a filter. The program without the API shows them all.</summary>
		private static HashSet<long> GetSeen(List<Task> listTasks) {
			HashSet<long> hashSetSeen=listTasks.Select(x => x.TaskNum).ToHashSet();
			if(!PrefC.HasClinicsEnabled || !Security.CurUser.ClinicIsRestricted || listTasks.Count==0) {
				return hashSetSeen;
			}
			HashSet<long> hashSetClinicNums=Clinics.GetForUserod(Security.CurUser).Select(x => x.ClinicNum).Append(0).ToHashSet();
			using DataTable table=new DataConnection().GetTable("SELECT task.TaskNum,COALESCE(patient.ClinicNum,appointment.ClinicNum,0) ClinicNum FROM task "
				+"LEFT JOIN patient ON task.ObjectType=1 AND patient.PatNum=task.KeyNum LEFT JOIN appointment ON task.ObjectType=2 AND appointment.AptNum=task.KeyNum "
				+"WHERE task.TaskNum IN ("+string.Join(",",hashSetSeen)+")");
			return table.Rows.Cast<DataRow>().Where(x => hashSetClinicNums.Contains(Convert.ToInt64(x["ClinicNum"],CultureInfo.InvariantCulture))).Select(x => Convert.ToInt64(x["TaskNum"],CultureInfo.InvariantCulture)).ToHashSet();
		}

		///<summary>UserControlTasks.FillGrid: only these tabs have the column with the task's list.</summary>
		private static bool HasListColumn(TaskViewQuestion taskViewQuestion) {
			return taskViewQuestion.TaskListNum==0 && (taskViewQuestion.Tab==TaskViewTab.New || taskViewQuestion.Tab==TaskViewTab.Open || taskViewQuestion.Tab==TaskViewTab.Patient);
		}

		private static DataSet AskView(TaskViewQuestion taskViewQuestion) {
			TaskViewAnswer taskViewAnswer=TaskViewAnswer.Read(AppointmentCalls.Send<JsonObject>(taskViewQuestion.ToCall()).Value!);
			return ShowView(taskViewAnswer.Lists.Select(x => x.TaskList).ToList(),taskViewAnswer.Tasks.Select(x => (x.Task,x.GetTextBefore(Userods.GetName(x.Task.UserNum)),x.NoteCount)).ToList(),
				taskViewAnswer.Tasks.SelectMany(x => x.Notes).ToList(),taskViewAnswer.Tasks.SelectMany(x => x.Attachments.Select(y => new TaskAttachment { TaskAttachmentNum=y.TaskAttachmentNum,
				TaskNum=x.Task.TaskNum,DocNum=y.DocNum,Description=y.Description })).ToList(),taskViewAnswer.CountOpen,taskViewAnswer.CountPatient,HasListColumn(taskViewQuestion));
		}

		///<summary>What the area draws.</summary>
		private static DataSet ShowView(List<TaskList> listTaskLists,List<(Task task,string before,int countNotes)> listTasks,List<TaskNote> listTaskNotes,List<TaskAttachment> listTaskAttachments,int countOpen,
			int? countPatient,bool hasListColumn)
		{
			DataSet dataSet=new DataSet();
			DataTable table=ShowLists(listTaskLists);
			table.TableName="Lists";
			dataSet.Tables.Add(table);
			table=MakeTable("Tasks","TaskNum","TaskListNum","Descript","DescriptOverride","Before","TaskStatus","IsNew","PriorityDefNum","ObjectType","KeyNum","UserNum","DateTask","DateType","DateTimeEntry",
				"DateTimeFinished","ParentDesc","NoteCount");
			foreach((Task task,string before,int countNotes) in listTasks) {
				table.Rows.Add(task.TaskNum,task.TaskListNum,task.Descript,task.DescriptOverride,before,task.TaskStatus,task.IsUnread,task.PriorityDefNum,task.ObjectType,task.KeyNum,task.UserNum,ToText(task.DateTask),task.DateType,
					ToText(task.DateTimeEntry),ToText(task.DateTimeFinished),hasListColumn ? task.ParentDesc : "",countNotes);
			}
			dataSet.Tables.Add(table);
			table=MakeTable("Notes","TaskNoteNum","TaskNum","UserNum","DateTimeNote","Note");
			listTaskNotes.ForEach(x => table.Rows.Add(x.TaskNoteNum,x.TaskNum,x.UserNum,ToText(x.DateTimeNote),x.Note));
			dataSet.Tables.Add(table);
			table=MakeTable("Attachments","TaskAttachmentNum","TaskNum","DocNum","Description");
			listTaskAttachments.ForEach(x => table.Rows.Add(x.TaskAttachmentNum,x.TaskNum,x.DocNum,x.Description));
			dataSet.Tables.Add(table);
			table=MakeTable("Counts","Open","Patient");
			table.Rows.Add(countOpen,countPatient);
			dataSet.Tables.Add(table);
			return dataSet;
		}

		private static DataTable ShowLists(List<TaskList> listTaskLists) {
			DataTable table=MakeTable("Lists","TaskListNum","Parent","Descript","ParentDesc","NewTaskCount","ObjectType","DateTL","DateType","TaskListStatus","GlobalTaskFilterType");
			listTaskLists.ForEach(x => table.Rows.Add(x.TaskListNum,x.Parent,x.Descript,x.ParentDesc??"",x.NewTaskCount,x.ObjectType,ToText(x.DateTL),x.DateType,x.TaskListStatus,x.GlobalTaskFilterType));
			return table;
		}
		#endregion A tab or a list

		#region Search, the tasks of an appointment
		private static IEnumerable<(string name,Func<TaskSearch> make)> GetSearches(ReadData readData) {
			yield return ("everything",() => new TaskSearch());
			yield return ("with finished ones",() => new TaskSearch { IncludeDone=true });
			yield return ("with finished ones and notes",() => new TaskSearch { IncludeDone=true,IncludeNotes=true });
			foreach(long taskNum in readData.GetNums("SELECT TaskNum FROM task WHERE Descript REGEXP '^[A-Za-z]{4,}' ORDER BY TaskNum LIMIT 2")) {
				string word=new string(Tasks.GetOne(taskNum).Descript.TakeWhile(char.IsLetter).ToArray());
				yield return ("the first word of task "+taskNum,() => new TaskSearch { Including=word,IncludeDone=true,IncludeNotes=true });
				yield return ("without the first word of task "+taskNum,() => new TaskSearch { Excluding=word });
				yield return ("task "+taskNum,() => new TaskSearch { TaskNums=new List<long> { taskNum },IncludeDone=true });
			}
			foreach(long userNum in readData.GetNums("SELECT UserNum FROM task WHERE UserNum>0 GROUP BY UserNum ORDER BY COUNT(*) DESC,UserNum LIMIT 1")) {
				yield return ("of UserNum "+userNum,() => new TaskSearch { UserNum=userNum });
			}
			foreach(long patNum in readData.GetNums("SELECT KeyNum FROM task WHERE ObjectType=1 AND KeyNum>0 GROUP BY KeyNum ORDER BY COUNT(*) DESC,KeyNum LIMIT 1")) {
				yield return ("for PatNum "+patNum,() => new TaskSearch { PatNum=patNum,IncludeDone=true });
			}
			foreach(long defNum in readData.GetNums("SELECT PriorityDefNum FROM task WHERE PriorityDefNum>0 GROUP BY PriorityDefNum ORDER BY COUNT(*) DESC,PriorityDefNum LIMIT 1")) {
				yield return ("with PriorityDefNum "+defNum,() => new TaskSearch { PriorityDefNum=defNum });
			}
			DateOnly date=DateOnly.FromDateTime(readData.Now.Date);
			yield return ("made in the last 60 days",() => new TaskSearch { DateCreatedStart=date.AddDays(-60),DateCreatedEnd=date });
		}

		///<summary>With "limit" off.</summary>
		private static DataTable ReadSearch(TaskSearch taskSearch) {
			static string ToDate(DateOnly? date) => date==null ? "" : date.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString();
			DataTable table=Tasks.GetDataSet(taskSearch.UserNum??0,new List<long>(),taskSearch.TaskNums??new List<long>(),ToDate(taskSearch.DateCreatedStart),ToDate(taskSearch.DateCreatedEnd),
				ToDate(taskSearch.DateCompletedStart),ToDate(taskSearch.DateCompletedEnd),taskSearch.Including??"",taskSearch.Excluding??"",taskSearch.PriorityDefNum??0,taskSearch.PatNum??0,taskSearch.IncludeNotes==true,
				taskSearch.IncludeDone==true,taskSearch.IncludeAttachments==true,reachedLimit:false,doRunOnReportServer:false);
			return KeepSeen(table);
		}

		private static DataTable KeepSeen(DataTable table) {
			HashSet<long> hashSetSeen=GetSeen(table.Rows.Cast<DataRow>().Select(x => new Task { TaskNum=PIn.Long(x["TaskNum"].ToString()) }).ToList());
			table.Rows.Cast<DataRow>().Where(x => !hashSetSeen.Contains(PIn.Long(x["TaskNum"].ToString()))).ToList().ForEach(x => table.Rows.Remove(x));
			return table;
		}

		private static DataTable AskSearch(TaskSearch taskSearch) {
			TaskSearchTable taskSearchTable=new TaskSearchTable();
			Wait(TaskSideReads.SearchAsync(taskSearch,isLimited:false,CancellationToken.None)).ForEach(x => taskSearchTable.Add(x.ToTask(),x.TaskListPath,x.Notes));
			return taskSearchTable.Table;
		}

		///<summary>FormTasksForAppt.GetTable.</summary>
		private static DataTable ReadAppointment(long aptNum) {
			List<long> listTaskNums=Tasks.GetMany(aptNum).Select(x => x.TaskNum).ToList();
			return listTaskNums.Count==0 ? new TaskSearchTable().Table : KeepSeen(Tasks.GetDataSet(0,new List<long>(),listTaskNums,"","","","","","",0,0,false,true,false,false,false));
		}

		private static DataTable AskAppointment(long aptNum) {
			TaskSearchTable taskSearchTable=new TaskSearchTable();
			Wait(TaskSideReads.ReadAppointmentAsync(aptNum,CancellationToken.None)).ToList().ForEach(x => taskSearchTable.Add(x.Task,string.Join("/",x.TaskListPath),new List<TaskNote>()));
			return taskSearchTable.Table;
		}
		#endregion Search, the tasks of an appointment

		#region What pops up, the alerts
		private static DataTable ShowFollowed(List<Task> listTasks,Userod userod) {
			DataTable table=MakeTable("Tasks","TaskNum","TaskListNum","Descript","TaskStatus","IsUnread","ObjectType","KeyNum","UserNum","DateTimeEntry","ReminderGroupId","ReminderType");
			HashSet<long> hashSetSeen=GetSeen(listTasks);
			listTasks.Where(x => hashSetSeen.Contains(x.TaskNum)).ToList().ForEach(x => table.Rows.Add(x.TaskNum,x.TaskListNum,x.Descript,x.TaskStatus,x.IsUnread,x.ObjectType,x.KeyNum,x.UserNum,ToText(x.DateTimeEntry),
				x.ReminderGroupId,x.ReminderType));
			return table;
		}

		///<summary>FormOpenDental.CheckAlerts.</summary>
		private static AlertLines ReadAlerts(long userNum,long clinicNum) {
			List<AlertItem> listAlertItems=AlertItems.GetAlertsItemsForUser(userNum,clinicNum);
			return AlertLines.Make(listAlertItems,AlertReads.RefreshForAlertNums(userNum,listAlertItems.Select(x => x.AlertItemNum).ToList()).Select(x => x.AlertItemNum),userNum);
		}

		///<summary>The rows of the report for the user's clinics.</summary>
		private static int CountUnfinalized(Userod userod) {
			HashSet<long> hashSetClinicNums=Clinics.GetForUserod(userod).Select(x => x.ClinicNum).ToHashSet();
			return RpUnfinalizedInsPay.GetUnfinalizedInsPay("").Count(x => !PrefC.HasClinicsEnabled || !userod.ClinicIsRestricted || hashSetClinicNums.Contains(x.ClinicCur?.ClinicNum??0));
		}

		private static DataTable ShowAlerts(AlertLines alertLines) {
			DataTable table=MakeTable("Alerts","AlertItemNum","ClinicNum","Description","Type","Severity","Actions","FormToOpen","FKey","ItemValue","SecDateTEntry","Unread");
			alertLines.Items.ToList().ForEach(x => table.Rows.Add(x.AlertItemNum,x.ClinicNum,x.Description,x.Type,x.Severity,x.Actions,x.FormToOpen,x.FKey,x.ItemValue,ToText(x.SecDateTEntry),
				string.Join(" ",alertLines.GetNumsUnread(x).OrderBy(y => y))));
			return table;
		}
		#endregion What pops up, the alerts

		#region The e-mail inbox
		///<summary>ETagOpened is no column but the version that the API gave. ProvNumWebMail is not served (x-excluded-fields), and no window reads it of a message.</summary>
		private static EmailMessage ShowMessage(EmailMessage emailMessage) {
			emailMessage.ETagOpened="";
			emailMessage.ProvNumWebMail=0;
			return emailMessage;
		}

		///<summary>Of the addresses that the window offers this user (FormEmailInbox.FillComboEmail), the first three.</summary>
		private static IEnumerable<(string name,EmailAddress emailAddress,bool isSent,bool withHidden)> GetBoxes(ReadData readData) {
			foreach(EmailAddress emailAddress in GetAddresses(readData).Take(3)) {
				string name="EmailAddressNum "+emailAddress.EmailAddressNum;
				yield return (name+", received",emailAddress,false,false);
				yield return (name+", received with hidden ones",emailAddress,false,true);
				yield return (name+", sent",emailAddress,true,false);
			}
		}

		private static List<EmailAddress> GetAddresses(ReadData readData) {
			long userNum=readData.User.UserNum;
			long emailAddressNumDefault=PrefC.GetLong(PrefName.EmailDefaultAddressNum);
			HashSet<long> hashSetOfUser=PrefC.HasClinicsEnabled ? Clinics.GetForUserod(readData.User).Select(x => x.EmailAddressNum).ToHashSet() : new HashSet<long>();
			HashSet<long> hashSetOfAll=PrefC.HasClinicsEnabled ? Clinics.GetDeepCopy().Select(x => x.EmailAddressNum).ToHashSet() : new HashSet<long>();
			return EmailAddresses.GetDeepCopy().Where(x => x.UserNum==userNum || x.EmailAddressNum==emailAddressNumDefault
					|| (x.UserNum==0 && (hashSetOfUser.Contains(x.EmailAddressNum) || !hashSetOfAll.Contains(x.EmailAddressNum))))
				.OrderByDescending(x => x.UserNum==userNum).ThenByDescending(x => x.EmailAddressNum==emailAddressNumDefault).ToList();
		}

		private static DataTable ReadBox(EmailAddress emailAddress,bool isSent,bool withHidden) {
			List<EmailMessage> listEmailMessages=EmailMessages.GetMailboxForAddress(emailAddress,DateTime.MinValue,DateTime.MinValue,isSent ? MailboxType.Sent : MailboxType.Inbox);
			if(isSent) {
				string[] arrayAddresses=new[] { emailAddress.EmailUsername,emailAddress.SenderAddress }.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.ToLower()).ToArray();
				listEmailMessages.RemoveAll(x => !arrayAddresses.Contains(EmailMessages.GetAddressSimple(x.FromAddress).ToLower()) || x.SentOrReceived==EmailSentOrReceived.SendFailed);
			}
			else {
				listEmailMessages.RemoveAll(x => !EmailMessages.IsRecipientMailbox(x.RecipientAddress,emailAddress.EmailUsername));
			}
			listEmailMessages.RemoveAll(x => !withHidden && x.HideIn.HasFlag(HideInFlags.EmailInbox));
			Dictionary<long,Patient> dictPatients=Patients.GetLimForPats(listEmailMessages.SelectMany(x => new[] { x.PatNum,x.PatNumSubj }).Where(x => x>0).Distinct().ToList()).ToDictionary(x => x.PatNum);
			string GetName(EmailMessage emailMessage) =>
				dictPatients.TryGetValue(EmailMessages.IsSecureWebMail(emailMessage.SentOrReceived) ? emailMessage.PatNumSubj : emailMessage.PatNum,out Patient? patient) ? patient.GetNameLF() : "";
			return ShowBox(listEmailMessages,GetName);
		}

		private static DataTable AskBox(EmailAddress emailAddress,bool isSent,bool withHidden) {
			ApiResponse<JsonObject> apiResponse=AppointmentCalls.Send<JsonObject>(new MailboxQuestion { EmailAddressNum=emailAddress.EmailAddressNum,IsSent=isSent,WithHidden=withHidden,Count=MailboxQuestion.CountMax }.ToCall());
			MailboxAnswer mailboxAnswer=MailboxAnswer.ToScreen(apiResponse.AsOf!.Value,apiResponse.Value,"").Body!;
			return ShowBox(mailboxAnswer.Messages,mailboxAnswer.GetPatientName);
		}

		///<summary>The newest first, as the window sorts them, and no more than one answer has. Without the column Sig: whom this computer trusts is in its own store of certificates.</summary>
		private static DataTable ShowBox(IEnumerable<EmailMessage> enumerableEmailMessages,Func<EmailMessage,string> getPatientName) {
			DataTable table=MakeTable("Messages","EmailMessageNum","PatNum","PatientName","FromAddress","ToAddress","RecipientAddress","Subject","MsgDateTime","SentOrReceived","HideIn","MsgType","Attachments");
			foreach(EmailMessage emailMessage in enumerableEmailMessages.OrderByDescending(x => x.MsgDateTime).ThenBy(x => x.EmailMessageNum).Take(MailboxQuestion.CountMax)) {
				table.Rows.Add(emailMessage.EmailMessageNum,emailMessage.PatNum,getPatientName(emailMessage),emailMessage.FromAddress,emailMessage.ToAddress,emailMessage.RecipientAddress,emailMessage.Subject,
					ToText(emailMessage.MsgDateTime),emailMessage.SentOrReceived,emailMessage.HideIn,emailMessage.MsgType,string.Join("; ",emailMessage.Attachments.OrderBy(x => x.EmailAttachNum).Select(x => x.DisplayedFileName)));
			}
			return table;
		}
		#endregion The e-mail inbox
	}
}
