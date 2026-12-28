// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, section 2 and part 6): all that Edit Task shows of one task, in one answer (getTaskEdit), as the program's rows. Its readers and its older versions
// come only when they are asked for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	[Flags]
	public enum TaskEditParts {
		None=0,
		///<summary>Its author and those who subscribe to its list or one above it.</summary>
		Readers=1,
		///<summary>Its older versions, for a user who may see them (TaskEditMay.SeeHistory).</summary>
		History=2
	}

	///<summary>What the user may do with the task, as the API would let a save through. Immutable.</summary>
	public sealed class TaskEditMay {
		public bool EditDescription { get; }
		public bool Change { get; }
		public bool Send { get; }
		public bool Finish { get; }
		public bool Delete { get; }
		public bool AddNote { get; }
		public bool EditNotes { get; }
		public bool DeleteNotes { get; }
		public bool SeeHistory { get; }

		public TaskEditMay(bool editDescription,bool change,bool send,bool finish,bool delete,bool addNote,bool editNotes,bool deleteNotes,bool seeHistory) {
			EditDescription=editDescription;
			Change=change;
			Send=send;
			Finish=finish;
			Delete=delete;
			AddNote=addNote;
			EditNotes=editNotes;
			DeleteNotes=deleteNotes;
			SeeHistory=seeHistory;
		}
	}

	///<summary>HasDocument: the document is there; else it has none, or it is gone, and the other three are empty.</summary>
	public sealed class TaskEditAttachment {
		public TaskAttachment TaskAttachment { get; }
		public bool HasDocument { get; }
		public string DocumentDescription { get; }
		public DateTime DateCreated { get; }
		public long DocCategory { get; }

		public TaskEditAttachment(TaskAttachment taskAttachment,bool hasDocument,string documentDescription,DateTime dateCreated,long docCategory) {
			TaskAttachment=taskAttachment;
			HasDocument=hasDocument;
			DocumentDescription=documentDescription;
			DateCreated=dateCreated;
			DocCategory=docCategory;
		}
	}

	///<summary>One answer of getTaskEdit. Immutable.</summary>
	public sealed class TaskEditAnswer {
		///<summary>IsUnread, ParentDesc and PatientName are filled.</summary>
		public Task Task { get; }
		public string ETag { get; }
		///<summary>Null: in none, or its list is gone.</summary>
		public TaskList? TaskList { get; }
		///<summary>The user whose inbox the list is, 0 for none.</summary>
		public long InboxUserNum { get; }
		///<summary>The task's patient, or its appointment's; 0 for none.</summary>
		public long PatNum { get; }
		///<summary>All, in the order they were written.</summary>
		public IReadOnlyList<TaskNote> Notes { get; }
		public IReadOnlyList<TaskEditAttachment> Attachments { get; }
		///<summary>Its list and those above it, the uppermost first; empty in none.</summary>
		public IReadOnlyList<string> TaskListPath { get; }
		public TaskAboutInfo? About { get; }
		public IReadOnlyList<ApiRecordReference> References { get; }
		///<summary>For a reminder: how many tasks of its group are due after it. Null for no reminder.</summary>
		public int? ReminderCount { get; }
		///<summary>Null when they were not asked for.</summary>
		public IReadOnlyList<TaskReader>? Readers { get; }
		///<summary>The oldest first, without the present one. Null when they were not asked for, or the user may not see them.</summary>
		public IReadOnlyList<TaskHist>? History { get; }
		public TaskEditMay May { get; }
		public IReadOnlyCollection<long> PatNums { get; }
		///<summary>Null: any.</summary>
		public IReadOnlyCollection<long>? TaskListNums { get; }
		public IReadOnlyCollection<long>? UserNums { get; }

		private TaskEditAnswer(TaskAnswerObject taskAnswerObject) {
			ApiOperation apiOperation=ApiOperations.GetTaskEdit;
			Task=taskAnswerObject.GetRow<Task>("Task");
			ETag=taskAnswerObject.Get<string>("TaskETag");
			if(!taskAnswerObject.Json.ContainsKey("TaskList")) {
				throw taskAnswerObject.MakeInvalid("TaskList");
			}
			TaskList=taskAnswerObject.Has("TaskList") ? taskAnswerObject.GetRow<TaskList>("TaskList") : null;
			InboxUserNum=taskAnswerObject.GetKey("InboxUserNum");
			PatNum=taskAnswerObject.GetKey("PatNum");
			Notes=taskAnswerObject.GetRows<TaskNote>("Notes");
			Attachments=taskAnswerObject.GetObjects("Attachments").Select(ReadAttachment).ToList();
			TaskListPath=taskAnswerObject.Has("TaskListPath") ? taskAnswerObject.GetTexts("TaskListPath") : new List<string>();
			About=TaskAboutInfo.From(taskAnswerObject.GetPart<TaskAbout>("About",isRequired:false));
			References=taskAnswerObject.GetPart<List<ApiRecordReference>>("References",isRequired:false)??new List<ApiRecordReference>();
			ReminderCount=taskAnswerObject.Has("ReminderCount") ? taskAnswerObject.Get<int>("ReminderCount") : (int?)null;
			Readers=taskAnswerObject.GetPart<List<TaskReader>>("Readers",isRequired:false);
			History=taskAnswerObject.Has("History") ? taskAnswerObject.GetRows<TaskHist>("History") : null;
			TaskEditDataMay taskEditDataMay=taskAnswerObject.GetPart<TaskEditDataMay>("May")??throw taskAnswerObject.MakeInvalid("May");
			May=new TaskEditMay(taskEditDataMay.EditDescription,taskEditDataMay.Change,taskEditDataMay.Send,taskEditDataMay.Finish,taskEditDataMay.Delete,taskEditDataMay.AddNote,
				taskEditDataMay.EditNotes,taskEditDataMay.DeleteNotes,taskEditDataMay.SeeHistory);
			Task.IsUnread=taskAnswerObject.Get<bool>("IsUnread");
			Task.ParentDesc=TaskList?.Descript??"";
			Task.PatientName=About?.PatientName??"";
			//The specification does not require these three. What it requires says as much: the task's own patient; the window follows its task by the task's number.
			PatNums=taskAnswerObject.Has("Covers") ? ApiCovers.Read(apiOperation,taskAnswerObject.Json) : (PatNum==0 ? Array.Empty<long>() : new[] { PatNum });
			TaskListNums=taskAnswerObject.Has("TaskListNums") ? ApiCovers.ReadList(apiOperation,taskAnswerObject.Json,"TaskListNums") : null;
			UserNums=taskAnswerObject.Has("UserNums") ? ApiCovers.ReadList(apiOperation,taskAnswerObject.Json,"UserNums") : null;
		}

		public static ApiCall ToCall(long taskNum,TaskEditParts taskEditParts=TaskEditParts.None) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetTaskEdit) { PathValues=new Dictionary<string,long> { { "TaskNum",taskNum } } };
			string[] arrayParts=new[] { TaskEditParts.Readers,TaskEditParts.History }.Where(x => taskEditParts.HasFlag(x)).Select(x => x.ToString()).ToArray();
			if(arrayParts.Length>0) {
				apiCall.Query=new[] { KeyValuePair.Create("Parts",string.Join(",",arrayParts)) };
			}
			return apiCall;
		}

		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		public static TaskEditAnswer Read(JsonObject jsonObject) => new TaskEditAnswer(new TaskAnswerObject(ApiOperations.GetTaskEdit,jsonObject));

		///<summary>For ApiScreenRefresh, of its own read and of a save's answer. jsonObject null: unchanged.</summary>
		public static ApiScreenAnswer<TaskEditAnswer> ToScreen(ApiAsOf asOf,JsonObject? jsonObject,string eTag) {
			TaskEditAnswer? taskEditAnswer=jsonObject==null ? null : Read(jsonObject);
			return new ApiScreenAnswer<TaskEditAnswer>(asOf,taskEditAnswer,taskEditAnswer?.PatNums,taskEditAnswer?.TaskListNums,taskEditAnswer?.UserNums,eTag);
		}

		///<summary>For the texts of this answer.</summary>
		public StoredTextNamer CreateNamer(bool isShowingPaymentNums) => TaskReferenceNames.Create(References,isShowingPaymentNums);

		private static TaskEditAttachment ReadAttachment(TaskAnswerObject taskAnswerObject) {
			TaskAttachment taskAttachment=taskAnswerObject.ToRow<TaskAttachment>();
			TaskAttachmentShownDocument? document=taskAnswerObject.GetPart<TaskAttachmentShownDocument>("Document",isRequired:false);
			return new TaskEditAttachment(taskAttachment,document!=null,document?.Description??"",PracticeClock.FromApi(document?.DateCreated),document?.DocCategory??0);
		}
	}
}
