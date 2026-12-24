// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 5): the operations the tasks, commlogs and alerts area calls, which the server must list all before the area
// is served, and its feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/tasks";
		public const string FeatureTasksCommlogArea="TasksCommlogArea";

		private static readonly ApiOperation[] _arrayOperations=new[] {
			//Commlogs
			ApiOperations.GetCommlog,ApiOperations.CreateCommlog,ApiOperations.CreateCommlogs,ApiOperations.UpdateCommlog,ApiOperations.DeleteCommlog,
			ApiOperations.UndoRecallCommlogs,
			//Alerts, staff messages and the maintenance checks
			ApiOperations.CreateAlertItem,ApiOperations.DeleteAlertItems,ApiOperations.MarkAlertItemsRead,ApiOperations.GetAlertCategory,ApiOperations.SaveAlertCategory,
			ApiOperations.CopyAlertCategory,ApiOperations.DeleteAlertCategory,ApiOperations.ReplaceAlertSubs,ApiOperations.CreateSigMessage,ApiOperations.AckSigMessages,
			ApiOperations.AckSigMessageButton,ApiOperations.RunTasksMaintenanceCheck,ApiOperations.CleanNotesWhiteSpace,ApiOperations.CleanInvalidCharacters,
			//Tasks, their notes and attachments
			ApiOperations.GetMyTasks,
			ApiOperations.GetTask,ApiOperations.CreateTask,ApiOperations.UpdateTask,ApiOperations.FinishTask,ApiOperations.CopyTask,ApiOperations.DeleteTask,
			ApiOperations.MarkTaskRead,ApiOperations.LogTaskAction,ApiOperations.GetTaskNote,ApiOperations.CreateTaskNote,ApiOperations.UpdateTaskNote,ApiOperations.DeleteTaskNote,
			ApiOperations.GetTaskAttachment,ApiOperations.CreateTaskAttachment,ApiOperations.UpdateTaskAttachment,ApiOperations.DeleteTaskAttachment,
			//Lists, subscriptions, the older repeating tasks, history
			ApiOperations.GetTaskList,ApiOperations.CreateTaskList,ApiOperations.UpdateTaskList,ApiOperations.MoveTaskList,ApiOperations.ArchiveTaskList,
			ApiOperations.UnarchiveTaskList,ApiOperations.DeleteTaskList,ApiOperations.ListTaskSubscriptions,ApiOperations.GetTaskSubscription,ApiOperations.CreateTaskSubscription,
			ApiOperations.DeleteTaskSubscription,ApiOperations.RefreshDatedTasks,ApiOperations.DeleteTaskHistory,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Select(x => x.OperationId).ToArray();
	}
}
