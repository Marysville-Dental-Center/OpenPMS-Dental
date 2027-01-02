// PARITY-WEB (docs/specs/parity-web.md, section 2): what a copy or a clear of the Schedule window will change, counted from the calendar's rows, so that somebody sees the numbers before they say yes.
// By the server's rules (docs/specs/api-appointments.md, 4.12); the server does it, and has the last word. No window and no request here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>What a clear or a copy makes, deletes and leaves.</summary>
	public sealed class ScheduleCounts {
		///<summary>The days that get or lose something.</summary>
		public int CountDays { get; private set; }
		///<summary>Of those the days that get something.</summary>
		public int CountDaysMade { get; private set; }
		public int CountMade { get; private set; }
		public int CountDeleted { get; private set; }
		///<summary>Entries that stay beside the new ones, because nothing is replaced.</summary>
		public int CountKept { get; private set; }
		///<summary>The days that keep everything, because they are a holiday of the practice or of the clinic.</summary>
		public int CountHolidays { get; private set; }
		///<summary>The days that are a holiday and get hours all the same, because the notes, and with them the holidays, don't go along.</summary>
		public int CountHolidaysIgnored { get; private set; }
		///<summary>Who loses entries and gets none, as what is copied has none of theirs: the name, and how many.</summary>
		public IReadOnlyList<(string name,int count)> ListLosing { get; private set; }=Array.Empty<(string,int)>();

		///<summary>The providers and employees chosen for whom nothing happens: what is copied has none of their hours, and none of theirs would be deleted.</summary>
		public int CountIdle { get; private set; }

		public bool IsNothing => CountMade==0 && CountDeleted==0;

		private ScheduleCounts() {
		}

		private static bool IsHoliday(SchedulePeriodRow row) {
			return row.SchedType==ScheduleType.Practice && row.Status==SchedStatus.Holiday;
		}

		///<summary>A note or a holiday that goes along by the two boxes for notes. Without a clinic (0) those of every clinic do.</summary>
		private static bool IsOfNotes(SchedulePeriodRow row,ScheduleScope scheduleScope) {
			if(row.ClinicNum==0) {
				return scheduleScope.HasPracticeNotes;
			}
			return scheduleScope.HasClinicNotes && (scheduleScope.ClinicNum==0 || scheduleScope.ClinicNum==row.ClinicNum);
		}

		///<summary>An entry, no holiday, that a clear or a copy takes.</summary>
		private static bool IsTaken(SchedulePeriodRow row,ScheduleScope scheduleScope) {
			switch(row.SchedType) {
				case ScheduleType.Provider: return scheduleScope.ProvNums.Contains(row.ProvNum);
				case ScheduleType.Employee: return scheduleScope.EmployeeNums.Contains(row.EmployeeNum);
				case ScheduleType.Practice: return !IsHoliday(row) && IsOfNotes(row,scheduleScope);
				default: return false;//never a blockout
			}
		}

		private static bool IsInView(DateTime date,ScheduleWeekView scheduleWeekView) {
			bool isWeekend=date.DayOfWeek==DayOfWeek.Saturday || date.DayOfWeek==DayOfWeek.Sunday;
			return scheduleWeekView==ScheduleWeekView.FullWeek || isWeekend==(scheduleWeekView==ScheduleWeekView.Weekend);
		}

		///<summary>What Clear deletes. listRows: the calendar's, with the notes of the scope.</summary>
		public static ScheduleCounts OfClear(IReadOnlyList<SchedulePeriodRow> listRows,DateTime dateStart,DateTime dateEnd,ScheduleWeekView scheduleWeekView,ScheduleScope scheduleScope) {
			List<SchedulePeriodRow> listInDays=listRows.Where(x => x.SchedDate>=dateStart && x.SchedDate<=dateEnd && IsInView(x.SchedDate,scheduleWeekView)).ToList();
			List<SchedulePeriodRow> listDeleted=listInDays.FindAll(x => IsTaken(x,scheduleScope));
			return new ScheduleCounts { CountDeleted=listDeleted.Count,CountDays=listDeleted.Select(x => x.SchedDate).Distinct().Count(),
				CountHolidays=listInDays.Where(x => IsHoliday(x) && IsOfNotes(x,scheduleScope)).Select(x => x.SchedDate).Distinct().Count() };
		}

		///<summary>The days that are copied with the day that each goes to, as Paste (repeat null) and Repeat put them. A week goes to whole weeks; a day goes to the days of the view that follow.</summary>
		public static List<(DateTime dateFrom,DateTime dateTo)> GetDays(DateTime dateStart,DateTime dateEnd,DateTime dateTo,int? repeat,ScheduleWeekView scheduleWeekView) {
			List<(DateTime,DateTime)> listDays=new List<(DateTime,DateTime)>();
			if(dateStart==dateEnd) {
				DateTime date=dateTo;
				for(int i=0;i<(repeat??1);i++) {
					listDays.Add((dateStart,date));
					do {
						date=date.AddDays(1);
					} while(!IsInView(date,scheduleWeekView));
				}
				return listDays;
			}
			int daysBetween=(dateTo-dateStart).Days/7*7;
			for(int i=0;i<(repeat??1);i++) {
				for(DateTime date=dateStart;date<=dateEnd;date=date.AddDays(1)) {
					if(IsInView(date,scheduleWeekView)) {
						listDays.Add((date,date.AddDays(daysBetween+i*7)));
					}
				}
			}
			return listDays;
		}

		///<summary>What Paste and Repeat do. listRows: of the days copied from and to, with the notes of the practice and the clinic whatever the scope has, so that an ignored holiday is found.</summary>
		public static ScheduleCounts OfCopy(IReadOnlyList<SchedulePeriodRow> listRows,IReadOnlyList<(DateTime dateFrom,DateTime dateTo)> listDays,ScheduleScope scheduleScope,bool isReplacing) {
			ILookup<DateTime,SchedulePeriodRow> lookupRows=listRows.ToLookup(x => x.SchedDate);
			bool IsOff(DateTime date) => lookupRows[date].Any(x => IsHoliday(x) && IsOfNotes(x,scheduleScope));
			Dictionary<DateTime,List<SchedulePeriodRow>> dictCopied=listDays.Select(x => x.dateFrom).Distinct()
				.ToDictionary(x => x,x => IsOff(x) ? new List<SchedulePeriodRow>() : lookupRows[x].Where(y => IsTaken(y,scheduleScope)).ToList());
			HashSet<(long,long)> setWithHours=dictCopied.Values.SelectMany(x => x).Select(x => (x.ProvNum,x.EmployeeNum)).ToHashSet();
			List<SchedulePeriodRow> listLost=new List<SchedulePeriodRow>();
			ScheduleCounts scheduleCounts=new ScheduleCounts();
			foreach((DateTime dateFrom,DateTime dateTo) in listDays) {
				if(IsOff(dateTo)) {
					scheduleCounts.CountHolidays++;
					continue;
				}
				if(lookupRows[dateTo].Any(IsHoliday)) {
					scheduleCounts.CountHolidaysIgnored++;
				}
				int countMade=dictCopied[dateFrom].Count;
				List<SchedulePeriodRow> listThere=lookupRows[dateTo].Where(x => IsTaken(x,scheduleScope)).ToList();
				scheduleCounts.CountMade+=countMade;
				if(isReplacing) {
					scheduleCounts.CountDeleted+=listThere.Count;
					listLost.AddRange(listThere.Where(x => x.SchedType!=ScheduleType.Practice && !setWithHours.Contains((x.ProvNum,x.EmployeeNum))));
				}
				else {
					scheduleCounts.CountKept+=listThere.Count;
				}
				if(countMade>0) {
					scheduleCounts.CountDaysMade++;
				}
				if(countMade>0 || (isReplacing && listThere.Count>0)) {
					scheduleCounts.CountDays++;
				}
			}
			scheduleCounts.ListLosing=listLost.GroupBy(x => (x.ProvNum,x.EmployeeNum)).Select(x => (x.First().ProvNum>0 ? x.First().ProvAbbr : x.First().EmployeeFName,x.Count())).ToList();
			scheduleCounts.CountIdle=scheduleScope.ProvNums.Select(x => (x,0L)).Concat(scheduleScope.EmployeeNums.Select(x => (0L,x)))
				.Count(x => !setWithHours.Contains(x) && !listLost.Exists(y => (y.ProvNum,y.EmployeeNum)==x));
			return scheduleCounts;
		}

		#region Words
		private const string LAN="FormSchedule";

		///<summary>The words for one or for several, with the numbers in their places.</summary>
		private static string Say(int count,string one,string several,int countDays=0) {
			return string.Format(Lans.g(LAN,count==1 ? one : several),count.ToString("N0"),countDays==1 ? Lans.g(LAN,"1 day") : countDays.ToString("N0")+" "+Lans.g(LAN,"days"));
		}

		///<summary>The question before a clear, without a title.</summary>
		public string GetClearText() {
			if(CountDeleted==0) {
				return Lans.g(LAN,"There is nothing to clear in these days.");
			}
			string text=Lans.g(LAN,"Clear schedules?")+"\r\n\r\n"+Say(CountDeleted,"{0} entry on {1} will be deleted.","{0} entries on {1} will be deleted.",CountDays);
			if(CountHolidays>0) {
				text+="\r\n"+GetHolidaysText();
			}
			return text;
		}

		private string GetHolidaysText() {
			return Say(CountHolidays,"{0} holiday will stay.","{0} holidays will stay.");
		}

		///<summary>The question before a paste (repeat null) or a repeat. copied: the days on the clipboard.</summary>
		public string GetCopyText(string copied,DateTime dateTo,int? repeat) {
			List<string> listLines=new List<string>();
			if(IsNothing) {
				listLines.Add(Lans.g(LAN,"There is nothing to copy, and nothing that would be replaced."));
				if(CountHolidays>0) {
					listLines.Add(GetHolidaysText()+" "+Lans.g(LAN,"Holidays are changed by hand."));
				}
				return string.Join("\r\n",listLines);
			}
			listLines.Add(Lans.g(LAN,"Copy the schedule of")+" "+copied+" "+Lans.g(LAN,repeat>1 ? "to the days from" : "to")+" "+dateTo.ToShortDateString()+(repeat>1 ? ", "+repeat.Value.ToString("N0")+" "+Lans.g(LAN,"times") : "")+"?");
			listLines.Add("");
			listLines.Add(CountMade==0 ? Lans.g(LAN,"Nothing will be added.") : Say(CountMade,"{0} entry on {1} will be added.","{0} entries on {1} will be added.",CountDaysMade));
			if(CountDeleted>0) {
				listLines.Add(Say(CountDeleted,"{0} entry already there will be deleted first.","{0} entries already there will be deleted first."));
			}
			if(CountKept>0) {
				listLines.Add(Say(CountKept,"{0} entry already there will stay beside the new ones.","{0} entries already there will stay beside the new ones."));
			}
			if(ListLosing.Count>0) {
				listLines.Add(Lans.g(LAN,"Nothing will be copied for these, but their entries will be deleted:")+" "+string.Join(", ",ListLosing.Select(x => x.name+" ("+x.count.ToString("N0")+")"))+".");
			}
			if(CountIdle>0) {
				listLines.Add(Say(CountIdle,"{0} person chosen has no hours in what is copied, and none there that would be deleted.",
					"{0} people chosen have no hours in what is copied, and none there that would be deleted."));
			}
			if(CountHolidays>0) {
				listLines.Add(GetHolidaysText());
			}
			if(CountHolidaysIgnored>0) {
				listLines.Add(Say(CountHolidaysIgnored,"{0} day is a holiday and will get hours all the same, because the notes aren't copied.","{0} days are holidays and will get hours all the same, because the notes aren't copied."));
			}
			return string.Join("\r\n",listLines);
		}
		#endregion Words
	}
}
