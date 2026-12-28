// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 6): the rows of the tasks and commlogs area as the OpenPMS API has them. tools/api-client/rows.txt does not
// describe them, because their saves are operations of their own; reading an answer and comparing a row work as for every other table (Rows.ApiRowValues).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskTables {
		private const ApiRowUse BOTH=ApiRowUse.Create|ApiRowUse.Update;

		public static ApiRowTable Commlog { get; }=new ApiRowTable(typeof(Commlog),"commlog","/commlogs","CommlogNum",new[] {
				new ApiRowColumn("CommlogNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("PatNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("CommDateTime",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("CommType",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("Note",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Mode_",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<CommItemMode>()),
				new ApiRowColumn("SentOrReceived",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<CommSentOrReceived>()),
				new ApiRowColumn("UserNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("Signature",ApiRowKind.Text,BOTH),
				new ApiRowColumn("SigIsTopaz",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("DateTimeEnd",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("CommSource",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<CommItemSource>()),
				new ApiRowColumn("ProgramNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("ReferralNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("CommReferralBehavior",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumCommReferralBehavior>()),
			},get:ApiOperations.GetCommlog,create:ApiOperations.CreateCommlog,update:ApiOperations.UpdateCommlog,delete:ApiOperations.DeleteCommlog);

		public static ApiRowTable Task { get; }=new ApiRowTable(typeof(Task),"task","/tasks","TaskNum",new[] {
				new ApiRowColumn("TaskNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("TaskListNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTask",ApiRowKind.Date,BOTH,isNullable:true),
				new ApiRowColumn("KeyNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("Descript",ApiRowKind.Text,BOTH),
				new ApiRowColumn("TaskStatus",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TaskStatusEnum>()),
				new ApiRowColumn("IsRepeating",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("DateType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TaskDateType>()),
				new ApiRowColumn("FromNum",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
				new ApiRowColumn("ObjectType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TaskObjectType>()),
				new ApiRowColumn("DateTimeEntry",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("UserNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTimeFinished",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("PriorityDefNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("ReminderGroupId",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ReminderType",ApiRowKind.Flags,BOTH,apiRowEnum:EnumOf<TaskReminderType>()),
				new ApiRowColumn("ReminderFrequency",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("DateTimeOriginal",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("SecDateTEdit",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("DescriptOverride",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsReadOnly",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("Category",ApiRowKind.Key,BOTH,isNullable:true),
			},get:ApiOperations.GetTask,create:ApiOperations.CreateTask,update:ApiOperations.UpdateTask,delete:ApiOperations.DeleteTask,
			notServed:new Dictionary<string,string> { ["TriagePosition"]="no window writes it" });

		public static ApiRowTable TaskList { get; }=new ApiRowTable(typeof(TaskList),"tasklist","/tasklists","TaskListNum",new[] {
				new ApiRowColumn("TaskListNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("Descript",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Parent",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),//changed by moveTaskList alone
				new ApiRowColumn("DateTL",ApiRowKind.Date,BOTH,isNullable:true),
				new ApiRowColumn("IsRepeating",ApiRowKind.YesNo,ApiRowUse.Create),//the same
				new ApiRowColumn("DateType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TaskDateType>()),
				new ApiRowColumn("FromNum",ApiRowKind.Key,ApiRowUse.Update,isNullable:true),
				new ApiRowColumn("ObjectType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TaskObjectType>()),
				new ApiRowColumn("DateTimeEntry",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("GlobalTaskFilterType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumTaskFilterType>()),
				new ApiRowColumn("TaskListStatus",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:EnumOf<TaskListStatusEnum>()),
			},get:ApiOperations.GetTaskList,create:ApiOperations.CreateTaskList,update:ApiOperations.UpdateTaskList,delete:ApiOperations.DeleteTaskList);

		public static ApiRowTable TaskNote { get; }=new ApiRowTable(typeof(TaskNote),"tasknote","/tasknotes","TaskNoteNum",new[] {
				new ApiRowColumn("TaskNoteNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("TaskNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
				new ApiRowColumn("UserNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
				new ApiRowColumn("DateTimeNote",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("Note",ApiRowKind.Text,BOTH),
			},get:ApiOperations.GetTaskNote,create:ApiOperations.CreateTaskNote,update:ApiOperations.UpdateTaskNote,delete:ApiOperations.DeleteTaskNote);

		public static ApiRowTable TaskAttachment { get; }=new ApiRowTable(typeof(TaskAttachment),"taskattachment","/taskattachments","TaskAttachmentNum",new[] {
				new ApiRowColumn("TaskAttachmentNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("TaskNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
				new ApiRowColumn("DocNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("TextValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
			},get:ApiOperations.GetTaskAttachment,create:ApiOperations.CreateTaskAttachment,update:ApiOperations.UpdateTaskAttachment,delete:ApiOperations.DeleteTaskAttachment);

		///<summary>A list as getTaskListTree has it.</summary>
		public static ApiRowTable TaskListOfTree { get; }=new ApiRowTable(typeof(TaskList),"tasklist","/tasklists","TaskListNum",TaskList.Columns.Where(x => x.Name!="FromNum").ToArray(),
			notServed:new Dictionary<string,string> { ["FromNum"]="whence a dated list was copied: no window that chooses a list shows it" });

		///<summary>An older version of a task, in getTaskEdit. Never saved.</summary>
		public static ApiRowTable TaskHist { get; }=new ApiRowTable(typeof(TaskHist),"taskhist","/taskhists","TaskHistNum",new[] {
				new ApiRowColumn("TaskHistNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("UserNumHist",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("IsNoteChange",ApiRowKind.YesNo,ApiRowUse.None),
			}.Concat(Task.Columns.Select(x => new ApiRowColumn(x.Name,x.Kind,ApiRowUse.None,x.IsNullable,x.ApiRowEnum))).ToArray(),
			notServed:Task.NotServed);

		public static ApiRowTable Get<T>() where T:TableBase {
			return new[] { Commlog,Task,TaskList,TaskNote,TaskAttachment,TaskHist }.First(x => x.TypeRow==typeof(T));
		}

		///<summary>The specification names the members of these enums as the program does.</summary>
		private static ApiRowEnum EnumOf<T>() where T:struct,Enum {
			return new ApiRowEnum(typeof(T).Name,Enum.GetValues<T>().Select(x => (x.ToString(),Convert.ToInt64(x,CultureInfo.InvariantCulture))).ToArray());
		}
	}
}
