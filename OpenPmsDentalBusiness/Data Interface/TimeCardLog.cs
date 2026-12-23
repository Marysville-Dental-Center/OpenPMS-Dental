// ANS-TIME (docs/specs/api-accounting-time-supplies.md, 3.4 and 3.5; owner, 2026-12-23: "Yes, log every change"): what the Audit Trail says about a
// change of a time card. The employee and the row by number, never by name, and that a note changed, never what it says.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The texts of the Audit Trail's entries about clock events, time adjustments and the pay period's note.</summary>
	public static class TimeCardLog {
		private const string NONE="none";

		#region Clock events
		///<summary>What Edit Clock Event changed, old and new, or blank when nothing did. isFutureClockOut: the user confirmed a clock-out dated after today.
		///The automatic hours are left out: the calculations write them.</summary>
		public static string GetClockEventEdited(ClockEvent clockEventOld,ClockEvent clockEventNew,bool isFutureClockOut=false) {
			Meth.NoCheckMiddleTierRole();
			List<string> listChanges=GetClockEventValues(clockEventOld).Zip(GetClockEventValues(clockEventNew),(x,y) => (x.Label,Old:x.Value,New:y.Value))
				.Where(x => x.Old!=x.New).Select(x => x.Label+": "+x.Old+" -> "+x.New).ToList();
			bool areTimesChanged=clockEventOld.TimeDisplayed1!=clockEventNew.TimeDisplayed1 || clockEventOld.TimeDisplayed2!=clockEventNew.TimeDisplayed2;
			if(!IsSameNote(clockEventOld.Note,clockEventNew.Note)) {
				listChanges.Add("Note changed");
			}
			if(listChanges.Count==0) {
				return "";
			}
			if(clockEventOld.TimeDisplayed1==clockEventNew.TimeDisplayed1) {//says which day it was
				listChanges.Insert(0,GetClockEventValues(clockEventOld)[0].Label+": "+FormatTime(clockEventOld.TimeDisplayed1));
			}
			return "Clock event edited"+(isFutureClockOut && areTimesChanged ? " with a future clock-out" : "")+" for "+GetClockEventReference(clockEventOld)+". "
				+string.Join(". ",listChanges)+".";
		}

		///<summary>A clock event deleted: what it held.</summary>
		public static string GetClockEventDeleted(ClockEvent clockEvent) {
			Meth.NoCheckMiddleTierRole();
			return "Original entry: "+FormatTime(clockEvent.TimeEntered1)+". Clock event deleted for "+GetClockEventReference(clockEvent)+". "
				+string.Join(". ",GetClockEventValues(clockEvent).Take(2).Concat(GetClockEventValues(clockEvent).Skip(2).Where(x => x.Value!=NONE && x.Value!="no"))
					.Select(x => x.Label+": "+x.Value))+".";
		}

		private static string GetClockEventReference(ClockEvent clockEvent) {
			return GetEmployeeReference(clockEvent.EmployeeNum)+" (ClockEventNum: "+clockEvent.ClockEventNum.ToString(CultureInfo.InvariantCulture)+")";
		}

		private static List<(string Label,string Value)> GetClockEventValues(ClockEvent clockEvent) {
			bool isBreak=clockEvent.ClockStatus==TimeClockStatus.Break;//clocked out for it first, then in
			return new List<(string,string)> {
				(isBreak ? "Break start" : "Clock-in",FormatTime(clockEvent.TimeDisplayed1)),
				(isBreak ? "Break end" : "Clock-out",FormatTime(clockEvent.TimeDisplayed2)),
				("Status",clockEvent.ClockStatus.ToString()),
			}.Concat(GetManualHours(clockEvent)).Concat(new List<(string,string)> {
				("Working from home",clockEvent.IsWorkingHome ? "yes" : "no"),
				("Clinic",FormatNum(clockEvent.ClinicNum)),
			}).ToList();
		}

		///<summary>The hours entered by hand over the automatic ones, "none" for one that is not.</summary>
		private static List<(string Label,string Value)> GetManualHours(ClockEvent clockEvent) {
			return new List<(string,string)> {
				("Adjustment",clockEvent.AdjustIsOverridden ? FormatHours(clockEvent.Adjust) : NONE),
				("Overtime",clockEvent.OTimeHours==TypedHours.TimeSpanNone ? NONE : FormatHours(clockEvent.OTimeHours)),
				("Rate 2",clockEvent.Rate2Hours==TypedHours.TimeSpanNone ? NONE : FormatHours(clockEvent.Rate2Hours)),
				("Rate 3",clockEvent.Rate3Hours==TypedHours.TimeSpanNone ? NONE : FormatHours(clockEvent.Rate3Hours)),
			};
		}

		///<summary>True when Clear Manual has something to clear.</summary>
		public static bool HasManualHours(ClockEvent clockEvent) {
			Meth.NoCheckMiddleTierRole();
			return clockEvent.Adjust!=TimeSpan.Zero || GetManualHours(clockEvent).Any(x => x.Value!=NONE);
		}

		///<summary>Clear Manual: one line for the employee, with every clock event that had hours entered by hand and what they were.</summary>
		public static string GetManualCleared(long employeeNum,DateTime dateStart,DateTime dateStop,List<ClockEvent> listClockEvents) {
			Meth.NoCheckMiddleTierRole();
			return "Hours entered by hand were cleared for "+GetEmployeeReference(employeeNum)+", "+dateStart.ToShortDateString()+" to "+dateStop.ToShortDateString()+". "
				+string.Join(". ",listClockEvents.Select(x => FormatTime(x.TimeDisplayed1)+" (ClockEventNum: "+x.ClockEventNum.ToString(CultureInfo.InvariantCulture)+"): "
					+string.Join(", ",GetManualHours(x).Where(y => y.Value!=NONE).Select(y => y.Label+" "+y.Value))))+".";
		}
		#endregion Clock events

		#region Time adjustments
		public static string GetTimeAdjustCreated(TimeAdjust timeAdjust) {
			Meth.NoCheckMiddleTierRole();
			return GetTimeAdjustWhole(timeAdjust,"created");
		}

		public static string GetTimeAdjustDeleted(TimeAdjust timeAdjust) {
			Meth.NoCheckMiddleTierRole();
			return GetTimeAdjustWhole(timeAdjust,"deleted");
		}

		private static string GetTimeAdjustWhole(TimeAdjust timeAdjust,string action) {
			return (timeAdjust.IsUnpaidProtectedLeave ? "Protected Leave " : "")+"Time Card Adjustment "+action+" for "+GetTimeAdjustReference(timeAdjust)+". "
				+string.Join(". ",GetTimeAdjustValues(timeAdjust).Where(x => x.Value!=NONE && x.Value!="no").Select(x => x.Label+": "+x.Value))+".";
		}

		///<summary>What Edit Time Adjustment changed, old and new, or blank when nothing did.</summary>
		public static string GetTimeAdjustEdited(TimeAdjust timeAdjustOld,TimeAdjust timeAdjustNew) {
			Meth.NoCheckMiddleTierRole();
			List<string> listChanges=GetTimeAdjustValues(timeAdjustOld).Zip(GetTimeAdjustValues(timeAdjustNew),(x,y) => (x.Label,Old:x.Value,New:y.Value))
				.Where(x => x.Old!=x.New).Select(x => x.Label+": "+x.Old+" -> "+x.New).ToList();
			if(!IsSameNote(timeAdjustOld.Note,timeAdjustNew.Note)) {
				listChanges.Add("Note changed");
			}
			if(listChanges.Count==0) {
				return "";
			}
			if(timeAdjustOld.TimeEntry==timeAdjustNew.TimeEntry) {//says which day it was
				listChanges.Insert(0,"Date: "+FormatTime(timeAdjustOld.TimeEntry));
			}
			return (timeAdjustOld.IsUnpaidProtectedLeave || timeAdjustNew.IsUnpaidProtectedLeave ? "Protected Leave " : "")+"Time Card Adjustment edited for "
				+GetTimeAdjustReference(timeAdjustOld)+". "+string.Join(". ",listChanges)+".";
		}

		private static string GetTimeAdjustReference(TimeAdjust timeAdjust) {
			return GetEmployeeReference(timeAdjust.EmployeeNum)+" (TimeAdjustNum: "+timeAdjust.TimeAdjustNum.ToString(CultureInfo.InvariantCulture)+")";
		}

		private static List<(string Label,string Value)> GetTimeAdjustValues(TimeAdjust timeAdjust) {
			return new List<(string,string)> {
				("Date",FormatTime(timeAdjust.TimeEntry)),
				("Regular hours",FormatHoursOrNone(timeAdjust.RegHours)),
				("Overtime",FormatHoursOrNone(timeAdjust.OTimeHours)),
				("PTO",FormatHoursOrNone(timeAdjust.PtoHours)),
				("PTO type",FormatNum(timeAdjust.PtoDefNum)),
				("Protected leave",timeAdjust.IsUnpaidProtectedLeave ? "yes" : "no"),
				("Automatically entered",timeAdjust.IsAuto ? "yes" : "no"),
				("Clinic",FormatNum(timeAdjust.ClinicNum)),
			};
		}

		///<summary>The pay period's note, which is a time adjustment without hours at the start of the period.</summary>
		public static string GetPayPeriodNoteChanged(TimeAdjust timeAdjustOld,string noteNew) {
			Meth.NoCheckMiddleTierRole();
			string action="changed";
			if(string.IsNullOrEmpty(timeAdjustOld.Note)) {
				action="added";
			}
			else if(noteNew=="") {
				action="removed";
			}
			return "Pay period note "+action+" for "+GetEmployeeReference(timeAdjustOld.EmployeeNum)+", pay period starting "+timeAdjustOld.TimeEntry.ToShortDateString()+".";
		}
		#endregion Time adjustments

		///<summary>The same note but for how its lines end: a text box and the database may differ in that.</summary>
		public static bool IsSameNote(string? note1,string? note2) {
			Meth.NoCheckMiddleTierRole();
			return (note1??"").Replace("\r\n","\n")==(note2??"").Replace("\r\n","\n");
		}

		private static string GetEmployeeReference(long employeeNum) {
			return "employee #"+employeeNum.ToString(CultureInfo.InvariantCulture);
		}

		private static string FormatTime(DateTime dateTime) {
			return dateTime.Year<1880 ? NONE : dateTime.ToString();
		}

		private static string FormatNum(long num) {
			return num==0 ? NONE : "#"+num.ToString(CultureInfo.InvariantCulture);
		}

		private static string FormatHoursOrNone(TimeSpan timeSpan) {
			return timeSpan==TimeSpan.Zero ? NONE : FormatHours(timeSpan);
		}

		///<summary>"1:30", with the seconds when there are any: "-0:20:30".</summary>
		private static string FormatHours(TimeSpan timeSpan) {
			TimeSpan timeSpanAbs=timeSpan.Duration();
			return (timeSpan<TimeSpan.Zero ? "-" : "")+((long)timeSpanAbs.TotalHours).ToString(CultureInfo.InvariantCulture)
				+":"+timeSpanAbs.Minutes.ToString("00",CultureInfo.InvariantCulture)
				+(timeSpanAbs.Seconds==0 ? "" : ":"+timeSpanAbs.Seconds.ToString("00",CultureInfo.InvariantCulture));
		}
	}
}
