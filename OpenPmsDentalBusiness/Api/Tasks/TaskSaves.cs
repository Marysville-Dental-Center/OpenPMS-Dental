// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.2, 4.2 and 4.3): tasks through the OpenPMS API: a new one with its notes, attachments and copies, a change with what the
// window did after it, done, delete, a copy pasted, read marks, notes, attachments. The API writes the task's history, its lists above, the unread marks, the security log
// and the refresh signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>A task as the API stored it, with what the save did beside it. Immutable.</summary>
	public sealed class TaskAnswer {
		///<summary>IsUnread is the user's own mark.</summary>
		public Task Task { get; }
		///<summary>The next one of a repeating reminder that was finished, 0 for none.</summary>
		public long NextTaskNum { get; }
		///<summary>The copy in the user's own inbox, to be opened; 0 for none.</summary>
		public long OwnInboxTaskNum { get; }
		///<summary>The refresh signals of this save, which this program does not act on.</summary>
		public List<long> ListSignalNums { get; }

		public TaskAnswer(Task task,long nextTaskNum,long ownInboxTaskNum,List<long> listSignalNums) {
			Task=task;
			NextTaskNum=nextTaskNum;
			OwnInboxTaskNum=ownInboxTaskNum;
			ListSignalNums=listSignalNums;
		}
	}

	///<summary>What a change of a task does beside the fields.</summary>
	public sealed class TaskChangeOptions {
		///<summary>The version of the task as it was, when the API brought it; "": it is read before the save.</summary>
		public string ETagShown { get; set; }="";
		///<summary>More lists it is sent to: a copy in each.</summary>
		public List<long> ListTaskListNumsCopyTo { get; set; }=new List<long>();
		///<summary>It was sent or replied to: its readers are told again.</summary>
		public bool IsNotify { get; set; }
		///<summary>Notes were added, changed or deleted while the window was open (KeepDone): the task's history gets one entry for all of them.</summary>
		public bool IsNotesChanged { get; set; }
		public bool IsMarkRead { get; set; }
		public bool IsMarkUnread { get; set; }
		///<summary>The finished time was typed; otherwise a task finished now gets now.</summary>
		public bool IsDateTimeFinishedTyped { get; set; }
		public TaskChangeReason Reason { get; set; }
	}

	public enum TaskChangeReason {
		None,
		///<summary>Cut from its list and pasted into another.</summary>
		Cut,
		///<summary>Moved to the user's own inbox.</summary>
		SentToMe,
	}

	public enum TaskLoggedAction {
		///<summary>A reminder popped up.</summary>
		ReminderShown,
		///<summary>The task's text was copied.</summary>
		Copied,
	}

	public static class TaskSaves {
		public const string What="task";
		public const string CodeAltered="task_altered";
		private const string _pathName="TaskNum";
		private static readonly TimeSpan _timeoutMark=TimeSpan.FromSeconds(10);

		///<summary>What nobody waits for: a line in the security log, a mark as a window closes.</summary>
		public static BackgroundSaves Background { get; set; }=new BackgroundSaves();

		#region Added
		///<summary>Files a new task by the signed-in user, with what was added to it in its window. saved: the window. task gets its number and is as it was stored.</summary>
		public static TaskAnswer Create(object saved,Task task,List<TaskNote> listTaskNotes,List<TaskAttachment> listTaskAttachments,List<long> listTaskListNumsCopyTo,
			bool isMarkUnread)
		{
			task.Descript=TypedNotes.OfTask(task.Descript,null,task);
			task.DescriptOverride=TypedNotes.OfTask(task.DescriptOverride,null,task);
			listTaskNotes.ForEach(x => x.Note=TypedNotes.OfTask(x.Note,null,task));
			foreach(TaskAttachment taskAttachment in listTaskAttachments) {
				taskAttachment.Description=TypedNotes.OfTask(taskAttachment.Description,null,task);
				taskAttachment.TextValue=TypedNotes.OfTask(taskAttachment.TextValue,null,task);
			}
			JsonObject body=TaskCalls.ToCreate(task);
			body.Remove(nameof(Task.ReminderGroupId));//the API makes it
			if(body[nameof(Task.DateTimeFinished)]==null) {
				body.Remove(nameof(Task.DateTimeFinished));//a done one gets now
			}
			if(task.PriorityDefNum==0) {
				body[nameof(Task.PriorityDefNum)]=0;//none; left out it would get the practice's default
			}
			if(listTaskNotes.Count>0) {
				body["Notes"]=new JsonArray(listTaskNotes.Select(x => (JsonNode?)TaskCalls.ToBody(x,TaskTables.TaskNote.Fields.Where(y => y.Column.Name==nameof(TaskNote.Note)
					|| y.Column.Name==nameof(TaskNote.DateTimeNote)))).ToArray());
			}
			if(listTaskAttachments.Count>0) {
				body["Attachments"]=new JsonArray(listTaskAttachments.Select(x => (JsonNode?)new JsonObject { ["Description"]=x.Description,["DocNum"]=SetupListCalls.ToKey(x.DocNum),
					["TextValue"]=x.TextValue??"" }).ToArray());
			}
			PutCopies(body,listTaskListNumsCopyTo);
			if(isMarkUnread) {
				body["MarkUnread"]=true;
			}
			return Take(TaskCalls.Save<JsonObject>(saved,ApiOperations.CreateTask,body,isCreating:true).Value!,ApiOperations.CreateTask,task);
		}

		private static void PutCopies(JsonObject body,List<long> listTaskListNumsCopyTo) {
			if(listTaskListNumsCopyTo.Count>0) {
				body["CopyToTaskListNums"]=new JsonArray(listTaskListNumsCopyTo.Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
		}

		///<summary>Pastes a copy of the task, as it is now, where taskThere says: its list, date, date type and whether it repeats. taskClip: the clipboard's task, so that the same paste after an answer that
		///never came makes no second copy.</summary>
		public static TaskAnswer Copy(Task taskClip,Task taskThere) {
			JsonObject body=new JsonObject { ["TaskListNum"]=SetupListCalls.ToKey(taskThere.TaskListNum),
				["DateTask"]=taskThere.DateTask.Year<1880 ? null : taskThere.DateTask.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
				["DateType"]=taskThere.DateType.ToString(),["IsRepeating"]=taskThere.IsRepeating };
			return Take(TaskCalls.Save<JsonObject>(taskClip,ApiOperations.CopyTask,body,TaskCalls.Path(_pathName,taskClip.TaskNum)).Value!,ApiOperations.CopyTask,null);
		}
		#endregion Added

		#region Changed
		///<summary>Saves what differs between the task and the one the window loaded, with what options say. saved: the window or the row of the click. Returns null when there was
		///nothing to save. Refused in the program's words (textAltered for others), with nothing written, when anybody changed the task since. task is as it was stored then.
		///</summary>
		public static TaskAnswer? Update(object saved,Task task,Task taskOld,TaskChangeOptions? options=null,string textAltered="") {
			options??=new TaskChangeOptions();
			task.Descript=TypedNotes.OfTask(task.Descript,() => taskOld.Descript,task);
			task.DescriptOverride=TypedNotes.OfTask(task.DescriptOverride,() => taskOld.DescriptOverride,task);
			List<ApiRowField> listChanged=TaskCalls.GetChanged(task,taskOld);
			listChanged.RemoveAll(x => x.Column.Name==nameof(Task.ReminderGroupId));//the API makes it, and takes it away with the type
			bool isFinishing=task.TaskStatus==TaskStatusEnum.Done && taskOld.TaskStatus!=TaskStatusEnum.Done;
			bool isReopening=task.TaskStatus!=TaskStatusEnum.Done && taskOld.TaskStatus==TaskStatusEnum.Done;
			if(isReopening || (isFinishing && !options.IsDateTimeFinishedTyped)) {
				listChanged.RemoveAll(x => x.Column.Name==nameof(Task.DateTimeFinished));//none, or now
			}
			if(options.Reason==TaskChangeReason.Cut) {
				listChanged.RemoveAll(x => x.Column.Name==nameof(Task.FromNum));//the reason says it
			}
			JsonObject body=TaskCalls.ToBody(task,listChanged);
			PutCopies(body,options.ListTaskListNumsCopyTo);
			foreach((string name,bool value) in new[] { ("Notify",options.IsNotify),("NotesChanged",options.IsNotesChanged),("MarkRead",options.IsMarkRead),("MarkUnread",options.IsMarkUnread) }) {
				if(value) {
					body[name]=true;
				}
			}
			if(options.Reason!=TaskChangeReason.None) {
				body["Reason"]=options.Reason.ToString();
			}
			if(body.Count==0) {
				return null;
			}
			if(textAltered=="") {
				textAltered=Lans.g("Tasks","Not allowed to save changes because the task has been altered by someone else.");
			}
			try {
				return Take(TaskCalls.Save<JsonObject>(saved,ApiOperations.UpdateTask,body,TaskCalls.Path(_pathName,task.TaskNum),() => ReadETag(task.TaskNum,taskOld),
					eTagShown:options.ETagShown).Value!,ApiOperations.UpdateTask,task);
			}
			catch(ApiException ex) when(ex is ApiPreconditionFailedException || ex.Status==404) {
				throw TaskCalls.MakeRefused(ApiOperations.UpdateTask,412,CodeAltered,textAltered,ex);
			}
		}

		///<summary>The ETag of the task, which must be as the window loaded it when taskOld is given.</summary>
		private static string ReadETag(long taskNum,Task? taskOld) {
			ApiOperation apiOperation=ApiOperations.GetTask;
			ApiResponse<JsonObject> apiResponse=TaskCalls.Read<JsonObject>(apiOperation,TaskCalls.Path(_pathName,taskNum));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			if(taskOld!=null && !TaskCalls.IsSame(TaskCalls.ToRow<Task>(apiResponse.Value!,apiOperation),taskOld)) {
				throw TaskCalls.MakeChangedElsewhere(ApiOperations.UpdateTask,What);
			}
			return apiResponse.ETag;
		}

		///<summary>Marks a task done from a list, unless anybody changed it since the list was read. One that is done already loses its marks. task is as it was stored then.</summary>
		public static TaskAnswer Finish(Task task) {
			if(task.TaskStatus==TaskStatusEnum.Done) {
				return Take(TaskCalls.Save<JsonObject>(task,ApiOperations.FinishTask,new JsonObject(),TaskCalls.Path(_pathName,task.TaskNum)).Value!,ApiOperations.FinishTask,task);
			}
			Task taskDone=task.Copy();
			taskDone.TaskStatus=TaskStatusEnum.Done;
			TaskAnswer taskAnswer=Update(task,taskDone,task)!;
			TakeStored(task,taskAnswer.Task);
			return taskAnswer;
		}

		///<summary>Whatever anybody changed in it since. isNotesChanged: as TaskChangeOptions has it, for a window that deletes the task.</summary>
		public static void Delete(long taskNum,bool isNotesChanged=false) {
			TaskCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteTask,null,TaskCalls.Path(_pathName,taskNum),() => ReadETag(taskNum,null),what:What,
				query:isNotesChanged ? ((string,string)?)("NotesChanged","true") : null);
		}

		///<summary>The task's window closed without Save after its notes were changed: the history gets its one entry. The notes are stored already, and their readers told.
		///Nothing of the task itself changes, whoever changed it since. In the background; without an answer it is sent again for up to a day while the program runs.</summary>
		public static void CloseNotes(long taskNum) {
			object saved=new object();
			JsonObject body=new JsonObject { ["NotesChanged"]=true };
			void Send() {
				for(int i=0;;i++) {
					try {
						TaskCalls.Save<JsonObject>(saved,ApiOperations.UpdateTask,body.DeepClone().AsObject(),TaskCalls.Path(_pathName,taskNum),() => ReadETag(taskNum,null),timeout:_timeoutMark,
							isBackground:true);
						return;
					}
					catch(ApiPreconditionFailedException) when(i<3) {
						continue;//changed between the read and the save, and it does not matter
					}
				}
			}
			Background.Run(() => {
				try {
					Send();
				}
				catch(ApiUnavailableException ex) {
					ApiLog.Write("MA-ROUTE-TASKS: the history of a task's notes has no entry yet: "+ex.ToLogLine());
					System.Threading.Tasks.Task.Run(() => AlertSaves.SendLaterAsync(Send,"the history of a task's notes"));
				}
			});
		}
		#endregion Changed

		#region Marks and lines
		///<summary>The user has read it. Null when there is nothing to take away: it is a reminder due later, or lies in someone else's inbox and is not unread for the user. task is
		///as it was stored then.</summary>
		public static TaskAnswer? MarkRead(Task task) {
			try {
				return Take(TaskCalls.Save<JsonObject>(new object(),ApiOperations.MarkTaskRead,new JsonObject(),TaskCalls.Path(_pathName,task.TaskNum),timeout:_timeoutMark).Value!,
					ApiOperations.MarkTaskRead,task);
			}
			catch(ApiException ex) when(ex.Code=="future_reminder" || ex.Code=="others_inbox") {
				return null;
			}
		}

		///<summary>Where new is the task's status, shared by all: a new task becomes viewed, unless anybody changed it since the list was read. The user's own mark stays.
		///</summary>
		public static TaskAnswer MarkViewed(Task task,Task taskOld) {
			try {
				ReadETag(task.TaskNum,taskOld);
				return Take(TaskCalls.Save<JsonObject>(new object(),ApiOperations.MarkTaskRead,new JsonObject { ["Only"]="Status" },TaskCalls.Path(_pathName,task.TaskNum),timeout:_timeoutMark).Value!,
					ApiOperations.MarkTaskRead,task);
			}
			catch(ApiException ex) when(ex is ApiPreconditionFailedException || ex.Status==404) {
				throw TaskCalls.MakeRefused(ApiOperations.MarkTaskRead,412,CodeAltered,
					Lans.g("Tasks","Not allowed to save changes because the task has been altered by someone else."),ex);
			}
		}

		///<summary>Where new is the task's status, shared by all: takes away the user's own mark, and leaves the status.</summary>
		public static void TakeOwnMark(Task task,bool isBackground=false) {
			if(task.TaskNum==0) {
				return;
			}
			long taskNum=task.TaskNum;
			void Send() {
				TaskCalls.Save<JsonObject>(new object(),ApiOperations.MarkTaskRead,new JsonObject { ["Only"]="Mark" },TaskCalls.Path(_pathName,taskNum),timeout:_timeoutMark,isBackground:isBackground);
			}
			if(isBackground) {
				Background.Run(Send);
				return;
			}
			Send();
		}

		///<summary>In the background; a failure is noted in the log.</summary>
		public static void LogAction(long taskNum,TaskLoggedAction taskLoggedAction) {
			Background.Run(() => TaskCalls.Save<ApiEmpty>(new object(),ApiOperations.LogTaskAction,new JsonObject { ["Action"]=taskLoggedAction.ToString() },
				TaskCalls.Path(_pathName,taskNum),isBackground:true));
		}
		#endregion Marks and lines

		#region Notes
		///<summary>The task's window is open: the note is stored and logged, the readers of a task that is not done are told, a done one stays done and tells nobody, and the history gets no entry; the window makes it as it closes,
		///with TaskChangeOptions.IsNotesChanged.</summary>
		private static void PutKeepDone(JsonObject body,bool isKeptDone) {
			if(isKeptDone) {
				body["KeepDone"]=true;
			}
		}

		///<summary>Adds a note, which gets its number and time. isReturnedCall: started by Send to Me and Go To. isKeptDone: PutKeepDone.</summary>
		public static TaskAnswer AddNote(TaskNote taskNote,bool isReturnedCall=false,bool isKeptDone=false) {
			taskNote.Note=TypedNotes.OfTask(taskNote.Note,null,taskNote.TaskNum);
			JsonObject body=new JsonObject { ["TaskNum"]=taskNote.TaskNum,["Note"]=taskNote.Note };
			if(isReturnedCall) {
				body["Reason"]="ReturnedCall";
			}
			PutKeepDone(body,isKeptDone);
			return TakeNote(taskNote,TaskCalls.Save<JsonObject>(taskNote,ApiOperations.CreateTaskNote,body,isCreating:true).Value!,ApiOperations.CreateTaskNote);
		}

		///<summary>Changes a note's text or date, unless someone else did since it was loaded (taskNoteOld).</summary>
		public static TaskAnswer? UpdateNote(TaskNote taskNote,TaskNote taskNoteOld,bool isKeptDone=false) {
			taskNote.Note=TypedNotes.OfTask(taskNote.Note,() => taskNoteOld.Note,taskNote.TaskNum);
			JsonObject body=TaskCalls.ToBody(taskNote,TaskCalls.GetChanged(taskNote,taskNoteOld));
			if(body.Count==0) {
				return null;
			}
			PutKeepDone(body,isKeptDone);
			ApiOperation apiOperation=ApiOperations.UpdateTaskNote;
			return TakeNote(taskNote,TaskCalls.Save<JsonObject>(taskNote,apiOperation,body,TaskCalls.Path("TaskNoteNum",taskNote.TaskNoteNum),
				() => ReadRowETag(ApiOperations.GetTaskNote,taskNote.TaskNoteNum,taskNoteOld,"task note"),what:"task note").Value!,apiOperation);
		}

		///<summary>Returns the task as it is after the delete.</summary>
		public static TaskAnswer DeleteNote(TaskNote taskNote,bool isKeptDone=false) {
			TaskCalls.Save<ApiEmpty>(taskNote,ApiOperations.DeleteTaskNote,null,TaskCalls.Path("TaskNoteNum",taskNote.TaskNoteNum),
				() => ReadRowETag<TaskNote>(ApiOperations.GetTaskNote,taskNote.TaskNoteNum,null,"task note"),what:"task note",query:isKeptDone ? ((string,string)?)("KeepDone","true") : null);
			ApiOperation apiOperation=ApiOperations.GetTask;
			return new TaskAnswer(TaskCalls.ToRow<Task>(TaskCalls.Read<JsonObject>(apiOperation,TaskCalls.Path(_pathName,taskNote.TaskNum)).Value!,apiOperation),0,0,
				new List<long>());
		}

		private static TaskAnswer TakeNote(TaskNote taskNote,JsonObject jsonObjectAnswer,ApiOperation apiOperation) {
			TaskNote taskNoteStored=TaskCalls.ToRow<TaskNote>(jsonObjectAnswer,apiOperation);
			taskNote.TaskNoteNum=taskNoteStored.TaskNoteNum;
			taskNote.DateTimeNote=taskNoteStored.DateTimeNote;
			if(!(jsonObjectAnswer["Task"] is JsonObject jsonObjectTask)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Task");
			}
			return Take(jsonObjectTask,apiOperation,null);
		}

		///<summary>The ETag of a row, which must be as rowOld when that is given.</summary>
		private static string ReadRowETag<T>(ApiOperation apiOperation,long key,T? rowOld,string what) where T:TableBase {
			ApiResponse<JsonObject> apiResponse=TaskCalls.Read<JsonObject>(apiOperation,TaskCalls.Path(TaskTables.Get<T>().Key,key));
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			if(rowOld!=null && !TaskCalls.IsSame(TaskCalls.ToRow<T>(apiResponse.Value!,apiOperation),rowOld)) {
				throw TaskCalls.MakeChangedElsewhere(apiOperation,what);
			}
			return apiResponse.ETag;
		}
		#endregion Notes

		#region Attachments
		///<summary>Adds an attachment, whose document, when it has one, gets its description. saved: the window's own attachment.</summary>
		public static void AddAttachment(object saved,TaskAttachment taskAttachment) {
			taskAttachment.Description=TypedNotes.OfTask(taskAttachment.Description,null,taskAttachment.TaskNum);
			taskAttachment.TextValue=TypedNotes.OfTask(taskAttachment.TextValue,null,taskAttachment.TaskNum);
			ApiOperation apiOperation=ApiOperations.CreateTaskAttachment;
			taskAttachment.TaskAttachmentNum=TaskCalls.ToRow<TaskAttachment>(TaskCalls.Save<JsonObject>(saved,apiOperation,TaskCalls.ToCreate(taskAttachment),
				isCreating:true).Value!,apiOperation).TaskAttachmentNum;
		}

		///<summary>The same for a changed one. Its description is always sent; one that did not change writes nothing, so a description that the document got in Imaging since stays (api-tasks-commlog.md, section
		///9, 55).</summary>
		public static void UpdateAttachment(TaskAttachment taskAttachment,TaskAttachment taskAttachmentOld) {
			taskAttachment.Description=TypedNotes.OfTask(taskAttachment.Description,() => taskAttachmentOld.Description,taskAttachment.TaskNum);
			taskAttachment.TextValue=TypedNotes.OfTask(taskAttachment.TextValue,() => taskAttachmentOld.TextValue,taskAttachment.TaskNum);
			JsonObject body=TaskCalls.ToBody(taskAttachment,TaskCalls.GetChanged(taskAttachment,taskAttachmentOld));
			body[nameof(TaskAttachment.Description)]=taskAttachment.Description;
			TaskCalls.Save<JsonObject>(taskAttachment,ApiOperations.UpdateTaskAttachment,body,TaskCalls.Path("TaskAttachmentNum",taskAttachment.TaskAttachmentNum),
				() => ReadRowETag(ApiOperations.GetTaskAttachment,taskAttachment.TaskAttachmentNum,taskAttachmentOld,"attachment"),what:"attachment");
		}

		public static void DeleteAttachment(long taskAttachmentNum) {
			TaskCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteTaskAttachment,null,TaskCalls.Path("TaskAttachmentNum",taskAttachmentNum),
				() => ReadRowETag<TaskAttachment>(ApiOperations.GetTaskAttachment,taskAttachmentNum,null,"attachment"),what:"attachment");
		}
		#endregion Attachments

		#region Answers
		///<summary>task, when given, is the caller's and gets every column as it was stored.</summary>
		private static TaskAnswer Take(JsonObject jsonObject,ApiOperation apiOperation,Task? task) {
			Task taskStored=TaskCalls.ToRow<Task>(jsonObject,apiOperation);
			taskStored.IsUnread=jsonObject["IsUnread"] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isUnread) && isUnread;
			if(task!=null) {
				TakeStored(task,taskStored);
			}
			return new TaskAnswer(taskStored,GetLong(jsonObject["NextTaskNum"]),GetLong(jsonObject["OwnInboxTaskNum"]),TaskCalls.TakeSignals(jsonObject));
		}

		private static void TakeStored(Task task,Task taskStored) {
			foreach(ApiRowField apiRowField in TaskTables.Task.Fields) {
				apiRowField.FieldInfo.SetValue(task,apiRowField.FieldInfo.GetValue(taskStored));
			}
			task.IsUnread=taskStored.IsUnread;
			task.IsNew=false;
		}

		private static long GetLong(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out long value) ? value : 0;
		}
		#endregion Answers
	}
}
