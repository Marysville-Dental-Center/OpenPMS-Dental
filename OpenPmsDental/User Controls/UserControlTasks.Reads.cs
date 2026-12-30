// READS-TASKS, piece B3 (docs/port-notes/READS-TASKS.md, part 1 and part 6): the Tasks area read through the OpenPMS API: one question for a tab, a list or a filter, which then follows the events; the
// order, the path and the figures are the answer's. Off in this build, where RefreshMainLists reads. The rows are drawn by the same code either way (DrawGrid).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class UserControlTasks {
		///<summary>What is open, or was. ByHand: Main or Reminders while the practice has them refreshed by hand; it is kept while a list below it is open.</summary>
		private sealed class TasksScreen {
			public readonly TaskViewQuestion Question;
			///<summary>The question with who asks and which stream it follows: another key is another screen.</summary>
			public readonly string Key;
			///<summary>The tab, list, day and patient alone: with the same place the rows stay until the answer comes.</summary>
			public readonly string Place;
			public readonly bool IsByHand;
			public ApiScreenRefresh<TaskViewAnswer>? Refresh;
			public TaskViewAnswer? Answer;
			public StoredTextNamer? Namer;
			///<summary>The pages after the first, of the same Answer.</summary>
			public readonly List<TaskViewAnswer> ListPages=new List<TaskViewAnswer>();
			///<summary>Pages that somebody asked for: they are read again after each new answer.</summary>
			public int CountPagesWanted;
			public bool IsReadingPages;
			public bool IsWithoutAnswer;
			///<summary>False while Answer is of the question before it, for the same place.</summary>
			public bool IsOwnAnswer;

			public TasksScreen(TaskViewQuestion taskViewQuestion,string key,string place,bool isByHand) {
				Question=taskViewQuestion;
				Key=key;
				Place=place;
				IsByHand=isByHand;
			}

			public IEnumerable<TaskViewRow> GetRows() => (Answer?.Tasks??Enumerable.Empty<TaskViewRow>()).Concat(ListPages.SelectMany(x => x.Tasks));

			public bool HasMore => Answer!=null && (ListPages.Count==0 ? Answer.HasMore : ListPages[ListPages.Count-1].HasMore);
		}

		private TasksScreen? _tasksScreen;
		private TasksScreen? _tasksScreenByHand;
		///<summary>Whether the user chose something with the Filter button since the list was opened.</summary>
		private bool _isFilterChosen;
		private Dictionary<long,TaskViewRow> _dictTaskViewRows=new Dictionary<long,TaskViewRow>();

		#region What is asked
		///<summary>Null: nothing to ask, as no patient is selected on the patient's tab.</summary>
		private TaskViewQuestion? Reads_GetQuestion() {
			TaskViewTab taskViewTab=TaskTab switch {
				UserControlTasksTab.UserNew => TaskViewTab.New,
				UserControlTasksTab.OpenTickets => TaskViewTab.Open,
				UserControlTasksTab.PatientTickets => TaskViewTab.Patient,
				UserControlTasksTab.Main => TaskViewTab.Main,
				UserControlTasksTab.Reminders => TaskViewTab.Reminders,
				UserControlTasksTab.RepeatingSetup => TaskViewTab.Repeating,
				UserControlTasksTab.RepeatingByDate => TaskViewTab.Day,
				UserControlTasksTab.RepeatingByWeek => TaskViewTab.Week,
				UserControlTasksTab.RepeatingByMonth => TaskViewTab.Month,
				_ => TaskViewTab.User,
			};
			if(taskViewTab==TaskViewTab.Patient && FormOpenDental.PatNumCur==0) {
				return null;
			}
			TaskViewQuestion taskViewQuestion=new TaskViewQuestion {
				Tab=taskViewTab,TaskListNum=_listTaskListTreeHistory.LastOrDefault()?.TaskListNum??0,TopTaskListNum=_listTaskListTreeHistory.FirstOrDefault()?.TaskListNum??0,
				PatNum=FormOpenDental.PatNumCur,Date=monthCalendar.SelectionStart,IncludeArchived=_isShowArchivedTaskLists,SortByAppointment=_isTaskSortApptDateTime,
				ClinicNum=PrefC.HasClinicsEnabled ? Clinics.ClinicNum : 0,FilterPatNum=_patientFilter?.PatNum??0,FilterDateFrom=_dateFilterStart,FilterDateTo=_dateFilterEnd,
			};
			if(_isShowFinishedTasks) {
				taskViewQuestion.FinishedSince=_dateTimeStartShowFinished.Year>1880 ? _dateTimeStartShowFinished : new DateTime(1900,1,1);//no day: all of them
			}
			if(_isFilterChosen && PrefC.HasClinicsEnabled) {
				if(TaskFilters.IsFilteringBy(_listClinicNumsFilter)) {
					taskViewQuestion.Filter=EnumTaskFilterType.Clinic;
					taskViewQuestion.FilterClinicNums=_listClinicNumsFilter.Select(x => x==TaskFilters.UnassignedNum ? 0 : x).ToList();
				}
				else if(TaskFilters.IsFilteringBy(_listDefNumsRegionFilter)) {
					taskViewQuestion.Filter=EnumTaskFilterType.Region;
					taskViewQuestion.FilterRegions=_listDefNumsRegionFilter.Select(x => x==TaskFilters.UnassignedNum ? 0 : x).ToList();
				}
				else {
					taskViewQuestion.Filter=EnumTaskFilterType.None;
				}
			}
			return taskViewQuestion;
		}

		///<summary>For FillGrid(). The same question again asks nothing: what is shown follows the events.</summary>
		private void Reads_Ask(bool isManualRefresh) {
			TaskViewQuestion? taskViewQuestion=Reads_GetQuestion();
			if(taskViewQuestion==null || !Visible || !IsHandleCreated) {
				Reads_Close();
				return;
			}
			bool isByHand=PrefC.GetBool(PrefName.EnterpriseManualRefreshMainTaskLists) && taskViewQuestion.TaskListNum==0
				&& (taskViewQuestion.Tab==TaskViewTab.Main || taskViewQuestion.Tab==TaskViewTab.Reminders);
			string place=string.Join("&",taskViewQuestion.ToQuery().Where(x => x.Key=="Tab" || x.Key=="TaskListNum" || x.Key=="Date" || (x.Key=="PatNum" && taskViewQuestion.Tab==TaskViewTab.Patient))
				.Select(x => x.Key+"="+x.Value));
			ApiEventStream? apiEventStream=isByHand ? null : TaskViewScreen.FuncGetEvents();
			string key=string.Join("&",taskViewQuestion.ToQuery().Where(x => !isByHand || x.Key!="PatNum").Select(x => x.Key+"="+x.Value))+"|"+Security.CurUser.UserNum+"|"
				+(apiEventStream==null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(apiEventStream));
			if(_tasksScreenByHand!=null && !_tasksScreenByHand.Question.Tab.Equals(taskViewQuestion.Tab)) {
				Reads_End(_tasksScreenByHand);
				_tasksScreenByHand=null;
			}
			if(_tasksScreen?.Key==key) {
				if(isManualRefresh) {
					_tasksScreen.Refresh!.Refresh();
				}
				return;
			}
			TasksScreen? tasksScreenWas=_tasksScreen;
			if(tasksScreenWas!=_tasksScreenByHand) {
				Reads_End(tasksScreenWas);
			}
			_tasksScreen=null;
			if(isByHand && _tasksScreenByHand!=null && (_tasksScreenByHand.Key==key || !isManualRefresh)) {//back from a list below it
				_tasksScreen=_tasksScreenByHand;
				if(isManualRefresh) {
					_tasksScreen.Refresh!.Refresh();
				}
				return;
			}
			if(isByHand && !isManualRefresh) {
				return;//empty until somebody clicks Refresh
			}
			TasksScreen tasksScreen=new TasksScreen(taskViewQuestion,key,place,isByHand);
			if(tasksScreenWas?.Place==place) {
				tasksScreen.Answer=tasksScreenWas.Answer;//until its own comes
				tasksScreen.Namer=tasksScreenWas.Namer;
				tasksScreen.ListPages.AddRange(tasksScreenWas.ListPages);
			}
			tasksScreen.Refresh=TaskViewScreen.Create(taskViewQuestion,Security.CurUser.UserNum,x => Reads_Draw(tasksScreen,x),x => BeginInvoke(x),x => Reads_TellNoAnswer(tasksScreen,x),isByHand,TimeProvider.System);
			_tasksScreen=tasksScreen;
			if(isByHand) {
				Reads_End(_tasksScreenByHand);
				_tasksScreenByHand=tasksScreen;
			}
			Reads_Start(tasksScreen);
		}

		///<summary>The tab of a day, a week or a month brings its repeating tasks to the period when it is opened, never for an event: a save that answers with the tab.</summary>
		private void Reads_Start(TasksScreen tasksScreen) {
			TaskDateType taskDateType=tasksScreen.Question.Tab switch {
				TaskViewTab.Day => TaskDateType.Day,
				TaskViewTab.Week => TaskDateType.Week,
				TaskViewTab.Month => TaskDateType.Month,
				_ => TaskDateType.None,
			};
			if(taskDateType==TaskDateType.None || tasksScreen.Question.TaskListNum!=0 || !PrefC.GetBool(PrefName.TasksUseRepeating) || (DateTime.Now-_dateTimeDatedFailed).Duration()<TimeSpan.FromMinutes(1)) {
				tasksScreen.Refresh!.Start();
				return;
			}
			System.Threading.Tasks.Task.Run(() => {
				bool isFailed=false;
				try {
					using ApiSaveScope? apiSaveScope=ApiSaveScope.For(tasksScreen.Refresh);
					TaskListSaves.RefreshDated(tasksScreen.Question.Date,taskDateType);
				}
				catch(ApiException ex) {
					isFailed=true;
					ApiLog.Write("READS-TASKS: the repeating tasks were not brought to the period: "+ex.ToLogLine());
				}
				try {
					BeginInvoke(() => {
						if(isFailed) {
							_dateTimeDatedFailed=DateTime.Now;
						}
						if(_tasksScreen==tasksScreen) {
							tasksScreen.Refresh!.Start();
						}
					});
				}
				catch(InvalidOperationException) {
					ApiLog.Write("READS-TASKS: the Tasks area was closed before its repeating tasks were there.");
				}
			});
		}

		///<summary>For the saves made here: they answer with the open tab or list. Null when nothing is open or read.</summary>
		private ApiSaveScope? Reads_BeginSave() {
			return ApiSaveScope.For(_tasksScreen?.Refresh);
		}

		///<summary>For a save of a window that closes with it (Edit Task): the Tasks area that is open answers with it. Null when none is.</summary>
		public static ApiSaveScope? BeginSaveOfOpen() {
			return _listUserControlTaskss.FirstOrDefault(x => !x.IsDisposed && x.Visible && x._tasksScreen!=null)?.Reads_BeginSave();
		}

		///<summary>After a save here or in a task's window: every open tab or list is drawn from its answer again. The save's own answer, or its event, brings what it changed.</summary>
		private static void Reads_RedrawAll() {
			foreach(UserControlTasks control in _listUserControlTaskss.Where(x => !x.IsDisposed && x.Visible).ToList()) {
				control.FillGrid();
			}
		}

		///<summary>Whose inbox the open list is, or the one through which the user came to it; 0: nobody's.</summary>
		private long Reads_GetInboxUserNum() {
			if(_tasksScreen?.Answer==null || _tasksScreen.Question.TaskListNum==0) {
				return 0;
			}
			return _tasksScreen.Answer.Path.FirstOrDefault(x => x.TaskList.TaskListNum==_tasksScreen.Question.TopTaskListNum)?.InboxUserNum??0;
		}

		///<summary>The patient of a task that is shown, also of its appointment. 0: about nobody, or gone.</summary>
		private long Reads_GetPatNum(Task task) {
			return _dictTaskViewRows.TryGetValue(task.TaskNum,out TaskViewRow? taskViewRow) ? taskViewRow.About?.PatNum??0 : 0;
		}

		///<summary>Whose inbox a list that is shown is, 0 for nobody's.</summary>
		private long Reads_GetInboxUserNum(TaskList taskList) {
			return _tasksScreen?.Answer?.Lists.FirstOrDefault(x => x.TaskList.TaskListNum==taskList.TaskListNum)?.InboxUserNum??0;
		}

		///<summary>Reminders of the user that came due: a tab or list that has one asks again.</summary>
		public static void RefreshForReminders(IReadOnlyCollection<Task> collectionTasks) {
			foreach(UserControlTasks control in _listUserControlTaskss.Where(x => !x.IsDisposed)) {
				TasksScreen? tasksScreen=control._tasksScreen;
				IReadOnlyCollection<long>? taskListNums=tasksScreen?.Answer?.TaskListNums;
				if(tasksScreen?.Answer==null || tasksScreen.IsByHand || (taskListNums!=null && !collectionTasks.Any(x => taskListNums.Contains(x.TaskListNum)))) {
					continue;
				}
				tasksScreen.Refresh!.Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
				tasksScreen.Refresh.Check();
			}
		}

		private static void Reads_End(TasksScreen? tasksScreen) {
			tasksScreen?.Refresh?.Dispose();
		}

		///<summary>Logged off, hidden, or no patient: nothing is asked any more.</summary>
		private void Reads_Close() {
			Reads_End(_tasksScreen);
			Reads_End(_tasksScreenByHand);
			_tasksScreen=null;
			_tasksScreenByHand=null;
		}

		private void Reads_VisibleChanged(object? sender,EventArgs e) {
			if(!TaskReads.IsOn()) {
				return;
			}
			if(!Visible) {
				Reads_Close();
			}
			else if(_listTaskListTreeHistory!=null && Security.CurUser!=null) {
				FillGrid();
			}
		}
		#endregion What is asked

		#region What came
		private void Reads_Draw(TasksScreen tasksScreen,TaskViewAnswer taskViewAnswer) {
			tasksScreen.Answer=taskViewAnswer;
			tasksScreen.IsOwnAnswer=true;
			tasksScreen.Namer=null;
			tasksScreen.ListPages.Clear();
			tasksScreen.IsWithoutAnswer=false;
			if(_tasksScreen!=tasksScreen) {
				return;//by hand, with a list below it open
			}
			Reads_TakePath(tasksScreen);
			DrawGrid(SelectedTask,SelectedTaskList,isFilterRefresh:false);
			if(tasksScreen.CountPagesWanted>0) {
				Reads_LoadPages(tasksScreen);
			}
		}

		///<summary>The path as it is now, from the list through which the user came: a list may have another name, or be somewhere else.</summary>
		private void Reads_TakePath(TasksScreen tasksScreen) {
			if(tasksScreen.Question.TaskListNum==0 || tasksScreen.Answer!.Path.Count==0) {
				return;
			}
			List<TaskList> listPath=tasksScreen.Answer.Path.Select(x => x.TaskList).SkipWhile(x => x.TaskListNum!=tasksScreen.Question.TopTaskListNum).ToList();
			if(listPath.Count==0) {
				listPath=tasksScreen.Answer.Path.Select(x => x.TaskList).ToList();
			}
			bool isSame=listPath.Select(x => (x.TaskListNum,x.Descript)).SequenceEqual(_listTaskListTreeHistory.Select(x => (x.TaskListNum,x.Descript)));
			_listTaskListTreeHistory=listPath;
			if(!isSame) {
				FillTree();
			}
		}

		///<summary>Before the rows are drawn: from the answer, never from the rows, which the area's own code changes before it saves.</summary>
		private void Reads_Fill() {
			List<TaskViewRow> listRows=_tasksScreen?.GetRows().ToList()??new List<TaskViewRow>();
			_dictTaskViewRows=new Dictionary<long,TaskViewRow>();
			listRows.ForEach(x => _dictTaskViewRows[x.Task.TaskNum]=x);
			_listTaskLists=(_tasksScreen?.Answer?.Lists??Array.Empty<TaskViewListRow>()).Select(x => x.TaskList.Copy()).ToList();
			_listTasks=listRows.Select(x => x.Task.Copy()).ToList();
			_listTaskNotes=listRows.SelectMany(x => x.Notes).ToList();
			_listTaskAttachments=listRows.SelectMany(x => x.Attachments.Select(y => new TaskAttachment { TaskAttachmentNum=y.TaskAttachmentNum,TaskNum=x.Task.TaskNum,DocNum=y.DocNum,Description=y.Description }))
				.ToList();
			if(_tasksScreen?.IsOwnAnswer==true) {
				SetTasksExpanded(_listTasks.Select(x => x.TaskNum).ToList());
			}
			gridMain.Title=Lan.g(this,"Tasks")+(_tasksScreen?.IsWithoutAnswer==true ? " "+Lan.g(this,"(not up to date)") : "");
		}

		private Dictionary<long,string> Reads_GetAppointmentTexts() {
			Dictionary<long,string> dictTexts=new Dictionary<long,string>();
			foreach(TaskViewRow taskViewRow in _dictTaskViewRows.Values.Where(x => x.Task.ObjectType==TaskObjectType.Appointment && !string.IsNullOrEmpty(x.About?.AppointmentText))) {
				dictTexts[taskViewRow.Task.KeyNum]=taskViewRow.About!.AppointmentText!;
			}
			return dictTexts;
		}

		private StoredTextNamer Reads_GetNamer() {
			if(_tasksScreen?.Answer==null) {
				return TaskReferenceNames.Create(null,false);
			}
			return _tasksScreen.Namer??=TaskReferenceNames.Create(_tasksScreen.Answer.References.Concat(_tasksScreen.ListPages.SelectMany(x => x.References)),StoredTextNamer.GetIsShowingPaymentNums());
		}

		///<summary>For a task whose older notes did not come: "" or a line before the notes that did.</summary>
		private string Reads_GetNotesMissing(Task task) {
			if(!_dictTaskViewRows.TryGetValue(task.TaskNum,out TaskViewRow? taskViewRow) || taskViewRow.NoteCount<=taskViewRow.Notes.Count) {
				return "";
			}
			return "\r\n"+string.Format(Lan.g(this,"({0} earlier notes: open the task to read them)"),taskViewRow.NoteCount-taskViewRow.Notes.Count);
		}

		///<summary>The figures beside the tabs, from the answer.</summary>
		private void Reads_ShowCounts() {
			if(_tasksScreen?.Answer==null) {
				return;//as they were
			}
			SetOpenTicketTab(_tasksScreen.Answer.CountOpen);
			SetPatientTicketTab(_tasksScreen.Answer.CountPatient??0);
		}

		///<summary>On any thread.</summary>
		private void Reads_TellNoAnswer(TasksScreen tasksScreen,Exception exception) {
			try {
				BeginInvoke(() => {
					if(_tasksScreen!=tasksScreen) {
						return;
					}
					if(tasksScreen.Question.TaskListNum!=0 && exception is ApiException apiException && apiException.Status==404) {//the list was deleted
						_listTaskListTreeHistory=new List<TaskList>();
						SetFiltersToDefault();//Fills Tree and Grid
						return;
					}
					tasksScreen.IsWithoutAnswer=true;
					DrawGrid(SelectedTask,SelectedTaskList,isFilterRefresh:true);
				});
			}
			catch(InvalidOperationException) {
				ApiLog.Write("READS-TASKS: the Tasks area was closed before it could say that nothing came.");
			}
		}
		#endregion What came

		#region The pages after the first
		///<summary>A last row when not all tasks are shown.</summary>
		private void Reads_AddRowMore() {
			if(_tasksScreen?.HasMore!=true) {
				return;
			}
			GridRow gridRow=new GridRow();
			for(int i=0;i<gridMain.Columns.Count-1;i++) {
				gridRow.Cells.Add("");
			}
			gridRow.Cells.Add(string.Format(Lan.g(this,"{0} of {1} tasks are shown. Click here for more."),_listTasks.Count,_tasksScreen.Answer!.TaskCount));
			gridRow.Tag=_tasksScreen;
			gridMain.ListGridRows.Add(gridRow);
		}

		///<summary>Whether that row was clicked.</summary>
		private bool Reads_IsMoreClicked(int row) {
			if(row<0 || row>=gridMain.ListGridRows.Count || !(gridMain.ListGridRows[row].Tag is TasksScreen tasksScreen)) {
				return false;
			}
			if(tasksScreen==_tasksScreen && !tasksScreen.IsReadingPages) {
				tasksScreen.CountPagesWanted=tasksScreen.ListPages.Count+1;
				Reads_LoadPages(tasksScreen);
			}
			return true;
		}

		private async void Reads_LoadPages(TasksScreen tasksScreen) {
			if(tasksScreen.IsReadingPages) {
				return;
			}
			tasksScreen.IsReadingPages=true;
			try {
				while(_tasksScreen==tasksScreen && tasksScreen.HasMore && tasksScreen.ListPages.Count<tasksScreen.CountPagesWanted) {
					TaskViewAnswer taskViewAnswerFirst=tasksScreen.Answer!;
					TaskViewAnswer taskViewAnswer=await TaskViewScreen.ReadAfterAsync(tasksScreen.Question,tasksScreen.GetRows().Count());
					if(IsDisposed || _tasksScreen!=tasksScreen || tasksScreen.Answer!=taskViewAnswerFirst) {
						continue;//a new first page came meanwhile
					}
					if(!taskViewAnswer.AsOf.Equals(taskViewAnswerFirst.AsOf)) {//something changed: the first page once more, and then these
						tasksScreen.Refresh!.Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
						tasksScreen.Refresh.Check();
						return;
					}
					tasksScreen.ListPages.Add(taskViewAnswer);
					tasksScreen.Namer=null;
					DrawGrid(SelectedTask,SelectedTaskList,isFilterRefresh:true);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-TASKS: more tasks could not be read: "+ex.ToLogLine());
				tasksScreen.CountPagesWanted=tasksScreen.ListPages.Count;
				if(_tasksScreen==tasksScreen && !IsDisposed) {
					tasksScreen.IsWithoutAnswer=true;
					DrawGrid(SelectedTask,SelectedTaskList,isFilterRefresh:true);
				}
			}
			finally {
				tasksScreen.IsReadingPages=false;
			}
		}
		#endregion The pages after the first
	}
}
