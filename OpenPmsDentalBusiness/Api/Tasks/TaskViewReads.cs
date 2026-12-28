// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, 1.1 to 1.7 and part 6): one tab or one open list of the Tasks area in one answer (getTaskView): the question as the area's controls put it, and
// the answer as the program's rows. The order, the figures and the path are the answer's own: nothing is sorted, counted or read again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>By the names of the specification (TaskViewTab).</summary>
	public enum TaskViewTab {
		User,
		New,
		Open,
		Patient,
		Appointment,
		Main,
		Reminders,
		Repeating,
		Day,
		Week,
		Month
	}

	///<summary>What is asked. A number of 0 and a day of MinValue: not chosen, and left out.</summary>
	public sealed class TaskViewQuestion {
		public const int LimitMax=1000;
		public const int LimitDefault=500;
		public TaskViewTab Tab { get; set; }
		///<summary>The open list; 0: the tab's top level.</summary>
		public long TaskListNum { get; set; }
		///<summary>The list of the top level through which the user came to TaskListNum.</summary>
		public long TopTaskListNum { get; set; }
		public long PatNum { get; set; }
		public long AptNum { get; set; }
		public DateTime Date { get; set; }
		public DateTime FinishedSince { get; set; }
		public bool IncludeArchived { get; set; }
		///<summary>Null: as the practice has it.</summary>
		public bool? SortByAppointment { get; set; }
		public long ClinicNum { get; set; }
		///<summary>The user's own choice: None, Clinic or Region. Null: the list's or the practice's.</summary>
		public EnumTaskFilterType? Filter { get; set; }
		public IReadOnlyCollection<long> FilterClinicNums { get; set; }=Array.Empty<long>();
		public IReadOnlyCollection<long> FilterRegions { get; set; }=Array.Empty<long>();
		public long FilterPatNum { get; set; }
		public DateTime FilterDateFrom { get; set; }
		public DateTime FilterDateTo { get; set; }
		public int Limit { get; set; }=LimitDefault;
		public int Offset { get; set; }

		///<summary>The parameters, by the names of the specification. Only what the tab knows: a patient's number is always sent, as every tab counts that patient's tasks.</summary>
		public List<KeyValuePair<string,string>> ToQuery() {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			void Add(string name,string value) => listQuery.Add(KeyValuePair.Create(name,value));
			void AddKey(string name,long key) {
				if(key>0) {
					Add(name,ToText(key));
				}
			}
			void AddDate(string name,DateTime date) {
				if(date.Year>1880) {
					Add(name,date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
				}
			}
			bool isDated=Tab==TaskViewTab.Day || Tab==TaskViewTab.Week || Tab==TaskViewTab.Month;
			bool isWithLists=isDated || Tab==TaskViewTab.User || Tab==TaskViewTab.Main || Tab==TaskViewTab.Reminders || Tab==TaskViewTab.Repeating;
			bool isInList=isWithLists && TaskListNum>0;
			Add("Tab",Tab.ToString());
			if(isInList) {
				AddKey("TaskListNum",TaskListNum);
				AddKey("TopTaskListNum",TopTaskListNum);
			}
			AddKey("PatNum",PatNum);
			if(Tab==TaskViewTab.Appointment) {
				AddKey("AptNum",AptNum);
			}
			if(isDated) {
				AddDate("Date",Date);
			}
			if(Tab!=TaskViewTab.New && Tab!=TaskViewTab.Open && Tab!=TaskViewTab.Patient) {
				AddDate("FinishedSince",FinishedSince);
			}
			if(IncludeArchived) {
				Add("IncludeArchived","true");
			}
			if(isInList && SortByAppointment!=null) {
				Add("SortByAppointment",SortByAppointment.Value ? "true" : "false");
			}
			AddKey("ClinicNum",ClinicNum);
			if(Filter==EnumTaskFilterType.None) {
				Add("Filter","None");
			}
			else if(Filter==EnumTaskFilterType.Clinic && FilterClinicNums.Count>0) {
				Add("Filter","Clinic");
				Add("FilterClinicNums",string.Join(",",FilterClinicNums.Distinct().Select(ToText)));
			}
			else if(Filter==EnumTaskFilterType.Region && FilterRegions.Count>0) {
				Add("Filter","Region");
				Add("FilterRegions",string.Join(",",FilterRegions.Distinct().Select(ToText)));
			}
			if(isInList) {
				AddKey("FilterPatNum",FilterPatNum);
				AddDate("FilterDateFrom",FilterDateFrom);
				AddDate("FilterDateTo",FilterDateTo);
			}
			if(Limit!=LimitDefault) {
				Add("Limit",ToText(Math.Clamp(Limit,1,LimitMax)));
			}
			if(Offset>0) {
				Add("Offset",ToText(Offset));
			}
			return listQuery;
		}

		public ApiCall ToCall() => new ApiCall(ApiOperations.GetTaskView) { Query=ToQuery() };

		///<summary>The tasks after those shown. They belong to them only when the answer has the same AsOf.</summary>
		public TaskViewQuestion After(int countShown) {
			TaskViewQuestion taskViewQuestion=(TaskViewQuestion)MemberwiseClone();
			taskViewQuestion.Offset=countShown;
			return taskViewQuestion;
		}

		///<summary>The first page anew, as long as what is shown.</summary>
		public TaskViewQuestion Again(int countShown) {
			TaskViewQuestion taskViewQuestion=(TaskViewQuestion)MemberwiseClone();
			taskViewQuestion.Offset=0;
			taskViewQuestion.Limit=Math.Clamp(countShown,Limit,LimitMax);
			return taskViewQuestion;
		}

		private static string ToText(long value) => value.ToString(CultureInfo.InvariantCulture);
	}

	///<summary>A list on the path to the open one.</summary>
	public sealed class TaskViewPathItem {
		public TaskList TaskList { get; }
		public string ETag { get; }
		public long InboxUserNum { get; }
		public bool IsArchived { get; }

		public TaskViewPathItem(TaskList taskList,string eTag,long inboxUserNum,bool isArchived) {
			TaskList=taskList;
			ETag=eTag;
			InboxUserNum=inboxUserNum;
			IsArchived=isArchived;
		}
	}

	///<summary>A list of this level. TaskList.NewTaskCount and ParentDesc are filled, as the program's own read does.</summary>
	public sealed class TaskViewListRow {
		public TaskList TaskList { get; }
		public string ETag { get; }
		public long InboxUserNum { get; }
		public bool IsSubscribed { get; }
		public bool IsBlocked { get; }
		public bool IsArchived { get; }

		public TaskViewListRow(TaskList taskList,string eTag,long inboxUserNum,bool isSubscribed,bool isBlocked,bool isArchived) {
			TaskList=taskList;
			ETag=eTag;
			InboxUserNum=inboxUserNum;
			IsSubscribed=isSubscribed;
			IsBlocked=isBlocked;
			IsArchived=isArchived;
		}
	}

	public sealed class TaskViewAttachment {
		public long TaskAttachmentNum { get; }
		public long DocNum { get; }
		public string Description { get; }

		public TaskViewAttachment(long taskAttachmentNum,long docNum,string description) {
			TaskAttachmentNum=taskAttachmentNum;
			DocNum=docNum;
			Description=description;
		}
	}

	///<summary>A task. Task.IsUnread, ParentDesc and PatientName are filled, as the program's own read does. IsNew: shown as new. Notes: the newest 20 of NoteCount, the oldest of them first.</summary>
	public sealed class TaskViewRow {
		public Task Task { get; }
		public string ETag { get; }
		public bool IsNew { get; }
		public IReadOnlyList<string> TaskListPath { get; }
		public IReadOnlyList<TaskViewAttachment> Attachments { get; }
		public TaskAboutInfo? About { get; }
		public IReadOnlyList<TaskNote> Notes { get; }
		public int NoteCount { get; }

		public TaskViewRow(Task task,string eTag,bool isNew,IReadOnlyList<string> taskListPath,IReadOnlyList<TaskViewAttachment> attachments,TaskAboutInfo? about,IReadOnlyList<TaskNote> notes,int noteCount) {
			Task=task;
			ETag=eTag;
			IsNew=isNew;
			TaskListPath=taskListPath;
			Attachments=attachments;
			About=about;
			Notes=notes;
			NoteCount=noteCount;
		}

		///<summary>What stands before the task's own text.</summary>
		public string GetTextBefore(string userName) => TaskAboutText.GetBefore(Task,About?.PatientName,About?.AppointmentText,userName);
	}

	///<summary>One answer of getTaskView, or a page of it. Immutable.</summary>
	public sealed class TaskViewAnswer {
		///<summary>The open list with those above it, the uppermost first; empty on a top level, and on a page that follows.</summary>
		public IReadOnlyList<TaskViewPathItem> Path { get; }
		public IReadOnlyList<TaskViewListRow> Lists { get; }
		public IReadOnlyList<TaskViewRow> Tasks { get; }
		///<summary>Of all pages.</summary>
		public int TaskCount { get; }
		public int NewCount { get; }
		///<summary>The tab Open's figure.</summary>
		public int CountOpen { get; }
		///<summary>The tab Patient's figure, null when no patient was asked for.</summary>
		public int? CountPatient { get; }
		public IReadOnlyList<ApiRecordReference> References { get; }
		///<summary>How new it is; pages belong together when they have the same. Default when Read was called without it.</summary>
		public ApiAsOf AsOf { get; private set; }
		///<summary>There are more tasks after these.</summary>
		public bool HasMore { get; }
		public IReadOnlyCollection<long> PatNums { get; }
		///<summary>Null: any list.</summary>
		public IReadOnlyCollection<long>? TaskListNums { get; }
		public IReadOnlyCollection<long>? UserNums { get; }

		private TaskViewAnswer(TaskAnswerObject taskAnswerObject) {
			ApiOperation apiOperation=ApiOperations.GetTaskView;
			PatNums=ApiCovers.Read(apiOperation,taskAnswerObject.Json);
			TaskListNums=ApiCovers.ReadList(apiOperation,taskAnswerObject.Json,"TaskListNums");
			UserNums=ApiCovers.ReadList(apiOperation,taskAnswerObject.Json,"UserNums");
			Path=taskAnswerObject.GetObjects("Path").Select(x => new TaskViewPathItem(x.GetRow<TaskList>("TaskList"),x.Get<string>("TaskListETag"),x.GetKey("InboxUserNum"),x.Get<bool>("IsArchived"))).ToList();
			Lists=taskAnswerObject.GetObjects("Lists").Select(ReadList).ToList();
			Tasks=taskAnswerObject.GetObjects("Tasks").Select(ReadTask).ToList();
			TaskCount=taskAnswerObject.Get<int>("TaskCount");
			NewCount=taskAnswerObject.Get<int>("NewCount");
			TaskViewCounts taskViewCounts=taskAnswerObject.GetPart<TaskViewCounts>("Counts")??throw taskAnswerObject.MakeInvalid("Counts");
			CountOpen=taskViewCounts.Open;
			CountPatient=taskViewCounts.Patient;
			References=taskAnswerObject.GetPart<List<ApiRecordReference>>("References")??throw taskAnswerObject.MakeInvalid("References");
			HasMore=taskAnswerObject.Has("Next");
		}

		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used; it is then not shown in part.</summary>
		public static TaskViewAnswer Read(JsonObject jsonObject) => new TaskViewAnswer(new TaskAnswerObject(ApiOperations.GetTaskView,jsonObject));

		///<summary>For ApiScreenRefresh, of its own read and of a save's answer. jsonObject null: unchanged.</summary>
		public static ApiScreenAnswer<TaskViewAnswer> ToScreen(ApiAsOf asOf,JsonObject? jsonObject,string eTag) {
			TaskViewAnswer? taskViewAnswer=jsonObject==null ? null : Read(jsonObject);
			if(taskViewAnswer!=null) {
				taskViewAnswer.AsOf=asOf;
			}
			return new ApiScreenAnswer<TaskViewAnswer>(asOf,taskViewAnswer,taskViewAnswer?.PatNums,taskViewAnswer?.TaskListNums,taskViewAnswer?.UserNums,eTag);
		}

		///<summary>For the texts of this answer's tasks and notes.</summary>
		public StoredTextNamer CreateNamer(bool isShowingPaymentNums) => TaskReferenceNames.Create(References,isShowingPaymentNums);

		private static TaskViewListRow ReadList(TaskAnswerObject taskAnswerObject) {
			TaskList taskList=taskAnswerObject.GetRow<TaskList>("TaskList");
			taskList.NewTaskCount=taskAnswerObject.Get<int>("NewCount");
			taskList.ParentDesc=string.Concat(taskAnswerObject.GetTexts("Above").Select(x => x+"/"));
			return new TaskViewListRow(taskList,taskAnswerObject.Get<string>("TaskListETag"),taskAnswerObject.GetKey("InboxUserNum"),taskAnswerObject.Get<bool>("IsSubscribed"),
				taskAnswerObject.Get<bool>("IsBlocked"),taskAnswerObject.Get<bool>("IsArchived"));
		}

		private static TaskViewRow ReadTask(TaskAnswerObject taskAnswerObject) {
			Task task=taskAnswerObject.GetRow<Task>("Task");
			TaskAboutInfo? taskAboutInfo=TaskAboutInfo.From(taskAnswerObject.GetPart<TaskAbout>("About"));
			task.IsUnread=taskAnswerObject.Get<bool>("IsUnread");
			task.ParentDesc=taskAnswerObject.GetPart<string>("TaskListDescript")??"";
			task.PatientName=taskAboutInfo?.PatientName??"";
			return new TaskViewRow(task,taskAnswerObject.Get<string>("TaskETag"),taskAnswerObject.Get<bool>("IsNew"),taskAnswerObject.GetTexts("TaskListPath"),
				taskAnswerObject.GetObjects("Attachments").Select(x => new TaskViewAttachment(x.Get<long>("TaskAttachmentNum"),x.GetKey("DocNum"),x.Get<string>("Description"))).ToList(),
				taskAboutInfo,taskAnswerObject.GetRows<TaskNote>("Notes"),taskAnswerObject.Get<int>("NoteCount"));
		}
	}
}
