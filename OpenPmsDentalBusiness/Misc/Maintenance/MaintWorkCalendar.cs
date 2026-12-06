// Routine maintenance, round 2 (docs/specs/routine-maintenance-2.md, section 4): which days are work days, so due dates fall on one. No database
// access; MaintWorkDays reads the schedules and the setting.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The practice's work days for maintenance due dates. A day is a work day when it is not a practice holiday and, between the first
	///and the last day that has any open provider or employee schedule, when one is scheduled that day; outside that span (before the schedules
	///start, or past the last day they are entered), when its weekday is in the Work days setting. Immutable.</summary>
	public sealed class MaintWorkCalendar {
		///<summary>How far back a due date may move to find a work day.</summary>
		public const int DAYS_BACK_MAX=31;
		///<summary>How far ahead a work day is looked for (weekday schedules, and "after the last completion" when the day before is covered).</summary>
		public const int DAYS_AHEAD_MAX=366;
		///<summary>The Work days setting's default: Monday to Friday.</summary>
		public const int WEEKDAYS_DEFAULT=2|4|8|16|32;

		private readonly HashSet<DateTime> _setScheduled;
		private readonly HashSet<DateTime> _setHolidays;
		private readonly DateTime _dateFirstScheduled;
		private readonly DateTime _dateLastScheduled;

		///<summary>The Work days setting: weekday bits as in maintitem.Weekdays (Sunday 1 ... Saturday 64).</summary>
		public int Weekdays { get; }

		///<summary>listDatesScheduled: days with an open provider or employee schedule; listDatesHoliday: practice holidays (clinic 0); weekdays: the
		///Work days setting (an empty mask is taken as the default, Monday to Friday).</summary>
		public MaintWorkCalendar(IEnumerable<DateTime>? listDatesScheduled,IEnumerable<DateTime>? listDatesHoliday,int weekdays) {
			_setScheduled=new HashSet<DateTime>((listDatesScheduled??Enumerable.Empty<DateTime>()).Select(x => x.Date));
			_setHolidays=new HashSet<DateTime>((listDatesHoliday??Enumerable.Empty<DateTime>()).Select(x => x.Date));
			_dateFirstScheduled=_setScheduled.Count==0 ? DateTime.MaxValue : _setScheduled.Min();
			_dateLastScheduled=_setScheduled.Count==0 ? DateTime.MinValue : _setScheduled.Max();
			Weekdays=(weekdays & MaintSchedules.WEEKDAYS_ALL)==0 ? WEEKDAYS_DEFAULT : (weekdays & MaintSchedules.WEEKDAYS_ALL);
		}

		///<summary>A calendar from the Work days setting alone (no schedules, no holidays).</summary>
		public static MaintWorkCalendar FromWeekdays(int weekdays) {
			return new MaintWorkCalendar(null,null,weekdays);
		}

		///<summary>True when the date is a work day (see the class).</summary>
		public bool IsWorkDay(DateTime date) {
			date=date.Date;
			if(_setHolidays.Contains(date)) {
				return false;
			}
			if(date>=_dateFirstScheduled && date<=_dateLastScheduled) {
				return _setScheduled.Contains(date);
			}
			return MaintSchedules.HasWeekday(Weekdays,date.DayOfWeek);
		}

		///<summary>The last work day on or before the date, at most DAYS_BACK_MAX days back; DateTime.MinValue when there is none.</summary>
		public DateTime GetWorkDayOnOrBefore(DateTime date) {
			date=date.Date;
			for(int i=0;i<=DAYS_BACK_MAX;i++) {
				if(date.AddDays(-i)<DateTime.MinValue.AddDays(1)) {
					break;
				}
				DateTime dateTry=date.AddDays(-i);
				if(IsWorkDay(dateTry)) {
					return dateTry;
				}
			}
			return DateTime.MinValue;
		}

		///<summary>The first work day strictly after the date, at most DAYS_AHEAD_MAX days ahead; DateTime.MinValue when there is none.</summary>
		public DateTime GetWorkDayAfter(DateTime date) {
			date=date.Date;
			for(int i=1;i<=DAYS_AHEAD_MAX;i++) {
				if(date>DateTime.MaxValue.Date.AddDays(-i)) {
					break;
				}
				DateTime dateTry=date.AddDays(i);
				if(IsWorkDay(dateTry)) {
					return dateTry;
				}
			}
			return DateTime.MinValue;
		}

		///<summary>Reads the Work days setting as stored (an invariant integer of weekday bits); the default for a missing or bad value.</summary>
		public static int ParseWeekdays(string? value) {
			if(int.TryParse((value??"").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int weekdays)
				&& (weekdays & MaintSchedules.WEEKDAYS_ALL)!=0 && (weekdays & ~MaintSchedules.WEEKDAYS_ALL)==0)
			{
				return weekdays;
			}
			return WEEKDAYS_DEFAULT;
		}

		///<summary>The Work days setting as stored.</summary>
		public static string FormatWeekdays(int weekdays) {
			return weekdays.ToString(CultureInfo.InvariantCulture);
		}
	}
}
