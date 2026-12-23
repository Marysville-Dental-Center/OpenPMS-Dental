// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9, 1 to 3 and 27): the break time of a time card that is not paid, for the hours at
// Rate 2 and Rate 3 of Calc Daily.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>A part of a break that is not paid: from when to when.</summary>
	public class UnpaidBreakTime {
		public DateTime DateTimeStart;
		public DateTime DateTimeStop;

		///<summary>What the breaks of each day exceed 30 minutes by, with TimeCardsMakesAdjustmentsForOverBreaks on: the last minutes of the break that goes
		///over, and all of those after it. The same minutes as the breaks' AdjustAuto (TimeCardRules.CalculateDailyOvertime): nothing until the day has
		///more than 31. The breaks must be finished and within one day.</summary>
		public static List<UnpaidBreakTime> GetForBreaks(List<ClockEvent> listClockEventsBreak) {
			Meth.NoCheckMiddleTierRole();
			List<UnpaidBreakTime> listUnpaidBreakTimes=new List<UnpaidBreakTime>();
			foreach(IGrouping<DateTime,ClockEvent> grouping in listClockEventsBreak.OrderBy(x => x.TimeDisplayed1).GroupBy(x => x.TimeDisplayed1.Date)) {
				TimeSpan timeSpanDay=TimeSpan.Zero;
				foreach(ClockEvent clockEvent in grouping) {
					timeSpanDay+=clockEvent.TimeDisplayed2-clockEvent.TimeDisplayed1;
					if(timeSpanDay<=TimeSpan.FromMinutes(31)) {//31 to prevent silly fractions less than 1.
						continue;
					}
					listUnpaidBreakTimes.Add(new UnpaidBreakTime { DateTimeStart=clockEvent.TimeDisplayed2-(timeSpanDay-TimeSpan.FromMinutes(30)),
						DateTimeStop=clockEvent.TimeDisplayed2 });
					timeSpanDay=TimeSpan.FromMinutes(30);
				}
			}
			return listUnpaidBreakTimes;
		}

		///<summary>The time from start to stop, less the unpaid break time in it.</summary>
		public static TimeSpan GetPaidHours(List<UnpaidBreakTime> listUnpaidBreakTimes,DateTime dateTimeStart,DateTime dateTimeStop) {
			Meth.NoCheckMiddleTierRole();
			TimeSpan timeSpan=dateTimeStop-dateTimeStart;
			foreach(UnpaidBreakTime unpaidBreakTime in listUnpaidBreakTimes) {
				DateTime dateTimeFrom=unpaidBreakTime.DateTimeStart>dateTimeStart ? unpaidBreakTime.DateTimeStart : dateTimeStart;
				DateTime dateTimeTo=unpaidBreakTime.DateTimeStop<dateTimeStop ? unpaidBreakTime.DateTimeStop : dateTimeStop;
				if(dateTimeTo>dateTimeFrom) {
					timeSpan-=dateTimeTo-dateTimeFrom;
				}
			}
			return timeSpan;
		}
	}
}
