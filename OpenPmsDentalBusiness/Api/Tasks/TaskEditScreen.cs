// READS-TASKS, piece B4 (docs/port-notes/READS-TASKS.md, section 2 and part 6): one task as an open screen. Edit Task and the windows beside it (a note, the attachments) show the same answer, which
// follows the events; their saves answer with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>Everything but the reading itself happens on the window's thread.</summary>
	public sealed class TaskEditScreen:IDisposable {
		private readonly long _taskNum;
		private readonly Action<TaskEditAnswer> _actionDraw;
		private readonly Action<bool,Exception?> _actionNoAnswer;
		private readonly Action<Action> _actionInvoke;
		private readonly ApiScreenRefresh<TaskEditAnswer> _apiScreenRefresh;

		///<summary>The newest one, null until the first came.</summary>
		public TaskEditAnswer? Answer { get; private set; }
		///<summary>The task was deleted. What Answer has stays, and nothing is asked any more.</summary>
		public bool IsGone { get; private set; }

		///<summary>actionDraw: Answer is new. actionNoAnswer: a question brought nothing, and why; true: as the task is gone. actionInvoke: Control.BeginInvoke.</summary>
		public TaskEditScreen(long taskNum,long userNum,Action<TaskEditAnswer> actionDraw,Action<bool,Exception?> actionNoAnswer,Action<Action> actionInvoke,TimeProvider timeProvider) {
			_taskNum=taskNum;
			_actionDraw=actionDraw;
			_actionNoAnswer=actionNoAnswer;
			_actionInvoke=actionInvoke;
			_apiScreenRefresh=TaskScreens.Create("Edit Task",ApiOperations.GetTaskEdit.ChangedBy!,() => TaskEditAnswer.ToCall(_taskNum),TaskEditAnswer.ToScreen,
				new ApiScreenScope().WithRequest(key:taskNum,userNumCaller:userNum),Draw,actionInvoke,TellNoAnswer,TaskViewScreen.FuncGetEvents(),TimeSpan.FromHours(1),timeProvider);
		}

		public void Start() {
			_apiScreenRefresh.Start();
		}

		public void Refresh() {
			_apiScreenRefresh.Refresh();
		}

		///<summary>For the saves made while the window stays open.</summary>
		public ApiSaveScope? BeginSave() => IsGone ? null : ApiSaveScope.For(_apiScreenRefresh);

		public void Dispose() {
			_apiScreenRefresh.Dispose();
		}

		///<summary>The readers or the older versions, asked for once. Throws ApiException.</summary>
		public static async System.Threading.Tasks.Task<TaskEditAnswer> ReadPartAsync(long taskNum,TaskEditParts taskEditParts,CancellationToken cancellationToken) {
			ApiScreenAnswer<TaskEditAnswer> apiScreenAnswer=await TaskScreens.ReadAsync(TaskEditAnswer.ToCall(taskNum,taskEditParts),TaskEditAnswer.ToScreen,
				new ApiScreenQuestion(false,ApiScreenWhy.Person),cancellationToken).ConfigureAwait(false);
			return apiScreenAnswer.Body!;
		}

		private void Draw(TaskEditAnswer taskEditAnswer) {
			Answer=taskEditAnswer;
			_actionDraw(taskEditAnswer);
		}

		///<summary>On any thread.</summary>
		private void TellNoAnswer(Exception? exception) {
			bool isGone=exception is ApiException apiException && apiException.Status==404;
			if(isGone) {
				Dispose();
			}
			try {
				_actionInvoke(() => {
					IsGone|=isGone;
					_actionNoAnswer(isGone,exception);
				});
			}
			catch(InvalidOperationException) {
				ApiLog.Write("READS-TASKS: Edit Task was closed before it could say that nothing came.");
			}
		}
	}
}
