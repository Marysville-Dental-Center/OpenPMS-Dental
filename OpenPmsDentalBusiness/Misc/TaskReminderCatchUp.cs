// CATCHUP-PROG (docs/specs/catch-up-program.md, section 3): which task reminders the main window pops up on each signal pass, so a reminder
// that came due while the computer was idle pops up once when it is active again, and no reminder pops up twice for the same due time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>Keeps how far the reminders have been checked (the mark). The first pass after sign-in (Start) pops up every due reminder still
	///New or unread, as Open Dental's does; each later pass (GetDue) takes the reminders due after the mark: one due within the last signal
	///interval as before, one due earlier (no pass ran then, the computer was idle) only while it is still New or unread. One instance per main
	///window; used on the UI thread only.</summary>
	public sealed class TaskReminderCatchUp {
		private DateTime? _dateTimeCheckedThrough;
		private readonly HashSet<(long TaskNum,DateTime DateTimeEntry)> _hashSetShown=new HashSet<(long TaskNum,DateTime DateTimeEntry)>();

		///<summary>The time through which reminders have been checked; null before the first pass.</summary>
		public DateTime? CheckedThrough {
			get {
				return _dateTimeCheckedThrough;
			}
		}

		///<summary>True when the reminder still asks for attention: unread for this user when new tasks are tracked by user, otherwise New. The test
		///the first pass after sign-in uses.</summary>
		public static bool IsNewForUser(Task task,bool isTrackedByUser) {
			if(isTrackedByUser) {
				return task.IsUnread;
			}
			return task.TaskStatus==TaskStatusEnum.New;
		}

		///<summary>The first pass after sign-in (or a user change): the caller popped up listTasksShown; the mark becomes dateTimeNow.</summary>
		public void Start(DateTime dateTimeNow,IEnumerable<Task> listTasksShown) {
			_hashSetShown.Clear();
			foreach(Task task in listTasksShown) {
				_hashSetShown.Add((task.TaskNum,task.DateTimeEntry));
			}
			_dateTimeCheckedThrough=dateTimeNow;
		}

		///<summary>A later pass: the reminders to pop up now, and the mark moves to dateTimeNow. A reminder is due when its DateTimeEntry is after
		///the mark and not after dateTimeNow. One due within the last intervalSeconds pops up as before; one due earlier (missed while idle) only when
		///funcRefresh (the reminders as the database has them now, by TaskNum; null keeps listReminders' copies) still has it New or unread and due.
		///A reminder already handed out for the same due time is never handed out again.</summary>
		public List<Task> GetDue(List<Task> listReminders,DateTime dateTimeNow,int intervalSeconds,bool isTrackedByUser,
			Func<List<long>,List<Task>>? funcRefresh=null)
		{
			DateTime dateTimeWindowStart=dateTimeNow.AddSeconds(-Math.Max(intervalSeconds,0));
			DateTime dateTimeMark=_dateTimeCheckedThrough ?? dateTimeWindowStart;
			if(dateTimeMark>dateTimeNow) {//The clock went back: check the regular window only.
				dateTimeMark=dateTimeWindowStart;
			}
			_dateTimeCheckedThrough=dateTimeNow;
			List<Task> listDue=listReminders.Where(x => x.DateTimeEntry>dateTimeMark && x.DateTimeEntry<=dateTimeNow
				&& !_hashSetShown.Contains((x.TaskNum,x.DateTimeEntry))).ToList();
			List<Task> listInWindow=listDue.FindAll(x => x.DateTimeEntry>=dateTimeWindowStart);
			List<Task> listMissed=listDue.FindAll(x => x.DateTimeEntry<dateTimeWindowStart);
			if(listMissed.Count>0 && funcRefresh!=null) {
				List<long> listTaskNumsMissed=listMissed.Select(x => x.TaskNum).ToList();
				List<Task> listRefreshed=funcRefresh(listTaskNumsMissed)??new List<Task>();
				listMissed=listRefreshed.Where(x => listTaskNumsMissed.Contains(x.TaskNum) && x.DateTimeEntry<=dateTimeNow
					&& !_hashSetShown.Contains((x.TaskNum,x.DateTimeEntry))).GroupBy(x => x.TaskNum).Select(x => x.First()).ToList();
			}
			listMissed=listMissed.FindAll(x => IsNewForUser(x,isTrackedByUser));
			List<Task> listResult=listMissed.Concat(listInWindow).OrderBy(x => x.DateTimeEntry).ToList();
			for(int i=0;i<listResult.Count;i++) {
				_hashSetShown.Add((listResult[i].TaskNum,listResult[i].DateTimeEntry));
			}
			return listResult;
		}
	}
}
