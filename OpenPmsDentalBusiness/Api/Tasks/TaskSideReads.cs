// READS-TASKS, piece B5 (docs/port-notes/READS-TASKS.md, section 3 and part 6): what the windows beside the Tasks area ask the OpenPMS API for: a search, the tasks of an appointment, and every task list.
// Each is asked for once, when its window needs it, and nothing is followed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskSideReads {
		///<summary>What Search shows with "limit" on.</summary>
		public const int SearchLimit=50;
		///<summary>The most that one call gives.</summary>
		private const int SEARCH_PAGE=1000;
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);
		///<summary>It looks through the text of all tasks.</summary>
		private static readonly TimeSpan _timeoutSearch=TimeSpan.FromSeconds(120);

		///<summary>Newest first. isLimited: the first 50, else all, page by page. Throws ApiException; status 422 with task_list_not_found when no list has that name.</summary>
		public static async System.Threading.Tasks.Task<List<TaskSearchHit>> SearchAsync(TaskSearch taskSearch,bool isLimited,CancellationToken cancellationToken) {
			taskSearch.Limit=isLimited ? SearchLimit : SEARCH_PAGE;
			taskSearch.Offset=0;
			List<TaskSearchHit> listHits=new List<TaskSearchHit>();
			while(true) {
				JsonObject jsonObject=await ReadAsync(TaskSearchReads.ToCall(taskSearch),_timeoutSearch,cancellationToken).ConfigureAwait(false);
				List<TaskSearchHit> listPage=TaskSearchReads.Read(jsonObject,out bool hasMore);
				listHits.AddRange(listPage);
				if(isLimited || !hasMore || listPage.Count==0) {
					break;
				}
				taskSearch.Offset+=listPage.Count;
			}
			//A task that was made between two pages moves the rest on by one, so one can come twice. The pages stand by what was found, the rows of one page by the task's own time.
			return listHits.DistinctBy(x => x.TaskNum).OrderByDescending(x => x.DateTimeOriginal==DateTime.MinValue ? x.DateTimeEntry : x.DateTimeOriginal).ToList();
		}

		///<summary>All tasks about the appointment, done ones too, newest first. Throws ApiException.</summary>
		public static async System.Threading.Tasks.Task<IReadOnlyList<TaskViewRow>> ReadAppointmentAsync(long aptNum,CancellationToken cancellationToken) {
			TaskViewQuestion taskViewQuestion=new TaskViewQuestion { Tab=TaskViewTab.Appointment,AptNum=aptNum };
			return TaskViewAnswer.Read(await ReadAsync(taskViewQuestion.ToCall(),_timeout,cancellationToken).ConfigureAwait(false)).Tasks;
		}

		///<summary>Every task list. Throws ApiException.</summary>
		public static async System.Threading.Tasks.Task<TaskListTreeAnswer> ReadTreeAsync(CancellationToken cancellationToken) {
			return TaskListTreeAnswer.Read(await ReadAsync(TaskListTreeAnswer.ToCall(),_timeout,cancellationToken).ConfigureAwait(false));
		}

		private static async System.Threading.Tasks.Task<JsonObject> ReadAsync(ApiCall apiCall,TimeSpan timeout,CancellationToken cancellationToken) {
			apiCall.Timeout=timeout;
			apiCall.CancellationToken=cancellationToken;
			return (await TaskCalls.GetSession().SendAsync<JsonObject>(apiCall).ConfigureAwait(false)).Value!;
		}
	}
}
