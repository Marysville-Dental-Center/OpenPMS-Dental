// API-READS, RD-7 (docs/port-notes/READS-ACCT.md, section 9): an employee's time card, everybody's hours for the payroll, and where somebody stands with the time clock, each with one question to the
// OpenPMS API, or the same from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.TimeClock {
	///<summary>An employee's time card for some days, of the work or of the breaks, as the window shows it and as it is printed.</summary>
	public sealed class TimeCardToShow {
		///<summary>By the first time.</summary>
		public List<ClockEvent> ListClockEvents { get; }
		///<summary>By time, without the pay period's note. None with breaks.</summary>
		public List<TimeAdjust> ListTimeAdjusts { get; }
		///<summary>The pay period's note. One that is not stored yet has no text. Read through the API it has no number, also when it is stored: TimeClockSaves.SavePayPeriodNote needs none.</summary>
		public TimeAdjust Note { get; }
		///<summary>The hours before the first day shown, of the week that the first row is in: the column "Week" starts with them.</summary>
		public TimeSpan WeekBefore { get; }

		internal TimeCardToShow(List<ClockEvent> listClockEvents,List<TimeAdjust> listTimeAdjusts,TimeAdjust note,TimeSpan weekBefore) {
			ListClockEvents=listClockEvents;
			ListTimeAdjusts=listTimeAdjusts;
			Note=note;
			WeekBefore=weekBefore;
		}
	}

	///<summary>Where an employee stands with the time clock: what ClockEvents.GetLastEvent tells.</summary>
	public sealed class ClockStanding {
		///<summary>Null for somebody who never clocked in. Break only while the break lasts.</summary>
		public TimeClockStatus? Status { get; }
		///<summary>The last span has no end yet, or the break.</summary>
		public bool IsOpen { get; }
		///<summary>The end of the last span, also one that was entered ahead of time. 0001-01-01 without one.</summary>
		public DateTime ClockedOut { get; }
		public bool IsOnBreak => Status==TimeClockStatus.Break;

		internal ClockStanding(TimeClockStatus? status,bool isOpen,DateTime clockedOut) {
			Status=status;
			IsOpen=isOpen;
			ClockedOut=clockedOut;
		}

		///<summary>At work now, by the clock of the clock buttons: until a clock-out that was entered ahead of time, too.</summary>
		public bool IsClockedIn() {
			if(Status==null || IsOnBreak) {
				return false;
			}
			return IsOpen || ClockEvents.HasFutureClockOut(new ClockEvent { ClockStatus=Status.Value,TimeDisplayed2=ClockedOut });
		}
	}

	///<summary>Each throws ApiException when the API gives no answer.</summary>
	public static class TimeClockReads {
		#region Time card
		public static TimeCardToShow GetTimeCard(long employeeNum,DateTime dateStart,DateTime dateStop,bool isBreaks=false) {
			Meth.NoCheckMiddleTierRole();
			List<ClockEvent> listClockEvents;
			List<TimeAdjust> listTimeAdjusts=new List<TimeAdjust>();
			TimeAdjust? note;
			TimeSpan weekBefore=TimeSpan.Zero;
			//Null: nothing is shown whose week can have begun before.
			DateTime? GetDateFirst(List<ClockEvent> listEvents) {
				return isBreaks || listEvents.Count+listTimeAdjusts.Count==0 ? (DateTime?)null
					: listEvents.Select(x => x.TimeDisplayed1.Date).Concat(listTimeAdjusts.Select(x => x.TimeEntry.Date)).Min();
			}
			if(ApiRouting.IsReadRouted(ApiArea.TimeClock)) {
				ApiAnswer apiAnswer=AskTimeCard(employeeNum,dateStart,dateStop);
				listClockEvents=GetEvents(apiAnswer,isBreaks);
				if(!isBreaks) {
					listTimeAdjusts=apiAnswer.Rows<TimeAdjust>("TimeAdjusts").OrderBy(x => x.TimeEntry).ToList();
				}
				note=apiAnswer.IsNull("PayPeriodNote") ? null : MakeNote(employeeNum,dateStart,apiAnswer.Text("PayPeriodNote"));
				if(GetDateFirst(listClockEvents)<GetNextWeek(dateStart)) {//in a later week no day is before the period
					weekBefore=apiAnswer.Hours("WeekBefore");
				}
			}
			else {
				listClockEvents=ClockEvents.Refresh(employeeNum,dateStart,dateStop,isBreaks);
				if(!isBreaks) {
					listTimeAdjusts=TimeAdjusts.Refresh(employeeNum,dateStart,dateStop);
				}
				note=TimeAdjusts.GetPayPeriodNote(employeeNum,dateStart.Date);
				listTimeAdjusts.RemoveAll(x => x.TimeAdjustNum==note?.TimeAdjustNum);
				if(GetDateFirst(listClockEvents) is DateTime dateFirst) {
					weekBefore=ClockEvents.GetWeekTotal(employeeNum,dateFirst);
				}
			}
			return new TimeCardToShow(listClockEvents,listTimeAdjusts,note??MakeNote(employeeNum,dateStart,""),weekBefore);
		}

		///<summary>The spans of work that begin on these days, by the first time, then the breaks in the same way.</summary>
		public static List<ClockEvent> GetWorkAndBreaks(long employeeNum,DateTime dateStart,DateTime dateStop) {
			Meth.NoCheckMiddleTierRole();
			if(dateStop.Date<dateStart.Date) {
				return new List<ClockEvent>();//no day is between them, and the API takes no such days
			}
			if(ApiRouting.IsReadRouted(ApiArea.TimeClock)) {
				ApiAnswer apiAnswer=AskTimeCard(employeeNum,dateStart,dateStop);
				return GetEvents(apiAnswer,false).Concat(GetEvents(apiAnswer,true)).ToList();
			}
			return ClockEvents.Refresh(employeeNum,dateStart,dateStop,false).Concat(ClockEvents.Refresh(employeeNum,dateStart,dateStop,true)).ToList();
		}

		///<summary>The pay period's note as it is stored now, "" for none.</summary>
		public static string GetPayPeriodNote(long employeeNum,PayPeriod payPeriod) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.TimeClock)) {
				return TimeAdjusts.GetPayPeriodNote(employeeNum,payPeriod.DateStart.Date)?.Note??"";
			}
			ApiAnswer apiAnswer=AskTimeCard(employeeNum,payPeriod.DateStart,payPeriod.DateStop);
			return apiAnswer.IsNull("PayPeriodNote") ? "" : apiAnswer.Text("PayPeriodNote");
		}

		private static ApiAnswer AskTimeCard(long employeeNum,DateTime dateStart,DateTime dateStop) {
			return ApiAnswer.Send(ApiOperations.GetClockEventTimecard,null,("EmployeeNum",ApiAnswer.ToText(employeeNum)),("DateStart",ApiAnswer.ToTextOfDay(dateStart)),("DateEnd",ApiAnswer.ToTextOfDay(dateStop)));
		}

		private static List<ClockEvent> GetEvents(ApiAnswer apiAnswer,bool isBreaks) {
			return apiAnswer.Rows<ClockEvent>("ClockEvents").Where(x => (x.ClockStatus==TimeClockStatus.Break)==isBreaks).OrderBy(x => x.TimeDisplayed1).ToList();
		}

		private static TimeAdjust MakeNote(long employeeNum,DateTime dateStart,string note) {
			return new TimeAdjust { EmployeeNum=employeeNum,TimeEntry=dateStart.Date,Note=note,IsAuto=false };
		}

		///<summary>The first day of the week after the one that this day is in, by the practice's first day of the week for overtime.</summary>
		private static DateTime GetNextWeek(DateTime date) {
			int daysInto=((int)date.DayOfWeek-PrefC.GetInt(PrefName.TimeCardOvertimeFirstDayOfWeek)+7)%7;
			return date.Date.AddDays(7-daysInto);
		}
		#endregion Time card

		#region Manage Time Cards
		///<summary>ClockEvents.GetTimeCardManage.</summary>
		internal static DataTable GetTableManage(DateTime dateStart,DateTime dateStop,long clinicNum,bool isAll) {
			DataTable table=ClockEvents.MakeTableManage();
			foreach(ApiAnswer x in ApiAnswer.Send(ApiOperations.ListTimeCardsManaged,null,("DateStart",ApiAnswer.ToTextOfDay(dateStart)),("DateEnd",ApiAnswer.ToTextOfDay(dateStop)),
				("ClinicNum",isAll ? null : clinicNum.ToString(CultureInfo.InvariantCulture))).Parts("Items"))
			{
				DataRow dataRow=table.NewRow();
				dataRow["PayrollID"]=x.Text("PayrollID");
				dataRow["EmployeeNum"]=x.Number("EmployeeNum");
				dataRow["firstName"]=x.Text("FName");
				dataRow["lastName"]=x.Text("LName");
				List<ApiAnswer> listErrors=x.Parts("Errors");
				if(listErrors.Count>0) {//in place of the note, and no hours
					dataRow["Note"]=ClockEvents.ValidatePayPeriod(listErrors.Select(ToEventWithError).ToList()).Trim();
					table.Rows.Add(dataRow);
					continue;
				}
				foreach((string column,string name) in new[] { ("totalHours","Total"),("rate1Hours","Rate1"),("rate1OTHours","Rate1Overtime"),("rate2Hours","Rate2"),("rate2OTHours","Rate2Overtime"),
					("rate3Hours","Rate3"),("rate3OTHours","Rate3Overtime"),("PTOHours","Pto"),("protectedLeaveHours","ProtectedLeave") })
				{
					dataRow[column]=ODTimeSpan.FromHours(x.Amount(name)).ToString();//to the millisecond, as from the database: the payroll files round from there
				}
				dataRow["Note"]=x.Text("Note");
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>A span that ClockEvents.ValidatePayPeriod says the same of.</summary>
		private static ClockEvent ToEventWithError(ApiAnswer apiAnswer) {
			DateTime date=apiAnswer.Date("Date");
			switch(apiAnswer.Text("Kind")) {
				case "NoClockOut":
					return new ClockEvent { TimeDisplayed1=date };
				case "SeveralDays":
					return new ClockEvent { TimeDisplayed1=date,TimeDisplayed2=date.AddDays(1) };
				default:
					throw apiAnswer.MakeInvalid("Kind");
			}
		}
		#endregion Manage Time Cards

		#region Time clock
		public static ClockStanding GetStanding(long employeeNum) {
			Meth.NoCheckMiddleTierRole();
			if(ApiRouting.IsReadRouted(ApiArea.TimeClock)) {
				ApiAnswer? apiAnswer=ApiAnswer.Send(ApiOperations.ListClockStates,null,("EmployeeNums",ApiAnswer.ToText(employeeNum))).Parts("Items").Find(x => x.Number("EmployeeNum")==employeeNum);
				if(apiAnswer==null || apiAnswer.IsNull("LastClockStatus")) {
					return new ClockStanding(null,false,DateTime.MinValue);
				}
				if(!Enum.TryParse(apiAnswer.Text("LastClockStatus"),out TimeClockStatus status) || !Enum.IsDefined(typeof(TimeClockStatus),status)) {
					throw apiAnswer.MakeInvalid("LastClockStatus");
				}
				return new ClockStanding(status,apiAnswer.YesNo("IsOpen"),apiAnswer.Moment("ClockedOut"));
			}
			ClockEvent? clockEvent=ClockEvents.GetLastEvent(employeeNum);
			if(clockEvent==null) {
				return new ClockStanding(null,false,DateTime.MinValue);
			}
			bool isOpen=clockEvent.TimeDisplayed2.Year<1880;
			return new ClockStanding(clockEvent.ClockStatus,isOpen,isOpen ? DateTime.MinValue : clockEvent.TimeDisplayed2);
		}
		#endregion Time clock
	}
}
