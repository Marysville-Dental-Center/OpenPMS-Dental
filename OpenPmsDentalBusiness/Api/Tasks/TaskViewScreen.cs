// READS-TASKS, piece B3 (docs/port-notes/READS-TASKS.md, 1.6 to 1.8 and part 6): a tab or a list of the Tasks area as an open screen: it follows the events, a save of the area answers with it, and
// the pages after the first are read when somebody asks for them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskViewScreen {
		///<summary>The sign-in's stream, null without a session. Tests set their own.</summary>
		public static Func<ApiEventStream?> FuncGetEvents { get; set; }=ApiConnection.GetEvents;

		///<summary>Not started. actionNoAnswer: on any thread, after each question that brought nothing. isByHand: events are not followed, it is asked by Refresh, by the area's own saves and once a
		///day (the preference EnterpriseManualRefreshMainTaskLists).</summary>
		public static ApiScreenRefresh<TaskViewAnswer> Create(TaskViewQuestion taskViewQuestion,long userNum,Action<TaskViewAnswer> actionDraw,Action<Action> actionInvoke,Action<Exception> actionNoAnswer,
			bool isByHand,TimeProvider timeProvider)
		{
			return TaskScreens.Create("Tasks",ApiOperations.GetTaskView.ChangedBy!,taskViewQuestion.ToCall,TaskViewAnswer.ToScreen,
				new ApiScreenScope().WithRequest(taskViewQuestion.ToQuery().Select(x => x.Key),userNumCaller:userNum),actionDraw,actionInvoke,actionNoAnswer,isByHand ? null : FuncGetEvents(),
				isByHand ? TimeSpan.FromDays(1) : TimeSpan.FromHours(1),timeProvider);//a reminder of the user's own comes in at its time (UserControlTasks.RefreshForReminders)
		}

		///<summary>The tasks after the first countShown. Throws ApiException.</summary>
		public static async System.Threading.Tasks.Task<TaskViewAnswer> ReadAfterAsync(TaskViewQuestion taskViewQuestion,int countShown) {
			ApiScreenAnswer<TaskViewAnswer> apiScreenAnswer=await TaskScreens.ReadAsync(taskViewQuestion.After(countShown).ToCall(),TaskViewAnswer.ToScreen,new ApiScreenQuestion(false,ApiScreenWhy.Person),CancellationToken.None).ConfigureAwait(false);
			return apiScreenAnswer.Body!;
		}
	}

	///<summary>What the open screens of the tasks have in common: Tasks area, Edit Task.</summary>
	internal static class TaskScreens {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);

		///<summary>Not started. actionNoAnswer: on any thread, after each question that brought nothing. apiEventStream null: no events are followed.</summary>
		internal static ApiScreenRefresh<TBody> Create<TBody>(string name,ApiChangedBy apiChangedBy,Func<ApiCall> funcCall,Func<ApiAsOf,JsonObject?,string,ApiScreenAnswer<TBody>> funcToScreen,
			ApiScreenScope apiScreenScope,Action<TBody> actionDraw,Action<Action> actionInvoke,Action<Exception> actionNoAnswer,ApiEventStream? apiEventStream,TimeSpan gapForClock,TimeProvider timeProvider)
			where TBody:class
		{
			apiEventStream??=new ApiEventStream((x,y) => throw new InvalidOperationException("This stream is never started."),timeProvider,isPosition:true);
			ApiScreenDescription apiScreenDescription=new ApiScreenDescription(name,apiChangedBy,apiScreenScope,ApiConnection.GetPracticeTime()?.TimeZone??TimeZoneInfo.Local) { GapForClock=gapForClock };
			return new ApiScreenRefresh<TBody>(apiScreenDescription,async (apiScreenQuestion,cancellationToken) => {
				try {
					return await ReadAsync(funcCall(),funcToScreen,apiScreenQuestion,cancellationToken).ConfigureAwait(false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException) && !cancellationToken.IsCancellationRequested) {
					actionNoAnswer(ex);
					throw;
				}
			},actionDraw,actionInvoke,apiEventStream,timeProvider,null,new ApiScreenInSaves<TBody>(ApiNamedScreen.Of(funcCall(),typeof(JsonObject)),
				x => x.AsOf==null ? null : funcToScreen(x.AsOf.Value,x.GetValue<JsonObject>(),x.ETag)));
		}

		///<summary>Throws ApiException.</summary>
		internal static async System.Threading.Tasks.Task<ApiScreenAnswer<TBody>> ReadAsync<TBody>(ApiCall apiCall,Func<ApiAsOf,JsonObject?,string,ApiScreenAnswer<TBody>> funcToScreen,
			ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) where TBody:class
		{
			apiCall.Timeout=_timeout;
			apiCall.IsBackground=apiScreenQuestion.Why==ApiScreenWhy.ByItself;
			apiCall.CancellationToken=cancellationToken;
			if(apiScreenQuestion.ETag!="" && apiCall.Operation.Method=="GET") {//a search is asked for as a whole each time: only a GET takes the version of what is shown
				apiCall.IfNoneMatch=apiScreenQuestion.ETag;
			}
			ApiResponse<JsonObject> apiResponse=await TaskCalls.GetSession().SendAsync<JsonObject>(apiCall).ConfigureAwait(false);
			return funcToScreen(apiResponse.AsOf!.Value,apiResponse.Value,apiResponse.ETag);
		}
	}
}
